using Rgl.Cli;
using Rgl.Diagnostics;
using Rgl.Lsp;
using Rgl.Project;

namespace Rgl.Tests;

/// <summary>Les fonctionnalités instables (étiquette, avertissement W072) et les versions de sécurité (W073).</summary>
public class UnstableAndSecurityTests
{
    private static (int Code, string Error) Compile(string manifestExtra, string program, IReadOnlyList<SecurityReleases.Release>? security = null, RglVersion? compiler = null)
    {
        using var project = new TempDirectory();
        project.File("rgl.json", $"{{\"name\":\"p\",\"version\":\"1.0.0\",\"rgl\":\"A.a\"{manifestExtra}}}");
        project.File("main.rgl", program);
        using var cache = new TempDirectory();
        var error = new StringWriter();
        var context = new CliContext(new StringWriter(), error, project.Path, cache.Path, Compiler: compiler, Security: security);
        var code = CliRunner.Run(["compile", "-d", ".", "--emit-cpp"], context);
        return (code, error.ToString());
    }

    private const string Plain = "!train |> $ 0;\n";
    private const string Unsafe = "unsafe f(): int { ptr<int> p: 1; return *p; }\n!train |> $ 0;\n";

    [Fact]
    public void Un_programme_sans_fonctionnalite_instable_n_avertit_pas()
    {
        Assert.DoesNotContain("W072", Compile("", Plain).Error);
    }

    [Fact]
    public void Unsafe_avertit_W072_avec_la_fonctionnalite_nommee()
    {
        var (_, error) = Compile("", Unsafe);

        Assert.Contains("avertissement[W072]", error);
        Assert.Contains("(unsafe)", error);
        Assert.Contains("\"unstable\": true", error);
    }

    [Fact]
    public void La_cle_unstable_fait_taire_W072()
    {
        Assert.DoesNotContain("W072", Compile(",\"unstable\":true", Unsafe).Error);
    }

    [Fact]
    public void Une_cle_unstable_qui_n_est_pas_un_booleen_est_une_erreur()
    {
        var (code, error) = Compile(",\"unstable\":\"oui\"", Plain);

        Assert.Equal(CliRunner.Failure, code);
        Assert.Contains("unstable", error);
    }

    [Fact]
    public void Un_import_de_la_std_instable_est_signale_par_sa_fonctionnalite()
    {
        var (_, error) = Compile("", "use <Xml> only {XmlNode};\n!train |> $ 0;\n");

        Assert.Contains("avertissement[W072]", error);
        Assert.Contains("(XML)", error);
    }

    [Fact]
    public void Les_fonctionnalites_se_listent_une_fois_chacune()
    {
        var (_, error) = Compile("", "use <Xml> only {XmlNode};\nunsafe f(): int { ptr<int> p: 1; return *p; }\nunsafe g(): int { ptr<int> p: 1; return *p; }\n!train |> $ 0;\n");

        Assert.Contains("(XML, unsafe)", error);
    }

    // ----- versions de sécurité -----

    private static readonly SecurityReleases.Release Fix = new(Parse("s-A.a.0"), "corrige un dépassement dans une conversion");

    private static RglVersion Parse(string text)
    {
        Assert.True(RglVersion.TryParse(text, out var version));
        return version;
    }

    [Fact]
    public void Une_version_de_securite_connue_pour_la_version_du_compilateur_avertit_W073()
    {
        var (code, error) = Compile("", Plain, [Fix], Parse("A.a.3"));

        Assert.True(CliRunner.Success == code, error);
        Assert.Contains("avertissement[W073]", error);
        Assert.Contains("s-A.a.0", error);
        Assert.Contains("corrige un dépassement", error);
    }

    [Fact]
    public void Une_version_de_securite_d_une_autre_mineure_n_avertit_pas()
    {
        Assert.DoesNotContain("W073", Compile("", Plain, [Fix], Parse("A.b.0")).Error);
    }

    [Fact]
    public void Le_compilateur_de_securite_lui_meme_n_avertit_pas()
    {
        Assert.DoesNotContain("W073", Compile("", Plain, [Fix], Parse("s-A.a.0")).Error);
    }

    // ----- survol -----

    private static string Hover(string text, string word)
    {
        using var directory = new TempDirectory();
        directory.File("rgl.json", "{\"name\":\"p\",\"version\":\"1.0.0\",\"rgl\":\"A.a\"}");
        var path = directory.File("main.rgl", text);
        var project = new ProjectIndex().Open(path, _ => null);
        var document = SemanticDocument.Create(path, text, project);
        return HoverProvider.At(document, text.IndexOf(word, StringComparison.Ordinal))!.Markdown;
    }

    [Fact]
    public void Le_survol_d_un_mot_instable_porte_l_etiquette_et_pas_celui_d_un_mot_stable()
    {
        Assert.Contains("Instable", Hover("unsafe f(): int { return 1; }\n!train |> $ 0;\n", "unsafe"));
        Assert.DoesNotContain("Instable", Hover("gear f(): int { return 1; }\n!train |> $ 0;\n", "gear"));
    }

    [Fact]
    public void Le_survol_d_un_nom_de_la_std_instable_porte_l_etiquette()
    {
        var hover = Hover("use <Crypto> only {sha256};\n!train |> $ 0;\n", "sha256");

        Assert.Contains("Instable", hover);
        Assert.Contains("Crypto", hover);
    }
}
