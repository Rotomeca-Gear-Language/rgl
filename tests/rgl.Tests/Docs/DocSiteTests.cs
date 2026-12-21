using Rgl.Cli;
using Rgl.Docs;
using Rgl.Docs.Site;
using Rgl.Diagnostics;
using Rgl.Parsing;
using Rgl.Syntax;
using Rgl.Text;
using Xunit;

namespace Rgl.Tests.Docs;

/// <summary>Le site statique de <c>rgl doc</c> : pages, liens relatifs, échappement, coloration.</summary>
public class DocSiteTests
{
    private const string Geometry = """
        forge: mold
        description: 'Formes'

        /// Un vecteur <b>plan</b>.
        /// <typeparam name="T">Le type.</typeparam>
        mold Vec2<T> {
            /// Abscisse.
            T x;
        }

        /// Une direction.
        enum Dir {
            /// Haut.
            Up,
            Down
        }
        """;

    private const string Tools = """
        forge: gears
        description: 'Aides'

        import Geometry;

        /// Crée un vecteur nul, voir <see cref="Vec2"/> et <see cref="Inconnu"/>.
        gear zero(): Vec2<int> => {x: 0};

        /// Additionne.
        /// <param name="a">Le premier.</param>
        gear add(int a, int b): int => a + b;

        /// Additionne trois.
        gear add(int a, int b, int c): int => a + b + c;

        /// Parse.
        /// <fails type="Exception">Texte invalide.</fails>
        guard parse(string s): int { return s as! int; }

        /// Doublement.
        extend int {
            /// Le double.
            gear pure twice(this int v): int => v * 2;
        }

        gear _cache(): int => 1;
        """;

    private static (TempDirectory Project, int Exit) Generate(params string[] extra)
    {
        var directory = new TempDirectory();
        directory.File("rgl.json", "{ \"name\": \"demo\", \"version\": \"0.1.0\", \"rgl\": \"A.a\" }");
        directory.File("README.md", "# Démo\n\nVoir `Vec2` <script>alert(1)</script>.\n\n## Usage\n\n```rgl\nint n: 3;\n```\n");
        directory.File("Geometry.forge", Geometry);
        directory.File("Tools.forge", Tools);
        directory.File("main.rgl", "import Tools;\nimport Geometry;\n!train |> done;");
        var output = new StringWriter();
        var exit = CliRunner.Run(["doc", "-d", directory.Path, .. extra], new CliContext(output, new StringWriter(), directory.Path, directory.Path));
        return (directory, exit);
    }

    private static string Read(TempDirectory project, string relative) => File.ReadAllText(Path.Combine(project.Path, "out", "docs", relative));

    [Fact]
    public void Le_site_ecrit_une_page_par_declaration_dans_un_dossier_par_module()
    {
        var (project, exit) = Generate();
        using var _ = project;

        Assert.Equal(CliRunner.Success, exit);
        foreach (var page in new[] { "index.html", "api/Geometry/Vec2.html", "api/Geometry/Dir.html", "api/Tools/zero.html", "api/Tools/add.html", "api/Tools/parse.html", "api/Tools/extend-int.html", "api.json", "api.xml",
                     "_assets/rgl-doc.css", "_assets/rgl-doc.js", "_assets/rotomeca/tokens.css", "_assets/rotomeca/components/bundle.js" })
            Assert.True(File.Exists(Path.Combine(project.Path, "out", "docs", page)), page);
        Assert.False(File.Exists(Path.Combine(project.Path, "out", "docs", "api", "Tools", "_cache.html")));
    }

    [Fact]
    public void Private_ajoute_ce_qui_est_cache()
    {
        var (project, _) = Generate("--private");
        using var _ = project;

        Assert.True(File.Exists(Path.Combine(project.Path, "out", "docs", "api", "Tools", "_cache.html")) || Directory.GetFiles(Path.Combine(project.Path, "out", "docs", "api", "Tools"), "*cache*").Length > 0);
    }

    [Fact]
    public void Les_surcharges_partagent_une_page_avec_une_ancre_chacune()
    {
        var (project, _) = Generate();
        using var _ = project;

        var page = Read(project, "api/Tools/add.html");

        Assert.Contains("id=\"add-1\"", page);
        Assert.Contains("id=\"add-2\"", page);
    }

    [Fact]
    public void Les_champs_et_les_variantes_sont_dans_la_page_de_leur_conteneur()
    {
        var (project, _) = Generate();
        using var _ = project;

        Assert.Contains("Abscisse.", Read(project, "api/Geometry/Vec2.html"));
        Assert.Contains("Haut.", Read(project, "api/Geometry/Dir.html"));
        Assert.False(File.Exists(Path.Combine(project.Path, "out", "docs", "api", "Geometry", "x.html")));
    }

    [Fact]
    public void Un_gear_qui_renvoie_un_type_du_meme_module_apparait_aussi_sur_la_page_du_type()
    {
        // « zero » est dans Tools et Vec2 dans Geometry : pas de section « Création ». Le même module, lui, l'a.
        using var directory = new TempDirectory();
        directory.File("rgl.json", "{ \"name\": \"d\", \"version\": \"0.1.0\", \"rgl\": \"A.a\" }");
        directory.File("Shapes.forge", "forge: gears\ndescription: 'x'\n\n/// Un point.\nmold Pt { int x; }\n\n/// Crée un point.\ngear origin(): Pt => {x: 0};\n");
        directory.File("main.rgl", "import Shapes;\n!train |> done;");
        CliRunner.Run(["doc", "-d", directory.Path], new CliContext(new StringWriter(), new StringWriter(), directory.Path, directory.Path));

        Assert.Contains("id=\"creation\"", Read(directory, "api/Shapes/Pt.html"));
        Assert.Contains("Crée un point.", Read(directory, "api/Shapes/Pt.html"));
    }

    [Fact]
    public void Les_extensions_d_un_type_inconnu_ont_leur_propre_page_et_les_liens_sont_relatifs()
    {
        var (project, _) = Generate();
        using var _ = project;

        var page = Read(project, "api/Tools/extend-int.html");

        Assert.Contains("twice", page);
        Assert.Contains("href=\"../../index.html\"", page);
        Assert.Contains("href=\"../../_assets/rgl-doc.css\"", Read(project, "api/Tools/parse.html").Replace("src=", "href="));
        Assert.DoesNotContain("href=\"/", page);
    }

    [Fact]
    public void Un_cref_resolu_devient_un_lien_et_un_inconnu_reste_du_code()
    {
        var (project, _) = Generate();
        using var _ = project;

        var page = Read(project, "api/Tools/zero.html");

        Assert.Contains("<a href=\"../Geometry/Vec2.html\"><code>Vec2</code></a>", page);
        Assert.Contains("<code>Inconnu</code>", page);
        Assert.DoesNotContain("href=\"Inconnu", page);
    }

    [Fact]
    public void Le_html_brut_du_readme_et_des_commentaires_est_echappe()
    {
        var (project, _) = Generate();
        using var _ = project;

        Assert.DoesNotContain("<script>alert", Read(project, "index.html"));
        Assert.Contains("&lt;script&gt;", Read(project, "index.html"));
        Assert.DoesNotContain("<b>plan</b>", Read(project, "api/Geometry/Vec2.html"));
    }

    [Fact]
    public void L_accueil_liste_les_modules_avec_leur_description()
    {
        var (project, _) = Generate();
        using var _ = project;

        var index = Read(project, "index.html");

        Assert.Contains("class=\"display\"", index);
        Assert.Contains("heading=\"Geometry\"", index);
        Assert.Contains("Formes", index);
        Assert.Contains("Aides", index);
        Assert.Contains("data-theme=\"code-dark\"", index);
    }

    [Fact]
    public void Un_deuxieme_passage_remplace_le_dossier_entier()
    {
        var (project, _) = Generate();
        using var _ = project;
        File.WriteAllText(Path.Combine(project.Path, "out", "docs", "ancien.html"), "x");

        CliRunner.Run(["doc", "-d", project.Path], new CliContext(new StringWriter(), new StringWriter(), project.Path, project.Path));

        Assert.False(File.Exists(Path.Combine(project.Path, "out", "docs", "ancien.html")));
    }

    #region Runtime C++ (Doxygen)

    private sealed class FakeDoxygen(bool available) : Rgl.Cli.IDoxygenRunner
    {
        public string? Configuration { get; private set; }
        public bool IsAvailable => available;

        public (int Exit, string Output)? Run(string workingDirectory, string configuration)
        {
            Configuration = File.ReadAllText(configuration);
            var output = Path.Combine(workingDirectory, "cpp");
            File.WriteAllText(Path.Combine(output, "index.html"), "<html><body class=\"x\"><p>Doxygen</p></body></html>");
            return (0, "");
        }
    }

    [Fact]
    public void Cpp_relie_le_site_et_la_documentation_doxygen_dans_les_deux_sens()
    {
        using var directory = new TempDirectory();
        directory.File("rgl.json", "{ \"name\": \"d\", \"version\": \"0.1.0\", \"rgl\": \"A.a\" }");
        directory.File("main.rgl", "!train |> done;");
        var doxygen = new FakeDoxygen(available: true);

        var exit = CliRunner.Run(["doc", "-d", directory.Path, "--cpp"], new CliContext(new StringWriter(), new StringWriter(), directory.Path, directory.Path, Doxygen: doxygen));

        Assert.Equal(CliRunner.Success, exit);
        Assert.Contains("include", doxygen.Configuration);
        Assert.Contains("href=\"cpp/index.html\"", Read(directory, "index.html"));
        Assert.Contains("href=\"../index.html\">← Documentation RGL", Read(directory, "cpp/index.html"));
    }

    [Fact]
    public void Cpp_sans_doxygen_echoue_sans_rien_ecrire()
    {
        using var directory = new TempDirectory();
        directory.File("rgl.json", "{ \"name\": \"d\", \"version\": \"0.1.0\", \"rgl\": \"A.a\" }");
        directory.File("main.rgl", "!train |> done;");
        var error = new StringWriter();

        var exit = CliRunner.Run(["doc", "-d", directory.Path, "--cpp"], new CliContext(new StringWriter(), error, directory.Path, directory.Path, Doxygen: new FakeDoxygen(available: false)));

        Assert.Equal(CliRunner.Failure, exit);
        Assert.Contains("Doxygen", error.ToString());
        Assert.False(Directory.Exists(Path.Combine(directory.Path, "out", "docs")));
    }

    [Fact]
    public void Website_fait_rediriger_l_index_garde_l_accueil_et_ajoute_le_bouton_apres_le_runtime_cpp()
    {
        using var directory = new TempDirectory();
        directory.File("rgl.json", "{ \"name\": \"d\", \"version\": \"0.1.0\", \"rgl\": \"A.a\" }");
        directory.File("main.rgl", "!train |> done;");

        var exit = CliRunner.Run(["doc", "-d", directory.Path, "--cpp", "--website", "https://exemple.test/rgl"], new CliContext(new StringWriter(), new StringWriter(), directory.Path, directory.Path, Doxygen: new FakeDoxygen(available: true)));

        Assert.Equal(CliRunner.Success, exit);
        var index = Read(directory, "index.html");
        Assert.Contains("url=https://exemple.test/rgl", index);
        Assert.Contains("location.replace(\"https://exemple.test/rgl\")", index);
        var home = Read(directory, "accueil.html");
        Assert.Contains("href=\"https://exemple.test/rgl\" rel=\"noopener\">Site web</a>", home);
        Assert.True(home.IndexOf("Runtime C++</a>", StringComparison.Ordinal) < home.IndexOf(">Site web</a>", StringComparison.Ordinal));
        Assert.Contains("href=\"accueil.html\"", home);
        Assert.DoesNotContain("rd-website", home); // même bouton que « Runtime C++ » : aucun style à part
        Assert.Contains("href=\"../accueil.html\">← Documentation RGL", Read(directory, "cpp/index.html"));
    }

    [Fact]
    public void Sans_website_l_index_reste_l_accueil_et_une_adresse_invalide_est_refusee()
    {
        using var directory = new TempDirectory();
        directory.File("rgl.json", "{ \"name\": \"d\", \"version\": \"0.1.0\", \"rgl\": \"A.a\" }");
        directory.File("main.rgl", "!train |> done;");

        Assert.Equal(CliRunner.Success, CliRunner.Run(["doc", "-d", directory.Path], new CliContext(new StringWriter(), new StringWriter(), directory.Path, directory.Path)));
        Assert.DoesNotContain("Site web", Read(directory, "index.html"));
        Assert.False(File.Exists(Path.Combine(directory.Path, "out", "docs", "accueil.html")));

        var error = new StringWriter();
        Assert.Equal(CliRunner.UsageError, CliRunner.Run(["doc", "-d", directory.Path, "--website", "pas-une-adresse"], new CliContext(new StringWriter(), error, directory.Path, directory.Path)));
        Assert.Contains("--website", error.ToString());
    }

    #endregion

    #region Coloration

    [Theory]
    [InlineData("gear", "k")]
    [InlineData("int", "t")]
    [InlineData("'a'", "s")]
    [InlineData("42", "n")]
    [InlineData("// note", "c")]
    public void La_coloration_donne_une_classe_a_chaque_sorte_de_jeton(string code, string @class)
    {
        Assert.Contains($"<span class=\"{@class}\">{System.Net.WebUtility.HtmlEncode(code)}</span>", DocHighlighter.Html(code));
    }

    [Fact]
    public void La_coloration_distingue_les_gears_les_types_de_use_et_echappe()
    {
        var html = DocHighlighter.Html("use <Math> only {sqrt};\ngear f(): int => 1 < 2;");

        Assert.Contains("<span class=\"t\">Math</span>", html);
        Assert.Contains("<span class=\"f\">f</span>", html);
        Assert.Contains("&lt;", html);
    }

    [Fact]
    public void Un_bloc_d_une_autre_langue_n_est_pas_colore()
    {
        var html = DocMarkdown.Render("```sh\ngear x\n```").Html;

        Assert.DoesNotContain("class=\"k\"", html);
        Assert.Contains("gear x", html);
    }

    #endregion

    #region Std

    [Fact]
    public void Le_site_de_la_std_n_a_ni_page_vide_ni_cref_non_resolu()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "..", "std"));
        var entries = new List<DocEntry>();
        var descriptions = new Dictionary<string, string>();
        foreach (var file in Directory.EnumerateFiles(root, "*.forge", SearchOption.AllDirectories).Order())
        {
            var source = new SourceText("std-" + Path.GetFileName(file), File.ReadAllText(file));
            var tokens = new Lexer(source, new DiagnosticBag()).Tokenize();
            var unit = new Parser(tokens, new DiagnosticBag()).Parse();
            entries.AddRange(DocCollector.Collect(Path.GetFileNameWithoutExtension(file), unit, tokens.Tokens, new DiagnosticBag()));
        }

        var files = DocSiteBuilder.Build(new DocSiteInput("std", null, null, entries, descriptions, root, UseStd: true));

        Assert.True(files.Count > 50);
        foreach (var file in files)
        {
            Assert.Contains("<h1", file.Content);
            Assert.DoesNotContain("href=\"\"", file.Content);
        }
    }

    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string here = "") => here;

    #endregion
}
