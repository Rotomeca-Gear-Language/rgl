using Rgl.Binding;
using Rgl.Diagnostics;
using Rgl.Project;
using Rgl.Text;

namespace Rgl.Tests;

/// <summary><c>@deprecated</c> sur toutes les déclarations : mold, champ, enum, variante, ingot, constante, membre d'extension.</summary>
public class DeprecatedEverywhereTests
{
    private static (string[] Errors, string[] Warnings) Diagnose(string content, params (string Name, string Content)[] others)
    {
        using var directory = new TempDirectory();
        foreach (var (name, text) in others) directory.File(name, text);
        var path = directory.File("main.rgl", content);
        var diagnostics = new DiagnosticBag();
        var modules = SourceGraph.Load(new SourceText(path, content), directory.Path, diagnostics);
        if (modules is not null) new Binder(diagnostics).Bind(modules);
        string[] Of(DiagnosticLevel level) => [.. diagnostics.Items.Where(d => d.Level == level).Select(d => d.Code + " " + d.Message)];
        return (Of(DiagnosticLevel.Error), Of(DiagnosticLevel.Warning));
    }

    private static string[] Deprecations(string content, params (string Name, string Content)[] others)
    {
        var (errors, warnings) = Diagnose(content, others);
        Assert.Empty(errors);
        return [.. warnings.Where(w => w.StartsWith("W061", StringComparison.Ordinal))];
    }

    [Fact]
    public void Un_mold_obsolete_avertit_quand_son_type_est_ecrit()
    {
        var found = Deprecations("""
            @deprecated("Utiliser Vec3")
            mold Vec2 { float x; float y; }

            gear longueur(Vec2 v): float => v.x;
            train |> done;
            """);

        var one = Assert.Single(found);
        Assert.Contains("Vec2", one);
        Assert.Contains("Utiliser Vec3", one);
    }

    [Fact]
    public void Un_champ_obsolete_avertit_en_lecture_et_dans_une_valeur()
    {
        var found = Deprecations("""
            mold Joueur {
                string nom;
                @deprecated("Utiliser nom")
                string pseudo: "";
            }

            gear lire(Joueur j): string => j.pseudo;
            gear creer(): Joueur => {nom: "a", pseudo: "b"};
            train |> done;
            """);

        Assert.Equal(2, found.Length);
        Assert.All(found, w => Assert.Contains("Joueur.pseudo", w));
    }

    [Fact]
    public void Une_variante_obsolete_avertit_et_pas_les_autres()
    {
        var found = Deprecations("""
            enum Direction {
                North,
                @deprecated("Utiliser North")
                Up,
                South,
            }

            gear f(): Direction => Direction.Up;
            gear g(): Direction => Direction.North;
            train |> done;
            """);

        var one = Assert.Single(found);
        Assert.Contains("Direction.Up", one);
    }

    [Fact]
    public void Un_enum_un_ingot_et_une_constante_obsoletes_avertissent()
    {
        var found = Deprecations("""
            @deprecated
            enum Couleur { Rouge, Vert }

            @deprecated("plus d'identifiant")
            ingot UserId: long;

            @deprecated("Utiliser LIMITE")
            const int MAX: 10;

            gear a(): Couleur => Couleur.Rouge;
            gear b(UserId id): long => id°;
            gear c(): int => MAX;
            train |> done;
            """);

        Assert.Contains(found, w => w.Contains("Couleur"));
        Assert.Contains(found, w => w.Contains("UserId"));
        Assert.Contains(found, w => w.Contains("MAX") && w.Contains("Utiliser LIMITE"));
    }

    [Fact]
    public void Un_usage_depuis_une_declaration_obsolete_ne_previent_pas()
    {
        var found = Deprecations("""
            @deprecated
            mold Ancien { int x; }

            @deprecated
            mold Autre { Ancien a; }

            @deprecated
            gear vieux(Ancien a): int => a.x;
            train |> done;
            """);

        Assert.Empty(found);
    }

    [Fact]
    public void Une_declaration_obsolete_jamais_utilisee_n_avertit_pas()
    {
        Assert.Empty(Deprecations("""
            @deprecated
            mold Ancien { int x; }
            train |> done;
            """));
    }

    [Fact]
    public void Une_constante_d_extension_obsolete_avertit()
    {
        var found = Deprecations("""
            use <Math> only {sqrt};
            import Formes;

            gear f(): Formes.Carre => Formes.Carre.Zero;
            train |> done;
            """, ("Formes.forge", """
            forge: gears
            description: 'formes'

            mold Carre { float cote; }

            extend Carre {
                @deprecated("Utiliser Carre.Vide")
                const Carre Zero: {cote: 0.0};
                const Carre Vide: {cote: 0.0};
            }
            """));

        var one = Assert.Single(found);
        Assert.Contains("Carre.Zero", one);
    }

    [Fact]
    public void Un_gear_d_extension_obsolete_avertit()
    {
        var found = Deprecations("""
            import Formes;

            gear f(Formes.Carre c): float => c.aire();
            train |> done;
            """, ("Formes.forge", """
            forge: gears
            description: 'formes'

            mold Carre { float cote; }

            extend Carre {
                @deprecated("Utiliser surface")
                gear aire(this Carre c): float => c.cote * c.cote;
            }
            """));

        Assert.Contains(found, w => w.Contains("aire"));
    }

    [Fact]
    public void Un_champ_obsolete_repris_par_un_spread_avertit_toujours()
    {
        var found = Deprecations("""
            mold Base {
                string nom;
                @deprecated("Utiliser nom")
                string pseudo: "";
            }

            mold Joueur {
                ...Base;
                int niveau;
            }

            gear lire(Joueur j): string => j.pseudo;
            gear creer(): Joueur => {nom: "a", niveau: 1, pseudo: "b"};
            train |> done;
            """);

        Assert.Equal(2, found.Length);
        Assert.All(found, w => Assert.Contains("pseudo", w));
    }

    [Fact]
    public void Un_mold_generique_obsolete_avertit_a_l_usage_de_son_nom()
    {
        var found = Deprecations("""
            @deprecated("Utiliser Couple")
            mold Paire<T> { T a; T b; }

            gear premier(Paire<int> p): int => p.a;
            gear creer(): Paire<int> => new Paire {a: 1, b: 2};
            train |> done;
            """);

        Assert.NotEmpty(found);
        Assert.All(found, w => Assert.Contains("Paire", w));
        Assert.Equal(3, found.Length);
    }

    [Theory]
    [InlineData("mold M {\n    @tap(`x` -> console)\n    int x;\n}\ntrain |> done;")]
    [InlineData("enum E {\n    @async\n    A,\n    B,\n}\ntrain |> done;")]
    public void Seule_deprecated_se_pose_sur_un_champ_ou_une_variante(string content)
    {
        var (errors, _) = Diagnose(content);

        Assert.Contains(errors, e => e.StartsWith("E125", StringComparison.Ordinal));
    }
}
