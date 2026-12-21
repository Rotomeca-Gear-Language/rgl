using Rgl.Build.Toolchain;
using Rgl.Cli;
using Rgl.Tests.Runtime;

namespace Rgl.Tests;

/// <summary><c>rgl test</c> et l'annotation <c>@test</c> : découverte, isolation, rapport et refus des tests mal posés.</summary>
public class TestCommandTests
{
    private static readonly string SharedCache = Path.Combine(Path.GetTempPath(), "rgl-tests-cache");

    private static TempDirectory Project(string test)
    {
        var directory = new TempDirectory();
        directory.File("rgl.json", "{ \"name\": \"p\", \"version\": \"1.0.0\", \"rgl\": \"A.a\" }");
        directory.File("Maths.forge", "forge: gears\ndescription: 'x'\n\n/// Additionne.\ngear add(int a, int b): int => a + b;\n");
        directory.File("main.rgl", "import Maths;\n!train |> done;");
        directory.File("Maths.test.rgl", "import Maths only {add};\nuse <Test> only {assertEqual, assertTrue};\n\n" + test);
        return directory;
    }

    private static (int Exit, string Out, string Error) Run(string directory, params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exit = CliRunner.Run(["test", "-d", directory, .. args], new CliContext(output, error, directory, SharedCache, Toolchain: ZigToolchain.Locate(SharedCache)));
        return (exit, output.ToString(), error.ToString());
    }

    [ZigFact]
    public void Chaque_test_passe_ou_echoue_seul_avec_son_nom_sa_position_et_son_message()
    {
        using var project = Project("""
            @test
            gear additionne(): void { assertEqual(3, add(1, 2)); }

            @test
            gear se_trompe(): void { assertEqual(5, add(1, 2), 'mauvais total'); }

            @test
            gear apres_l_echec(): void { assertTrue(add(0, 7) eq 7); }
            """);

        var (exit, output, _) = Run(project.Path);

        Assert.Equal(CliRunner.Failure, exit);
        Assert.Contains("✓ additionne", output);
        Assert.Contains("✗ se_trompe", output);
        Assert.Contains("✓ apres_l_echec", output);
        Assert.Contains("Maths.test.rgl:", output);
        Assert.Contains("mauvais total", output);
        Assert.Contains("3 test(s) : 2 réussi(s), 1 échoué(s).", output);
    }

    [ZigFact]
    public void Tous_les_tests_reussis_donnent_le_code_0_et_filter_choisit_par_le_nom()
    {
        using var project = Project("""
            @test
            gear un(): void { assertEqual(3, add(1, 2)); }

            @test
            gear deux(): void { assertEqual(4, add(2, 2)); }
            """);

        var all = Run(project.Path);
        var one = Run(project.Path, "--filter", "deux");

        Assert.Equal(CliRunner.Success, all.Exit);
        Assert.Contains("2 test(s) : 2 réussi(s), 0 échoué(s).", all.Out);
        Assert.Equal(CliRunner.Success, one.Exit);
        Assert.Contains("1 test(s) : 1 réussi(s)", one.Out);
        Assert.DoesNotContain("✓ un", one.Out);
    }

    [ZigFact]
    public void Un_programme_sans_test_ne_fait_rien()
    {
        using var directory = new TempDirectory();
        directory.File("rgl.json", "{ \"name\": \"p\", \"version\": \"1.0.0\", \"rgl\": \"A.a\" }");
        directory.File("main.rgl", "!train |> done;");

        var (exit, output, _) = Run(directory.Path);

        Assert.Equal(CliRunner.Success, exit);
        Assert.Contains("Aucun fichier *.test.rgl", output);
    }

    [Theory]
    [InlineData("@test\ngear a(int x): void { }", "n'a pas de paramètre")]
    [InlineData("@test\ngear a(): int => 1;", "renvoie void")]
    [InlineData("@test\npure gear a(): void { }", "pure")]
    [InlineData("@test\nguard a(): void { }", "pas un guard")]
    public void Un_test_mal_pose_est_refuse(string declaration, string reason)
    {
        using var project = Project(declaration);

        var (exit, _, error) = Run(project.Path);

        Assert.Equal(CliRunner.Failure, exit);
        Assert.Contains("E168", error);
        Assert.Contains(reason, error);
    }

    [Fact]
    public void Un_test_sur_autre_chose_qu_un_gear_est_refuse_a_la_compilation()
    {
        using var directory = new TempDirectory();
        directory.File("rgl.json", "{ \"name\": \"p\", \"version\": \"1.0.0\", \"rgl\": \"A.a\" }");
        directory.File("main.rgl", "@test\nmold M { int x; }\n!train |> done;");
        var error = new StringWriter();

        var exit = CliRunner.Run(["compile", "-d", directory.Path, "--emit-cpp"], new CliContext(new StringWriter(), error, directory.Path, SharedCache));

        Assert.Equal(CliRunner.Failure, exit);
        Assert.Contains("E168", error.ToString());
    }

    [Fact]
    public void Un_fichier_de_test_n_ecrit_pas_son_train()
    {
        using var project = Project("@test\ngear a(): void { }\n!train |> done;");

        var (exit, _, error) = Run(project.Path);

        Assert.Equal(CliRunner.Failure, exit);
        Assert.Contains("E168", error);
        Assert.Contains("train", error);
    }

    [Fact]
    public void Un_appel_void_dont_un_argument_est_un_appel_non_pur_et_un_defaut_se_compile()
    {
        // Régression : « assertEqual(3, add(1, 2)) » (un argument qui a des effets, des paramètres par défaut omis) faisait échouer l'émetteur.
        using var project = Project("@test\ngear a(): void { assertEqual(3, add(1, 2)); }");

        var (exit, output, _) = Run(project.Path, "--filter", "zzz");

        Assert.Equal(CliRunner.Success, exit);
        Assert.DoesNotContain("exception", output, StringComparison.OrdinalIgnoreCase);
    }
}
