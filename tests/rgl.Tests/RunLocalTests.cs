using Rgl.Cli;

namespace Rgl.Tests;

/// <summary><c>rgl run</c> interprète un fichier .rgl, un dossier de projet ou le dossier courant, sans chaîne de compilation.</summary>
public class RunLocalTests
{
    private const string Program = """
        gear hello(): void {
            `bonjour {2 + 3}` -> console;
        }

        !train |> hello |> done;
        """;

    private static (int Code, string Out, string Error) Run(string workingDirectory, params string[] args)
    {
        using var cache = new TempDirectory();
        var output = new StringWriter();
        var error = new StringWriter();
        var code = CliRunner.Run(args, new CliContext(output, error, workingDirectory, cache.Path));
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void Un_fichier_rgl_s_interprete_sans_zig()
    {
        using var directory = new TempDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "main.rgl"), Program);

        var run = Run(directory.Path, "run", "main.rgl");

        Assert.Equal((0, "bonjour 5"), (run.Code, run.Out));
    }

    [Fact]
    public void Un_dossier_et_le_dossier_courant_s_interpretent()
    {
        using var directory = new TempDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "main.rgl"), Program);

        Assert.Equal("bonjour 5", Run(Path.GetTempPath(), "run", directory.Path).Out);
        Assert.Equal("bonjour 5", Run(directory.Path, "run").Out);
        Assert.Equal("bonjour 5", Run(directory.Path, "run", ".").Out);
    }

    [Fact]
    public void Le_code_de_sortie_du_programme_est_celui_de_la_commande()
    {
        using var directory = new TempDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "main.rgl"), "!train |> $ 7;");

        Assert.Equal(7, Run(directory.Path, "run", "main.rgl").Code);
    }

    [Fact]
    public void Les_arguments_apres_les_tirets_arrivent_au_programme()
    {
        using var directory = new TempDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "main.rgl"), """
            gear voir([string] args): void {
                `{args.length} {args[0]}` -> console;
            }

            !train(args) args |> voir |> done;
            """.Replace("!train(args) args", "!train([string] args) args"));

        Assert.Equal("2 a", Run(directory.Path, "run", "main.rgl", "--", "a", "b").Out);
    }

    [Fact]
    public void Une_erreur_du_programme_est_signalee_comme_pour_compile()
    {
        using var directory = new TempDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "main.rgl"), "!train |> inconnu;");

        var run = Run(directory.Path, "run", "main.rgl");

        Assert.NotEqual(0, run.Code);
        Assert.Contains("E035", run.Error);
    }
}
