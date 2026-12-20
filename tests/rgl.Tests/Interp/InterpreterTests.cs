using Rgl.Binding;
using Rgl.Diagnostics;
using Rgl.Interp;
using Rgl.Parsing;
using Rgl.Syntax;
using Rgl.Text;

namespace Rgl.Tests.Interp;

/// <summary>L'interpréteur exécute l'IR liée sans C++ ni Zig (slice I.0 : nombres, chaînes, variables, gears, if, switch, console).</summary>
public class InterpreterTests
{
    private sealed record Outcome(int Code, string Output, string Error);

    /// <summary>Lie <paramref name="source"/> (qui doit être valide) et l'exécute avec <paramref name="input"/> sur la console.</summary>
    private static Outcome Run(string source, string input = "", params string[] args)
    {
        var diagnostics = new DiagnosticBag();
        var tokens = new Lexer(new SourceText("main.rgl", source), diagnostics).Tokenize();
        var unit = new Parser(tokens, diagnostics).Parse();
        var program = new Binder(diagnostics).Bind(unit);
        Assert.True(program is not null, "le programme de test ne se lie pas : " + string.Join(" | ", diagnostics.Items.Where(d => d.Level == DiagnosticLevel.Error).Select(d => d.Message)));

        var output = new StringWriter();
        var error = new StringWriter();
        var code = new Interpreter(program, new StringReader(input), output, error, args).Run();
        return new Outcome(code, output.ToString(), error.ToString());
    }

    [Fact]
    public void Un_train_qui_finit_par_done_rend_zero()
    {
        Assert.Equal(0, Run("!train |> done;").Code);
    }

    [Fact]
    public void Le_code_de_sortie_est_celui_du_train()
    {
        Assert.Equal(7, Run("!train |> $ 7;").Code);
    }

    [Fact]
    public void Un_fail_rend_un()
    {
        Assert.Equal(1, Run("!train |> fail;").Code);
    }

    [Fact]
    public void La_console_ecrit_un_gabarit_sans_retour_a_la_ligne()
    {
        var run = Run("""
            gear hello(): void {
                int a: 20;
                `a + 1 = {a + 1}` -> console;
            }

            !train |> hello |> done;
            """);

        Assert.Equal("a + 1 = 21", run.Output);
        Assert.Equal(0, run.Code);
    }

    [Fact]
    public void Les_flottants_et_les_booleens_s_ecrivent_comme_en_cpp()
    {
        var run = Run("""
            gear show(): void {
                `{2.5 * 2.0} {1 < 2} {0.1 + 0.2}` -> console;
            }

            !train |> show |> done;
            """);

        Assert.Equal("5.0 true 0.30000000000000004", run.Output);
    }

    [Fact]
    public void Un_gear_calcule_et_se_rappelle_lui_meme()
    {
        var run = Run("""
            gear pure fact(int n): int {
                if (n < 2) { return 1; }
                return n * fact(n - 1);
            }

            emit run(): uint {
                return fact(5) as uint;
            }

            !train |> run;
            """);

        Assert.Equal(120, run.Code);
    }

    [Fact]
    public void Une_recursion_trop_profonde_arrete_le_programme()
    {
        var run = Run("""
            gear pure down(int n): int {
                if (n eq 0) { return 0; }
                return 1 + down(n - 1);
            }

            emit run(): uint {
                return down(1000) as uint;
            }

            !train |> run;
            """);

        Assert.NotEqual(0, run.Code);
        Assert.Contains("récursion trop profonde", run.Error);
    }

    [Fact]
    public void Un_switch_prend_le_bon_cas_et_break_en_sort()
    {
        var run = Run("""
            gear pick(int v): void {
                switch (v) {
                    case 1: "un" -> console; break;
                    case 2, 3: "deux ou trois" -> console; break;
                    default: "autre" -> console;
                }
            }

            !train |> pick(3) |> done;
            """);

        Assert.Equal("deux ou trois", run.Output);
    }

    [Fact]
    public void Un_switch_sans_break_continue_dans_la_section_suivante()
    {
        var run = Run("""
            gear pick(int v): void {
                switch (v) {
                    case 1: "a" -> console;
                    case 2: "b" -> console; break;
                    default: "c" -> console;
                }
            }

            !train |> pick(1) |> done;
            """);

        Assert.Equal("ab", run.Output);
    }

    [Fact]
    public void Un_if_else_choisit_sa_branche_et_le_ternaire_aussi()
    {
        var run = Run("""
            gear test(int v): void {
                if (v > 5) { "grand " -> console; } else { "petit " -> console; }
                (v > 5 ? "oui" : "non") -> console;
            }

            !train |> test(9) |> done;
            """);

        Assert.Equal("grand oui", run.Output);
    }

    [Fact]
    public void Une_variable_se_reaffecte_et_s_incremente()
    {
        var run = Run("""
            gear test(): void {
                var n: 1;
                n <- n + 10;
                increment<5> n;
                `{n}` -> console;
            }

            !train |> test |> done;
            """);

        Assert.Equal("16", run.Output);
    }

    [Fact]
    public void Un_debordement_arrete_le_programme_en_mode_checked()
    {
        var run = Run("""
            gear big(int a): int {
                return a * 2;
            }

            emit run(): uint {
                return big(2000000000) as uint;
            }

            !train |> run;
            """);

        Assert.NotEqual(0, run.Code);
        Assert.Contains("débordement d'entier", run.Error);
        Assert.Contains("main.rgl:", run.Error);
    }

    [Fact]
    public void Une_division_entiere_par_zero_arrete_le_programme()
    {
        var run = Run("""
            gear divide(int a, int b): int {
                return a / b;
            }

            emit run(): uint {
                return divide(1, 0) as uint;
            }

            !train |> run;
            """);

        Assert.NotEqual(0, run.Code);
        Assert.Contains("division entière par zéro", run.Error);
    }

    [Fact]
    public void La_console_lit_une_ligne()
    {
        var run = Run("""
            gear greet(): void {
                var name <- console;
                `salut {name}` -> console;
            }

            !train |> greet |> done;
            """, input: "Ada\nautre\n");

        Assert.Equal("salut Ada", run.Output);
    }

    private static string Show(string body) =>
        Run("gear t(): void {\n" + body + "\n}\n!train |> t |> done;").Output;

    [Fact]
    public void Un_tableau_se_lit_grandit_et_compte_depuis_la_fin()
    {
        Assert.Equal("3 [1, 2, 3] 3 1 4", Show("""
            [int] a: [1, 2];
            a.push(3);
            `{a.length} {a} {a[-1]} {a[0]} {[1..4].length}` -> console;
            """));
    }

    [Fact]
    public void Un_index_hors_limites_arrete_le_programme()
    {
        var run = Run("""
            gear t(int i): void {
                [int] a: [1, 2];
                `{a[i]}` -> console;
            }
            !train |> t(5) |> done;
            """);

        Assert.NotEqual(0, run.Code);
        Assert.Contains("hors limites", run.Error);
    }

    [Fact]
    public void Une_affectation_copie_le_tableau()
    {
        Assert.Equal("[1, 2] [1, 2, 3]", Show("""
            [int] a: [1, 2];
            [int] b: a;
            b.push(3);
            `{a} {b}` -> console;
            """));
    }

    [Fact]
    public void Un_mold_se_construit_se_lit_et_se_modifie_avec_mut()
    {
        Assert.Equal("{x: 1, y: 2} 1 {x: 9, y: 2}", Show("""
            mut var p: {x: 1, y: 2};
            `{p} {p.x} ` -> console;
            p.x <- 9;
            `{p}` -> console;
            """));
    }

    [Fact]
    public void Un_dictionnaire_se_lit_et_s_ecrit_trie_par_cle()
    {
        Assert.Equal("[\"a\": 1, \"b\": 2] 2 true", Show("""
            var d: ["b": 2, "a": 1];
            `{d} {d["b"]} {d.has("a")}` -> console;
            """));
    }

    [Fact]
    public void Un_enum_s_ecrit_par_le_nom_de_sa_variante_et_se_compare()
    {
        var run = Run("""
            enum Color { Red, Green }

            gear t(): void {
                Color c: Color.Green;
                `{c} {c eq Color.Green}` -> console;
            }
            !train |> t |> done;
            """);

        Assert.Equal("Green true", run.Output);
    }

    [Fact]
    public void Un_nullable_se_remplace_par_son_defaut()
    {
        Assert.Equal("7 3", Show("""
            int? a: 7;
            int? b: null;
            `{a ?? 0} {b ?? 3}` -> console;
            """));
    }

    [Fact]
    public void Un_parcours_transforme_chaque_element_avec_son_rang()
    {
        Assert.Equal("[2, 4, 6] [1, 3, 5]", Show("""
            [int] a: [1, 2, 3];
            [int] b: a ||> (x) => x * 2;
            [int] c: a ||> (x, i) => x + i;
            `{b} {c}` -> console;
            """));
    }

    [Fact]
    public void Un_parcours_enchaine_ses_etapes_et_appelle_un_gear_nomme()
    {
        var run = Run("""
            gear pure double(int x): int => x * 2;

            gear t(): void {
                [int] r: [1, 2, 3] ||> double ||> (x) => x + 1;
                `{r}` -> console;
            }
            !train |> t |> done;
            """);

        Assert.Equal("[3, 5, 7]", run.Output);
    }

    [Fact]
    public void Une_accumulation_plie_les_elements_et_done_l_arrete()
    {
        Assert.Equal("10 6", Show("""
            int total: [1, 2, 3, 4] |+> 0 with (acc, x) => acc + x;
            int partial: [1, 2, 3, 4, 5] |+> 0 with (acc, x) => {
                if (x > 3) { done acc; }
                return acc + x;
            };
            `{total} {partial}` -> console;
            """));
    }

    [Fact]
    public void Une_lambda_valeur_capture_par_copie_et_un_gear_se_passe_comme_valeur()
    {
        Assert.Equal("11 17", Show("""
            var k: 10;
            var f: (int x) => x + k;
            k <- 99;
            `{f(1)} {f(-91) + 8 + 90}` -> console;
            """));
    }

    [Fact]
    public void Un_match_de_types_lie_la_valeur_du_membre()
    {
        Assert.Equal("entier 5 texte ab", Show("""
            int | string a: 5;
            int | string b: "ab";
            match (a) { int i |> { `entier {i} ` -> console; } string s |> { `texte {s}` -> console; } }
            match (b) { int i |> { `entier {i} ` -> console; } string s |> { `texte {s}` -> console; } }
            """));
    }

    [Fact]
    public void Un_resultat_se_lit_par_match_et_par_coalescence()
    {
        Assert.Equal("ok 3 err bad 3 9", Show("""
            int ! string a: ok(3);
            int ! string b: err("bad");
            match (a) { ok v |> { `ok {v} ` -> console; } err e |> { `err {e} ` -> console; } }
            match (b) { ok v |> { `ok {v} ` -> console; } err e |> { `err {e} ` -> console; } }
            `{a ?? 9} {b ?? 9}` -> console;
            """));
    }

    [Fact]
    public void Un_match_de_valeurs_donne_la_valeur_du_bras()
    {
        var run = Run("""
            gear name(int n): string {
                return match (n) {
                    case 1, 2 |> "petit";
                    case eval $ > 10 |> "grand";
                    default |> "autre";
                };
            }

            gear t(): void {
                `{name(2)} {name(11)} {name(5)}` -> console;
            }
            !train |> t |> done;
            """);

        Assert.Equal("petit grand autre", run.Output);
    }

    private static readonly string NL = Environment.NewLine;

    private const string Guards = """
        guard positive(int n): int {
            if (n < 0) { fail "négatif"; }
            return n;
        }

        emit report(Exception e): uint {
            `{e.message} @ {e.where}` -> console;
            return 3;
        }

        emit show(int n): uint {
            `ok {n}` -> console;
            return 0;
        }
        """;

    [Fact]
    public void Un_guard_qui_reussit_passe_sa_valeur_a_l_etape_suivante()
    {
        var run = Run(Guards + NL + "train 5 |> positive !> [report] |> show;");

        Assert.Equal("ok 5", run.Output);
        Assert.Equal(0, run.Code);
    }

    [Fact]
    public void Un_guard_qui_echoue_lance_son_rail_qui_recoit_l_erreur()
    {
        var run = Run(Guards + NL + "train -2 |> positive !> [report] |> show;");

        Assert.Contains("négatif @ ", run.Output);
        Assert.Equal(3, run.Code);
    }

    [Fact]
    public void Un_guard_sans_rail_fait_echouer_le_train()
    {
        var run = Run("""
            guard positive(int n): int {
                if (n < 0) { fail; }
                return n;
            }

            emit show(int n): uint {
                `ok {n}` -> console;
                return 0;
            }

            train -1 |> positive |> show;
            """);

        Assert.Equal(1, run.Code);
        Assert.Equal("", run.Output);
    }

    [Fact]
    public void Un_guard_qui_en_appelle_un_autre_propage_son_echec()
    {
        var run = Run("""
            guard divide(int a, int b): int {
                return a / b;
            }

            guard twice(int a, int b): int {
                return divide(a, b) * 2;
            }

            emit report(Exception e): uint {
                `{e.message}` -> console;
                return 4;
            }

            emit show(int n): uint {
                `{n}` -> console;
                return 0;
            }

            gear zero(): int => 0;

            train 8 |> twice(zero()) !> [report] |> show;
            """);

        Assert.Equal("division entière par zéro", run.Output);
        Assert.Equal(4, run.Code);
    }

    [Fact]
    public void Un_guard_ecrit_puis_relit_un_fichier_et_un_fichier_absent_suit_le_rail()
    {
        var directory = Path.Combine(Path.GetTempPath(), "rgl-interp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "a.txt").Replace("\\", "/");
            var program = $$"""
                guard ecrire(string chemin): string {
                    "bonjour" -> raw chemin;
                    var texte <- raw chemin;
                    return texte;
                }

                guard lire(string chemin): string {
                    var texte <- raw chemin;
                    return texte;
                }

                emit montrer(string t): uint {
                    `lu {t}` -> console;
                    return 0;
                }

                train "{{path}}" |> ecrire !> [$ 4] |> montrer;
                """;
            var written = Run(program);
            Assert.Equal((0, "lu bonjour"), (written.Code, written.Output));

            var missing = Run(program.Replace("ecrire !>", "lire !>").Replace(path, path + ".absent"));
            Assert.Equal(4, missing.Code);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Un_gear_async_ecrit_puis_relit_un_fichier_et_un_fichier_absent_donne_une_erreur()
    {
        var directory = Path.Combine(Path.GetTempPath(), "rgl-interp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "a.txt").Replace("\\", "/");
            var run = Run($$"""
                @async
                emit principal(): uint {
                    await writeAsync('{{path}}', 'bonjour');
                    var lu: await readAsync('{{path}}');
                    var absent: await readAsync('{{path}}.absent');
                    string genre: match (absent) { ok v |> 'ok'; err e |> `{e.kind}`; };
                    `{lu ?? ''} {genre}` -> console;
                    return 0;
                }
                !train |> principal;
                """);

            Assert.Equal((0, "bonjour IoError"), (run.Code, run.Output));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Les_flottants_s_ecrivent_comme_std_to_chars_fixe_ou_scientifique_le_plus_court()
    {
        Assert.Equal("1e+05 0.1 65504.0 1.5e-07 2.0 -4.0 1.1 [1.1, 2.5]", Show("""
            float f: 1.1;
            [float] fs: [1.1, 2.5];
            `{100000.0} {0.1} {65504.0} {0.00000015} {2.0} {-4.0} {f} {fs}` -> console;
            """));
    }

    [Fact]
    public void Un_bloc_cpp_de_la_std_a_son_equivalent_et_un_programme_de_chaines_et_de_maths_s_interprete()
    {
        using var directory = new TempDirectory();
        var diagnostics = new DiagnosticBag();
        var modules = Rgl.Project.SourceGraph.Load(new SourceText("main.rgl", """
            gear t(): void {
                var racine: std.sqrt(16.0);
                `{'bonjour'.substring(0, 3)} {'a,b,c'.split(',').join('-')} {'été'.toUpper()} {racine ?? 0.0}` -> console;
            }
            !train |> t |> done;
            """), directory.Path, diagnostics);
        var program = new Binder(diagnostics).Bind(modules!);
        Assert.True(program is not null, string.Join(" | ", diagnostics.Items.Select(d => d.Message)));

        Assert.Null(Interpreter.UnsupportedNative(program));
        var output = new StringWriter();
        Assert.Equal(0, new Interpreter(program, TextReader.Null, output, output, []).Run());
        Assert.Equal("bon a-b-c éTé 4.0", output.ToString());   // toUpper ne change que l'ASCII, comme le runtime
    }

    /// <summary>Un nœud d'IR que l'interpréteur ne connaît pas, pour vérifier comment il le signale.</summary>
    private sealed record UnknownNode(SourceSpan Span) : IR.Expressions.IrExpression(Span, IR.Types.PrimitiveType.Int);

    [Fact]
    public void Un_nœud_non_pris_en_charge_est_signale_sans_planter()
    {
        var diagnostics = new DiagnosticBag();
        var source = new SourceText("main.rgl", "!train |> done;");
        var tokens = new Lexer(source, diagnostics).Tokenize();
        var program = new Binder(diagnostics).Bind(new Parser(tokens, diagnostics).Parse());
        Assert.NotNull(program);

        var span = new SourceSpan(source, 0, 1);
        var withUnknown = program with { Statements = [new IR.Statements.IrExpressionStatement(span, new UnknownNode(span)), .. program.Statements] };

        var e = Assert.Throws<InterpreterUnsupportedException>(() => new Interpreter(withUnknown, TextReader.Null, TextWriter.Null, TextWriter.Null, []).Run());
        Assert.Contains("pas encore pris en charge", e.Message);
    }
}
