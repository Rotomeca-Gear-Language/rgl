using Rgl.Binding;
using Rgl.Diagnostics;
using Rgl.Interp;
using Rgl.Parsing;
using Rgl.Syntax;
using Rgl.Text;

namespace Rgl.Tests.Interp;

/// <summary>Le débogueur de l'interpréteur : points d'arrêt, pas à pas, pile d'appels et variables (sans protocole de client).</summary>
public class DebuggerTests
{
    // Numéros de ligne : doubler = 1-4, t = 6-10, le train = 12.
    private const string Source = """
        gear doubler(int n): int {
            int r: n * 2;
            return r;
        }

        gear t(): void {
            int a: 5;
            int b: doubler(a);
            `{b}` -> console;
        }

        !train |> t |> done;
        """;

    /// <summary>Un arrêt vu par un test : la raison, la ligne, les noms de la pile et les variables du cadre du haut.</summary>
    private sealed record Stop(string Reason, uint Line, string[] Stack, Dictionary<string, DebugVariable> Variables);

    private static (List<Stop> Stops, string Output, int Code) Run(string source, Action<Debugger> setup, Func<Stop, StepAction> decide)
    {
        var diagnostics = new DiagnosticBag();
        var tokens = new Lexer(new SourceText("main.rgl", source), diagnostics).Tokenize();
        var program = new Binder(diagnostics).Bind(new Parser(tokens, diagnostics).Parse());
        Assert.True(program is not null, string.Join(" | ", diagnostics.Items.Select(d => d.Message)));

        var stops = new List<Stop>();
        var debugger = new Debugger
        {
            OnStop = info =>
            {
                var stop = new Stop(info.Reason, info.Position.StartPosition.Line.Value, [.. info.Stack.Select(f => f.Name)], info.Stack[0].Variables.ToDictionary(v => v.Name));
                stops.Add(stop);
                return decide(stop);
            },
        };
        setup(debugger);

        var output = new StringWriter();
        var code = new Interpreter(program, TextReader.Null, output, output, [], debugger).Run();
        return (stops, output.ToString(), code);
    }

    [Fact]
    public void Un_point_d_arret_arrete_avant_la_ligne_avec_la_pile_et_les_variables()
    {
        var (stops, output, code) = Run(Source, d => d.SetBreakpoints("main.rgl", [8]), _ => StepAction.Continue);

        var stop = Assert.Single(stops);
        Assert.Equal(("breakpoint", 8u), (stop.Reason, stop.Line));
        Assert.Equal(["t", "train"], stop.Stack);
        Assert.Equal("5", stop.Variables["a"].Value);
        Assert.Equal("int", stop.Variables["a"].Type);
        Assert.False(stop.Variables.ContainsKey("b"));    // pas encore déclarée
        Assert.Equal(("10", 0), (output, code));          // continuer mène au bout
    }

    [Fact]
    public void Entrer_dans_un_appel_arrete_dans_le_gear_appele_avec_ses_parametres()
    {
        var (stops, _, _) = Run(Source, d => d.SetBreakpoints("main.rgl", [8]), s => s.Line == 8 ? StepAction.StepIn : StepAction.Continue);

        Assert.Equal(2, stops.Count);
        Assert.Equal(("step", 2u), (stops[1].Reason, stops[1].Line));
        Assert.Equal(["doubler", "t", "train"], stops[1].Stack);
        Assert.Equal("5", stops[1].Variables["n"].Value);
    }

    [Fact]
    public void Passer_l_appel_s_arrete_a_la_ligne_suivante_du_meme_gear()
    {
        var (stops, _, _) = Run(Source, d => d.SetBreakpoints("main.rgl", [8]), s => s.Line == 8 ? StepAction.StepOver : StepAction.Continue);

        Assert.Equal(2, stops.Count);
        Assert.Equal(9u, stops[1].Line);
        Assert.Equal(["t", "train"], stops[1].Stack);
        Assert.Equal("10", stops[1].Variables["b"].Value);
    }

    [Fact]
    public void Sortir_du_gear_s_arrete_chez_l_appelant()
    {
        var (stops, _, _) = Run(Source, d => d.SetBreakpoints("main.rgl", [2]), s => s.Line == 2 ? StepAction.StepOut : StepAction.Continue);

        Assert.Equal(2, stops.Count);
        Assert.Equal(["t", "train"], stops[1].Stack);
        Assert.Equal(9u, stops[1].Line);
    }

    [Fact]
    public void Le_pas_a_pas_suit_chaque_ligne_jusqu_a_la_fin()
    {
        var (stops, output, _) = Run(Source, d => d.StopOnEntry = true, _ => StepAction.StepIn);

        Assert.Equal("entry", stops[0].Reason);
        Assert.Equal([12u, 7u, 8u, 2u, 3u, 9u], stops.Take(6).Select(s => s.Line));
        Assert.Equal("10", output);
    }

    [Fact]
    public void Une_valeur_composee_se_deplie()
    {
        var (stops, _, _) = Run("""
            mold P { int x; int y; }

            gear t(): void {
                [int] a: [1, 2, 3];
                P p: {x: 4, y: 5};
                `{p.x}` -> console;
            }

            !train |> t |> done;
            """, d => d.SetBreakpoints("main.rgl", [6]), _ => StepAction.Continue);

        var variables = Assert.Single(stops).Variables;
        Assert.Equal("[1, 2, 3]", variables["a"].Value);
        Assert.Equal(["[0]", "[1]", "[2]"], variables["a"].Children.Select(c => c.Name));
        Assert.Equal(["x: 4", "y: 5"], variables["p"].Children.Select(c => $"{c.Name}: {c.Value}"));
        Assert.Equal("{x: 4, y: 5}", variables["p"].Value);
    }

    [Fact]
    public void Sans_debogueur_ou_sans_point_d_arret_rien_ne_s_arrete()
    {
        var (stops, output, code) = Run(Source, d => d.SetBreakpoints("autre.rgl", [8]), _ => StepAction.Continue);

        Assert.Empty(stops);
        Assert.Equal(("10", 0), (output, code));
    }

    [Fact]
    public void Un_arret_dans_une_lambda_montre_sa_pile()
    {
        var (stops, _, _) = Run("""
            gear t(): void {
                [int] r: [1, 2] ||> (x) => x * 3;
                `{r}` -> console;
            }

            !train |> t |> done;
            """, d => d.SetBreakpoints("main.rgl", [2]), _ => StepAction.StepIn);

        Assert.Contains(stops, s => s.Stack[0] == "lambda" && s.Stack[1] == "t");
    }
}
