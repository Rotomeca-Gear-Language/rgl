using System.Text.RegularExpressions;
using Rgl.Build;
using Rgl.Build.Toolchain;
using Rgl.Diagnostics;
using Rgl.Project;
using Rgl.Tests.Runtime;

namespace Rgl.Tests;

/// <summary>
/// Les exemples de <c>Docs/Reference</c> marqués <c>&lt;!-- test: … --&gt;</c> compilent et font ce que la documentation dit :
/// <c>run</c> (programme entier, sortie comparée au bloc <c>text</c> qui suit), <c>runfail</c> (idem, code de sortie non nul),
/// <c>body</c> (instructions rangées dans un gear, sortie comparée), <c>check</c> et <c>decl</c> (doivent seulement se lier).
/// </summary>
public partial class ReferenceExamplesTests
{
    [GeneratedRegex(@"<!-- test: (?<kind>\w+) -->\r?\n```rgl\r?\n(?<code>.*?)```(?:\r?\n```text\r?\n(?<output>.*?)```)?", RegexOptions.Singleline)]
    private static partial Regex _Example();

    [GeneratedRegex(@"(?m)^\s*!?train\b")]
    private static partial Regex _HasTrain();

    private static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "Docs", "Reference"));

    public static IEnumerable<object[]> Examples()
    {
        foreach (var file in Directory.GetFiles(Root(), "*.md").Order(StringComparer.Ordinal))
        {
            var index = 0;
            foreach (Match match in _Example().Matches(File.ReadAllText(file)))
                yield return [Path.GetFileName(file), index++, match.Groups["kind"].Value];
        }
    }

    private static (string Kind, string Code, string? Output) Read(string file, int index)
    {
        var match = _Example().Matches(File.ReadAllText(Path.Combine(Root(), file)))[index];
        return (match.Groups["kind"].Value, match.Groups["code"].Value, match.Groups["output"].Success ? match.Groups["output"].Value.Replace("\r\n", "\n") : null);
    }

    private static string Program(string kind, string code) => kind switch
    {
        "body" => "emit principal(): uint {\n" + code + "\nreturn 0;\n}\n!train |> principal;",
        "check" or "decl" when !_HasTrain().IsMatch(code) => code + "\n!train |> done;",
        _ => code,
    };

    [Theory]
    [MemberData(nameof(Examples))]
    public void Un_exemple_de_la_reference_fait_ce_que_la_documentation_dit(string file, int index, string kind)
    {
        if (kind is "run" or "runfail" or "body" && !File.Exists(ZigBuild.Zig)) return;
        var (_, code, expected) = Read(file, index);

        using var directory = new TempDirectory();
        directory.File("main.rgl", Program(kind, code));
        var diagnostics = new DiagnosticBag();
        var project = RglProject.Load("main.rgl", null, directory.Path, diagnostics)!;
        var cache = Path.Combine(Path.GetTempPath(), "rgl-tests-cache");
        var executes = kind is "run" or "runfail" or "body";
        var built = BuildPipeline.Run(project, cache, executes ? BuildOutput.Executable : BuildOutput.Cpp, BuildProfile.Debug, executes ? ZigToolchain.Locate(cache) : null, diagnostics);
        Assert.True(built is not null, $"{file} #{index} ({kind}) ne compile pas :\n" + string.Join("\n", diagnostics.Items.Where(d => d.Level == DiagnosticLevel.Error).Select(d => d.Format("."))));
        if (!executes) return;

        var result = ZigBuild.RunWithInput(built.Executable!, null, "un argument");
        var output = result.Output.Replace("\r\n", "\n");
        if (kind == "runfail") Assert.NotEqual(0, result.Code);
        else Assert.True(result.Code == 0, $"{file} #{index} : code {result.Code}\n{output}");
        if (expected is not null) Assert.Equal(expected, output);
    }
}
