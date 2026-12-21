using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Rgl.Cli;
using Rgl.Diagnostics;
using Rgl.Project;
using Rgl.Project.Toolchains;

namespace Rgl.Tests;

/// <summary>Un projet écrit pour une majeure plus ancienne : <c>rgl migrate</c>, ou le compilateur de cette majeure récupéré et vérifié.</summary>
public class OldCompilerTests
{
    private static readonly RglVersion NewMajor = Parse("B.a");

    private static RglVersion Parse(string text)
    {
        Assert.True(RglVersion.TryParse(text, out var version));
        return version;
    }

    /// <summary>Une source figée : l'archive et ses empreintes viennent de la mémoire, et chaque téléchargement est compté.</summary>
    private sealed class FakeSource : IToolchainSource
    {
        public byte[] Archive = _Zip();
        public string? Fingerprint;
        public bool Missing;
        public int Downloads;
        public string ArchiveName = "rgl-A.c.2-test.zip";
        public string? FingerprintName;

        public ToolchainFind Find(RglVersion requirement, string platform) =>
            Missing
                ? new ToolchainFind(null, "aucune release")
                : new ToolchainFind(new ToolchainRelease(Parse("A.c.2"), ArchiveName, "https://example.test/archive.zip", "https://example.test/SHA256SUMS.txt"), null);

        public string? Download(string url, string destination)
        {
            ++Downloads;
            if (url.EndsWith("archive.zip"))
                File.WriteAllBytes(destination, Archive);
            else
            {
                var hash = Fingerprint ?? Convert.ToHexString(SHA256.HashData(Archive)).ToLowerInvariant();
                File.WriteAllText(destination, $"# empreintes\n{hash}  {FingerprintName ?? ArchiveName}\n");
            }
            return null;
        }

        public static byte[] _Zip(string entry = "rgl/", string? file = null)
        {
            using var memory = new MemoryStream();
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
            {
                var item = zip.CreateEntry(file ?? OldCompiler.ExecutableName);
                using var writer = new StreamWriter(item.Open());
                writer.Write("faux compilateur");
            }
            return memory.ToArray();
        }
    }

    private sealed class FakeLauncher : ICompilerLauncher
    {
        public string? Executable;
        public IReadOnlyList<string>? Arguments;
        public int Code = 7;

        public int Run(string executable, IReadOnlyList<string> arguments, string workingDirectory)
        {
            Executable = executable;
            Arguments = arguments;
            return Code;
        }
    }

    private static (int Code, string Out, string Error) Run(TempDirectory project, TempDirectory cache, FakeSource source, FakeLauncher launcher, Func<string, string?>? ask, params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var context = new CliContext(output, error, project.Path, cache.Path, Compiler: NewMajor, OldCompilers: source, Launcher: launcher, Ask: ask);
        var code = CliRunner.Run(args, context);
        return (code, output.ToString(), error.ToString());
    }

    private static TempDirectory Project(string rgl = "A.c")
    {
        var project = new TempDirectory();
        project.File("rgl.json", $"{{\"name\":\"p\",\"version\":\"1.0.0\",\"rgl\":\"{rgl}\"}}");
        project.File("main.rgl", "train |> done;\n");
        return project;
    }

    [Fact]
    public void Sans_terminal_ni_drapeau_le_projet_d_une_autre_majeure_est_refuse_avec_les_deux_issues()
    {
        using var project = Project();
        using var cache = new TempDirectory();
        var launcher = new FakeLauncher();

        var result = Run(project, cache, new FakeSource(), launcher, null, "compile", "-d", ".");

        Assert.Equal(CliRunner.Failure, result.Code);
        Assert.Contains("erreur[E166]", result.Error);
        Assert.Contains("rgl migrate", result.Error);
        Assert.Contains("--old-compiler", result.Error);
        Assert.Null(launcher.Executable);
    }

    [Fact]
    public void Le_drapeau_recupere_verifie_installe_et_relance_l_ancien_compilateur_sans_le_drapeau()
    {
        using var project = Project();
        using var cache = new TempDirectory();
        var source = new FakeSource();
        var launcher = new FakeLauncher();

        var result = Run(project, cache, source, launcher, null, "compile", "-d", ".", "--old-compiler", "--release");

        Assert.Equal(7, result.Code);
        Assert.Equal(Path.Combine(cache.Path, "toolchains", "A.c", OldCompiler.ExecutableName), launcher.Executable);
        Assert.Equal(["compile", "-d", ".", "--release"], launcher.Arguments);
        Assert.True(File.Exists(launcher.Executable));
        Assert.Contains("empreinte SHA-256 vérifiée", result.Out);
    }

    [Fact]
    public void Un_compilateur_deja_installe_n_est_pas_retelecharge()
    {
        using var project = Project();
        using var cache = new TempDirectory();
        var source = new FakeSource();
        var launcher = new FakeLauncher();

        Run(project, cache, source, launcher, null, "compile", "-d", ".", "--old-compiler");
        var downloads = source.Downloads;
        Run(project, cache, source, launcher, null, "compile", "-d", ".", "--old-compiler");

        Assert.Equal(downloads, source.Downloads);
    }

    [Fact]
    public void Une_empreinte_qui_ne_correspond_pas_est_E167_et_rien_n_est_installe()
    {
        using var project = Project();
        using var cache = new TempDirectory();
        var source = new FakeSource { Fingerprint = new string('0', 64) };
        var launcher = new FakeLauncher();

        var result = Run(project, cache, source, launcher, null, "compile", "-d", ".", "--old-compiler");

        Assert.Equal(CliRunner.Failure, result.Code);
        Assert.Contains("erreur[E167]", result.Error);
        Assert.Contains("ne correspond pas", result.Error);
        Assert.Null(launcher.Executable);
        Assert.False(Directory.Exists(Path.Combine(cache.Path, "toolchains", "A.c")));
    }

    [Fact]
    public void Une_archive_dont_le_nom_manque_aux_empreintes_est_refusee()
    {
        using var project = Project();
        using var cache = new TempDirectory();
        var source = new FakeSource { FingerprintName = "autre.zip" };
        var launcher = new FakeLauncher();

        var result = Run(project, cache, source, launcher, null, "compile", "-d", ".", "--old-compiler");

        Assert.Equal(CliRunner.Failure, result.Code);
        Assert.Contains("ne donne pas l'empreinte", result.Error);
        Assert.Null(launcher.Executable);
    }

    [Fact]
    public void Une_archive_qui_sort_de_son_dossier_est_refusee()
    {
        using var project = Project();
        using var cache = new TempDirectory();
        var source = new FakeSource { Archive = FakeSource._Zip(file: "../evasion.txt") };
        var launcher = new FakeLauncher();

        var result = Run(project, cache, source, launcher, null, "compile", "-d", ".", "--old-compiler");

        Assert.Equal(CliRunner.Failure, result.Code);
        Assert.Contains("sort de son dossier", result.Error);
        Assert.False(File.Exists(Path.Combine(cache.Path, "toolchains", "evasion.txt")));
    }

    [Fact]
    public void Une_release_introuvable_est_E167()
    {
        using var project = Project();
        using var cache = new TempDirectory();

        var result = Run(project, cache, new FakeSource { Missing = true }, new FakeLauncher(), null, "compile", "-d", ".", "--old-compiler");

        Assert.Equal(CliRunner.Failure, result.Code);
        Assert.Contains("erreur[E167]", result.Error);
    }

    [Fact]
    public void Le_choix_interactif_demande_la_permission_avant_de_telecharger()
    {
        using var project = Project();
        using var cache = new TempDirectory();
        var source = new FakeSource();
        var launcher = new FakeLauncher();
        var answers = new Queue<string>(["2", "n"]);

        var result = Run(project, cache, source, launcher, _ => answers.Dequeue(), "compile", "-d", ".");

        Assert.Equal(CliRunner.Failure, result.Code);
        Assert.Equal(0, source.Downloads);
        Assert.Contains("Rien n'a été téléchargé", result.Out);

        answers = new Queue<string>(["2", "o"]);
        result = Run(project, cache, source, launcher, _ => answers.Dequeue(), "compile", "-d", ".");

        Assert.Equal(7, result.Code);
        Assert.NotNull(launcher.Executable);
    }

    [Fact]
    public void Le_choix_annuler_ne_fait_rien()
    {
        using var project = Project();
        using var cache = new TempDirectory();
        var source = new FakeSource();

        var result = Run(project, cache, source, new FakeLauncher(), _ => "3", "compile", "-d", ".");

        Assert.Equal(CliRunner.Failure, result.Code);
        Assert.Equal(0, source.Downloads);
    }

    [Fact]
    public void Un_projet_de_la_majeure_du_compilateur_ne_passe_pas_par_le_portail()
    {
        using var project = new TempDirectory();
        project.File("rgl.json", "{\"name\":\"p\",\"version\":\"1.0.0\",\"rgl\":\"B.a\"}");
        project.File("main.rgl", "train |> done;\n");
        var launcher = new FakeLauncher();

        var result = Run(project, new TempDirectory(), new FakeSource(), launcher, _ => throw new InvalidOperationException("aucune question attendue"), "compile", "-d", ".", "--emit-cpp");

        Assert.Null(launcher.Executable);
        Assert.DoesNotContain("avertissement", result.Error);
    }

    // ----- rgl migrate -----

    private static (int Code, string Out, string Error) Migrate(TempDirectory project, IReadOnlyList<MigrationStep> steps)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var diagnostics = new DiagnosticBag();
        var context = new CliContext(output, error, project.Path, project.Path, Compiler: NewMajor);
        var code = MigrateCommand.Run(new CommandLine(CommandKind.Migrate), context, diagnostics, steps);
        new DiagnosticRenderer(project.Path, false).Write(error, diagnostics.Items);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void Migrate_applique_les_migrations_puis_reecrit_la_cle_rgl_et_liste_le_reste()
    {
        using var project = Project();
        var steps = new[]
        {
            new MigrationStep(1, (root, report) =>
            {
                File.WriteAllText(Path.Combine(root, "main.rgl"), "train |> done;\n// migré\n");
                report.Changed.Add("main.rgl : « ancien » remplacé par « nouveau »");
                report.Manual.Add("main.rgl:3 : un cas que je ne sais pas réécrire");
                return true;
            }),
        };

        var result = Migrate(project, steps);

        Assert.Equal(CliRunner.Success, result.Code);
        Assert.Contains("fait : main.rgl", result.Out);
        Assert.Contains("à faire : main.rgl:3", result.Out);
        Assert.Contains("1 point(s) à reprendre", result.Out);
        Assert.Contains("// migré", File.ReadAllText(Path.Combine(project.Path, "main.rgl")));
        Assert.Equal("B.a", MigrateCommand.ReadRequirement(Path.Combine(project.Path, "rgl.json")));
    }

    [Fact]
    public void Migrate_sans_migration_pour_une_majeure_traversee_ne_touche_a_rien()
    {
        using var project = Project();

        var result = Migrate(project, []);

        Assert.Equal(CliRunner.Failure, result.Code);
        Assert.Contains("aucune migration automatique", result.Error);
        Assert.Contains("--old-compiler", result.Error);
        Assert.Equal("A.c", MigrateCommand.ReadRequirement(Path.Combine(project.Path, "rgl.json")));
    }

    [Fact]
    public void Une_migration_qui_s_arrete_laisse_le_manifeste_a_sa_version()
    {
        using var project = Project();
        var steps = new[] { new MigrationStep(1, (_, report) => { report.Manual.Add("bloqué"); return false; }) };

        var result = Migrate(project, steps);

        Assert.Equal(CliRunner.Failure, result.Code);
        Assert.Contains("à faire : bloqué", result.Out);
        Assert.Equal("A.c", MigrateCommand.ReadRequirement(Path.Combine(project.Path, "rgl.json")));
    }

    [Fact]
    public void Migrate_d_un_projet_de_la_meme_majeure_n_a_rien_a_faire()
    {
        using var project = Project("B.a");

        var result = Migrate(project, []);

        Assert.Equal(CliRunner.Success, result.Code);
        Assert.Contains("Rien à migrer", result.Out);
    }

    [Fact]
    public void Le_choix_migrer_lance_rgl_migrate()
    {
        using var project = Project();
        using var cache = new TempDirectory();

        var result = Run(project, cache, new FakeSource(), new FakeLauncher(), _ => "1", "compile", "-d", ".");

        Assert.Equal(CliRunner.Failure, result.Code);
        Assert.Contains("aucune migration automatique", result.Error);
    }

    [Theory]
    [InlineData("abc  rgl-A.a.1-win-x64.zip\n", "rgl-A.a.1-win-x64.zip", "abc")]
    [InlineData("# commentaire\n\nabc *rgl-A.a.1-win-x64.zip\r\n", "rgl-A.a.1-win-x64.zip", "abc")]
    public void Un_fichier_d_empreintes_se_lit(string text, string name, string hash)
    {
        Assert.Equal(hash, OldCompiler.ParseFingerprints(text)[name]);
    }
}
