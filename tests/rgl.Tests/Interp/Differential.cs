using Rgl.Binding;
using Rgl.Diagnostics;
using Rgl.Interp;
using Rgl.IR;
using Rgl.Parsing;
using Rgl.Project;
using Rgl.Syntax;
using Rgl.Text;

namespace Rgl.Tests.Interp;

/// <summary>
/// Le test différentiel : avec <c>RGL_INTERPRET=1</c>, les tests qui compilent un programme avec Zig et en vérifient la sortie et le code de sortie
/// (<c>CppEmitterTests.CompileAndRun</c>) l'exécutent avec l'interpréteur. Le C++ compilé fait foi : une différence est un bug de l'interpréteur
/// (ou un nœud qu'il ne connaît pas encore, qui lève <see cref="InterpreterUnsupportedException"/>).
/// </summary>
internal static class Differential
{
    /// <summary>Vrai si <c>RGL_INTERPRET=1</c> : les programmes de test passent par l'interpréteur.</summary>
    public static bool Enabled { get; } = Environment.GetEnvironmentVariable("RGL_INTERPRET") == "1";

    /// <summary>Lie <paramref name="content"/> et l'exécute ; rend le code de sortie et ce qui est écrit sur la console.</summary>
    public static (int Code, string Output) Run(string content, OverflowMode overflow, uint? recursionLimit, string? input)
    {
        // Un programme qui importe (« use <Errors> ») se lie avec ses imports, comme un build ; les autres sans la std, comme les tests d'émission.
        var diagnostics = new DiagnosticBag();
        IrProgram? program;
        if (content.Contains("use <", StringComparison.Ordinal) || content.Contains("import ", StringComparison.Ordinal))
        {
            using var directory = new Rgl.Tests.TempDirectory();
            var modules = SourceGraph.Load(new SourceText("main.rgl", content), directory.Path, diagnostics);
            program = modules is null ? null : new Binder(diagnostics, overflow, recursionLimit).Bind(modules);
        }
        else
        {
            var tokens = new Lexer(new SourceText("main.rgl", content), diagnostics).Tokenize();
            var unit = new Parser(tokens, diagnostics).Parse();
            program = new Binder(diagnostics, overflow, recursionLimit).Bind(unit);
        }
        Assert.True(program is not null, "programme invalide : " + string.Join(", ", diagnostics.Items.Select(d => d.Format("."))));

        return Execute(program, input);
    }

    /// <summary>Exécute un programme déjà lié avec l'interpréteur ; rend le code de sortie et ce qui est écrit sur la console (sortie et erreur réunies, comme le fait la comparaison avec un programme compilé).</summary>
    public static (int Code, string Output) Execute(IrProgram program, string? input)
    {
        var output = new StringWriter();
        var code = new Interpreter(program, new StringReader(input ?? ""), output, output, ["un argument"]).Run();
        return (code, output.ToString());
    }
}
