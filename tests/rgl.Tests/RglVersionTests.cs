using Rgl.Diagnostics;
using Rgl.Project;
using Rgl.Project.Packages;

namespace Rgl.Tests;

/// <summary>La notation des versions du compilateur en lettres et la clé <c>rgl</c> des projets et des paquets.</summary>
public class RglVersionTests
{
    [Theory]
    [InlineData("A.a", "A.a")]
    [InlineData("A.c.3", "A.c.3")]
    [InlineData("A.a-beta.2", "A.a-beta.2")]
    [InlineData("s-A.a.0", "s-A.a.0")]
    [InlineData("B.z", "B.z")]
    [InlineData("A.aa", "A.aa")]
    [InlineData("AA.ab.10", "AA.ab.10")]
    public void Une_version_se_lit_et_se_reecrit_a_l_identique(string text, string expected)
    {
        Assert.True(RglVersion.TryParse(text, out var version));
        Assert.Equal(expected, version.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("1.0.0")]
    [InlineData("A")]
    [InlineData("a.A")]
    [InlineData("A.a.b")]
    [InlineData("A.a.01")]
    [InlineData("vA.a")]
    [InlineData("A.a-beta.1.2")]
    [InlineData("A.a.1-beta.1")]
    [InlineData("s-A.a")]
    [InlineData("s-A.a.0-beta.1")]
    [InlineData("A.a-beta.x")]
    public void Une_version_mal_ecrite_est_refusee(string text)
    {
        Assert.False(RglVersion.TryParse(text, out _));
    }

    [Fact]
    public void Apres_z_les_mineures_continuent_comme_les_colonnes_d_un_tableur()
    {
        RglVersion.TryParse("A.z", out var z);
        RglVersion.TryParse("A.aa", out var aa);
        RglVersion.TryParse("A.ab", out var ab);

        Assert.True(z.CompareLanguage(aa) < 0);
        Assert.True(aa.CompareLanguage(ab) < 0);
        Assert.Equal(26u, z.Minor);
        Assert.Equal(27u, aa.Minor);
    }

    [Theory]
    [InlineData("A.a", true)]       // la bêta de A.a convient à A.a
    [InlineData("A.b", false)]      // mineure plus récente
    [InlineData("B.a", false)]      // majeure plus récente
    [InlineData("A.a.3", false)]    // un patch ne se demande pas
    [InlineData("A.a-beta.1", false)]
    [InlineData("s-A.a.0", false)]
    [InlineData("0", false)]
    [InlineData("", false)]
    public void Une_exigence_se_compare_a_la_version_du_compilateur(string required, bool accepted)
    {
        var diagnostics = new DiagnosticBag();

        Assert.Equal(accepted, RglVersion.Current.Accepts(required, "rgl.json", diagnostics));
        Assert.Equal(!accepted, diagnostics.Items.Any(d => d.Code == DiagnosticCodes.LanguageVersion));
    }

    [Fact]
    public void Un_compilateur_plus_recent_dit_que_la_majeure_a_change()
    {
        RglVersion.TryParse("B.a", out var compiler);
        var diagnostics = new DiagnosticBag();

        Assert.False(compiler.Accepts("A.c", "rgl.json", diagnostics));
        var error = Assert.Single(diagnostics.Items);
        Assert.Contains("majeure A", error.Message);
        Assert.Contains("rgl migrate", error.Message);
    }

    [Fact]
    public void Un_compilateur_de_la_meme_majeure_et_de_mineure_superieure_convient()
    {
        RglVersion.TryParse("A.d.2", out var compiler);

        Assert.True(compiler.Accepts("A.c", "rgl.json", new DiagnosticBag()));
    }

    [Fact]
    public void Un_projet_qui_demande_une_version_plus_recente_est_refuse()
    {
        using var dir = new TempDirectory();
        dir.File("rgl.json", """{"name":"p","version":"1.0.0","rgl":"A.z"}""");
        var diagnostics = new DiagnosticBag();

        Assert.Null(ProjectManifest.Load(Path.Combine(dir.Path, "rgl.json"), diagnostics));
        Assert.Contains(diagnostics.Items, d => d.Code == DiagnosticCodes.LanguageVersion && d.Message.Contains("installe une version plus récente"));
    }

    [Fact]
    public void Un_paquet_qui_demande_une_version_plus_recente_est_refuse()
    {
        using var dir = new TempDirectory();
        dir.File("rgl.json", """{"name":"json","version":"1.0.0","rgl":"B.a"}""");
        var diagnostics = new DiagnosticBag();

        Assert.Null(PackageManifest.Load(Path.Combine(dir.Path, "rgl.json"), diagnostics, "github.com/alice/json 1.0.0"));
        Assert.Contains(diagnostics.Items, d => d.Code == DiagnosticCodes.LanguageVersion && d.Message.Contains("github.com/alice/json"));
    }

    [Fact]
    public void La_cle_rgl_d_un_paquet_est_facultative_a_la_lecture_et_exigee_a_la_publication()
    {
        using var dir = new TempDirectory();
        dir.File("rgl.json", """{"name":"json","version":"1.0.0"}""");
        var path = Path.Combine(dir.Path, "rgl.json");

        Assert.NotNull(PackageManifest.Load(path, new DiagnosticBag()));
        var diagnostics = new DiagnosticBag();
        Assert.Null(PackageManifest.Load(path, diagnostics, requireRgl: true));
        Assert.Contains(diagnostics.Items, d => d.Code == DiagnosticCodes.LanguageVersion);
    }

    [Fact]
    public void La_version_du_compilateur_est_celle_que_declare_rgl_csproj()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "rgl.csproj"))) directory = directory.Parent;
        Assert.NotNull(directory);

        var declared = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(directory.FullName, "rgl.csproj")), "<RglVersion>([^<]+)</RglVersion>");
        Assert.True(declared.Success);
        Assert.True(RglVersion.TryParse(declared.Groups[1].Value, out var expected));
        Assert.Equal(expected, RglVersion.Current);
        Assert.Equal(expected.Requirement.ToString(), RglVersion.CurrentRequirement);
    }
}
