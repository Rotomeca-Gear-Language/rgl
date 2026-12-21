using System.Diagnostics;
using System.Text;
using Rgl.AST.Gears;
using Rgl.AST.Notes;
using Rgl.Build;
using Rgl.Build.Toolchain;
using Rgl.Diagnostics;
using Rgl.Parsing;
using Rgl.Project;
using Rgl.Syntax;
using Rgl.Text;

namespace Rgl.Cli;

/// <summary>
/// <c>rgl test</c> : cherche les gears <c>@test</c> des fichiers <c>*.test.rgl</c> du dossier du projet, compile chaque fichier avec un train fourni par la
/// commande (il appelle le test dont le nom lui est donné en argument), lance chaque test dans son propre processus et écrit le rapport. Un test réussit
/// quand son processus sort avec le code 0 ; l'échec d'une assertion arrête le programme avec le code 1 et écrit sa position et son message.
/// </summary>
internal static class TestCommand
{
    /// <summary>Le temps qu'un test peut prendre avant d'être arrêté.</summary>
    private static readonly TimeSpan TestTimeout = TimeSpan.FromMinutes(2);

    /// <summary>Le nom du gear que la commande ajoute à chaque fichier de test : il choisit le test à lancer.</summary>
    private const string Dispatcher = "rgl_test_dispatch";

    public static int Run(CommandLine commandLine, CliContext context)
    {
        var problems = new DiagnosticBag();
        var files = _Find(commandLine, context, problems);
        CliRunner.Report(problems, context);
        if (files is null) return CliRunner.Failure;
        if (files.Count == 0)
        {
            context.Out.WriteLine("Aucun fichier *.test.rgl trouvé.");
            return CliRunner.Success;
        }

        int total = 0, passed = 0, broken = 0;
        foreach (var file in files)
        {
            var result = _RunFile(file, commandLine, context);
            if (result is null) { broken++; continue; }
            total += result.Value.Total;
            passed += result.Value.Passed;
        }

        context.Out.WriteLine();
        if (total == 0 && broken == 0)
        {
            context.Out.WriteLine("Aucun test @test trouvé.");
            return CliRunner.Success;
        }
        context.Out.WriteLine($"{total} test(s) : {passed} réussi(s), {total - passed} échoué(s)."
            + (broken > 0 ? $" {broken} fichier(s) n'ont pas pu être compilés." : ""));
        return total - passed > 0 || broken > 0 ? CliRunner.Failure : CliRunner.Success;
    }

    private static List<string>? _Find(CommandLine commandLine, CliContext context, DiagnosticBag diagnostics)
    {
        if (commandLine.File is { } file)
        {
            var path = Path.GetFullPath(file, context.WorkingDirectory);
            if (!File.Exists(path)) { diagnostics.Error("fichier introuvable", path); return null; }
            if (!RglProject.IsTestFile(path)) { diagnostics.Error($"un fichier de test se nomme « nom{RglProject.TestSuffix} »", path); return null; }
            return [path];
        }

        var directory = Path.GetFullPath(commandLine.Directory ?? ".", context.WorkingDirectory);
        if (!Directory.Exists(directory)) { diagnostics.Error("dossier introuvable", directory); return null; }
        // Les tests sont à la racine du projet : c'est de là que leurs imports se résolvent.
        return [.. Directory.GetFiles(directory, "*" + RglProject.TestSuffix, SearchOption.TopDirectoryOnly)
            .Where(RglProject.IsTestFile)
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>Compile un fichier de test et lance chacun de ses tests ; <see langword="null"/> si le fichier n'a pas pu être compilé.</summary>
    private static (int Total, int Passed)? _RunFile(string file, CommandLine commandLine, CliContext context)
    {
        var name = Path.GetFileName(file);
        var diagnostics = new DiagnosticBag();
        var original = SourceText.FromPath(file, diagnostics);
        if (original is null) { CliRunner.Report(diagnostics, context); return null; }

        var tokens = new Lexer(original, new DiagnosticBag()).Tokenize();
        var unit = new Parser(tokens, new DiagnosticBag()).Parse();
        if (unit.Train is { } train)
        {
            diagnostics.Error(train.Span, DiagnosticCodes.InvalidTest, "un fichier de test n'écrit pas son train : « rgl test » le fournit", "train inutile", ["retire le train ; chaque gear @test est un test"]);
            CliRunner.Report(diagnostics, context);
            return null;
        }

        var tests = unit.Statements.OfType<GearDeclaration>()
            .Where(g => g.Notes?.Annotations.OfType<OtherAnnotation>().Any(a => a.Name.Name == "test") == true)
            .Select(g => g.Name.Name)
            .Where(n => commandLine.Filter is null || n.Contains(commandLine.Filter, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (tests.Count == 0) return (0, 0);

        var project = RglProject.Load(file, null, context.WorkingDirectory, diagnostics);
        var profile = project is null ? BuildProfile.Debug : CliRunner._ResolveProfile(commandLine, project.Manifest, diagnostics);
        var source = new SourceText(original.Path, original.Content + _Train(tests));
        var result = project is null ? null : BuildPipeline.Run(project, context.CacheRoot, BuildOutput.Executable, profile, context.Toolchain, diagnostics, context.Packages, entrySource: source);
        CliRunner.Report(diagnostics, context);
        if (result?.Executable is not { } executable) return null;

        context.Out.WriteLine(name);
        var passed = 0;
        foreach (var test in tests)
        {
            var (code, output, elapsed) = _Execute(executable, test, context.WorkingDirectory);
            if (code == 0)
            {
                passed++;
                context.Out.WriteLine($"  ✓ {test} ({elapsed.TotalMilliseconds:0} ms)");
                continue;
            }
            context.Out.WriteLine($"  ✗ {test} ({elapsed.TotalMilliseconds:0} ms, code {code})");
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                context.Out.WriteLine("      " + line);
        }
        return (tests.Count, passed);
    }

    /// <summary>Le gear et le train ajoutés à la fin du fichier (les lignes du fichier ne bougent donc pas) : le premier argument choisit le test.</summary>
    private static string _Train(IReadOnlyList<string> tests)
    {
        var sb = new StringBuilder("\n\ngear " + Dispatcher + "([string] args): uint {\n");
        foreach (var test in tests)
            sb.Append($"    if (args.length eq 1 and args[0] eq '{test}') {{ {test}(); return 0; }}\n");
        sb.Append("    return 2;\n}\n\n!train([string] args) args |> " + Dispatcher + " |> $ 0;\n");
        return sb.ToString();
    }

    private static (int Code, string Output, TimeSpan Elapsed) _Execute(string executable, string test, string workingDirectory)
    {
        var info = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.ArgumentList.Add(test);
        var clock = Stopwatch.StartNew();
        try
        {
            using var process = Process.Start(info)!;
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(TestTimeout))
            {
                process.Kill(entireProcessTree: true);
                return (-1, $"arrêté après {TestTimeout.TotalSeconds:0} s", clock.Elapsed);
            }
            process.WaitForExit();
            return (process.ExitCode, (output.Result + error.Result).Trim(), clock.Elapsed);
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            return (-1, e.Message, clock.Elapsed);
        }
    }
}
