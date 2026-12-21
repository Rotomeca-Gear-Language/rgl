using Rgl.Binding;
using Rgl.Diagnostics;
using Rgl.Emit;
using Rgl.IR;
using Rgl.Parsing;
using Rgl.Syntax;
using Rgl.Tests.Runtime;
using Rgl.Text;

namespace Rgl.Tests.Binding;

/// <summary>Les guards et les emits génériques : l'instance d'un guard connaît ses erreurs avant que le train qui l'appelle ne soit lié.</summary>
public class GenericGuardTests
{
    private static (IrProgram? Program, IReadOnlyList<Diagnostic> Diagnostics) Bind(string content)
    {
        var diagnostics = new DiagnosticBag();
        var tokens = new Lexer(new SourceText("main.rgl", content), diagnostics).Tokenize();
        var unit = new Parser(tokens, diagnostics).Parse();
        Assert.False(diagnostics.HasErrors, "erreur de syntaxe dans le cas de test : " + string.Join(", ", diagnostics.Items.Select(d => d.Format("."))));
        var program = new Binder(diagnostics).Bind(unit);
        return (program, diagnostics.Items);
    }

    private static string[] Errors(string content)
    {
        var (program, diagnostics) = Bind(content);
        Assert.Null(program);
        return [.. diagnostics.Where(d => d.Level == DiagnosticLevel.Error).Select(d => d.Code)];
    }

    private static (int Code, string Output) CompileAndRun(string content)
    {
        var (program, diagnostics) = Bind(content);
        Assert.True(program is not null, "programme invalide : " + string.Join(", ", diagnostics.Select(d => d.Format("."))));

        using var output = new TempDirectory();
        var main = Path.Combine(output.Path, "main.cpp");
        File.WriteAllText(main, CppEmitter.Emit(program, "main.rgl").Code);
        var executable = ZigBuild.Compile(output.Path, "programme", warningsAsErrors: true,
            Path.Combine(ZigBuild.Runtime, "src", "arguments.cpp"), Path.Combine(ZigBuild.Runtime, "src", "console.cpp"), main);
        var result = ZigBuild.RunWithInput(executable, null, "un argument");
        return (result.Code, result.Output.Replace("\r\n", "\n"));
    }

    private const string Limiter = """
        guard limiter<T: number>(T v, T max): T {
            if (v > max) {
                fail "trop grand";
            }
            done;
        }

        emit afficher<T>(T v): uint {
            `{v}|` -> console;
            return 0;
        }

        """;

    [ZigFact]
    public void Un_guard_et_un_emit_generiques_s_executent()
    {
        var (code, output) = CompileAndRun(Limiter + "train 5 |> limiter(10) |> afficher;");

        Assert.Equal(0, code);
        Assert.Equal("5|", output);
    }

    [ZigFact]
    public void L_echec_d_un_guard_generique_passe_par_le_rail_du_train()
    {
        var (code, output) = CompileAndRun(Limiter + "train 50 |> limiter(10) !> [$ 2] |> afficher;");

        Assert.Equal(2, code);
        Assert.Equal("", output);
    }

    [ZigFact]
    public void Chaque_instance_a_son_type_et_ses_erreurs()
    {
        var (code, output) = CompileAndRun(Limiter + """
            train 2.5 |> limiter(10.0) !> [$ 3] |> afficher;
            """);

        Assert.Equal(0, code);
        Assert.Equal("2.5|", output);
    }

    [ZigFact]
    public void Un_guard_generique_qui_en_appelle_un_autre_transmet_ses_erreurs()
    {
        var (code, output) = CompileAndRun(Limiter + """
            guard deux_fois<T: number>(T v, T max): T {
                var a: limiter(v, max);
                return limiter(a, max);
            }

            train 50 |> deux_fois(10) !> [$ 4] |> afficher;
            """);

        Assert.Equal(4, code);
        Assert.Equal("", output);
    }

    [Fact]
    public void Un_guard_generique_sans_rail_dans_un_train_sans_erreur_de_liaison()
    {
        var (program, diagnostics) = Bind(Limiter + "train 5 |> limiter(10) |> afficher;");

        Assert.DoesNotContain(diagnostics, d => d.Level == DiagnosticLevel.Error);
        Assert.NotNull(program);
    }

    [Fact]
    public void Un_guard_generique_ne_s_appelle_pas_dans_une_expression()
    {
        var errors = Errors(Limiter + "gear test(): void {\n    var a: limiter(5, 10);\n}\ntrain |> done;");

        Assert.Contains("E062", errors);
    }

    [Fact]
    public void Un_argument_qui_ne_convient_pas_a_la_contrainte_est_signale()
    {
        var errors = Errors(Limiter + "train \"texte\" |> limiter(\"z\") |> afficher;");

        Assert.Contains("E114", errors);
    }
}
