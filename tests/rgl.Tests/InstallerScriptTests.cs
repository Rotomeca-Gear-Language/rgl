using System.Text.RegularExpressions;
using Rgl.Project;

namespace Rgl.Tests;

/// <summary>Le script de l'installateur Windows (<c>installer/rgl.iss</c>) : Inno Setup n'est pas installé ici, ces tests gardent ce qui se vérifie sans lui.</summary>
public partial class InstallerScriptTests
{
    [GeneratedRegex("#define AppVersion \"(?<version>[^\"]+)\"")]
    private static partial Regex _Version();

    private static string Script([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "installer", "rgl.iss")));

    [Fact]
    public void La_version_par_defaut_de_l_installateur_est_celle_du_compilateur()
    {
        var version = _Version().Match(Script()).Groups["version"].Value;

        Assert.Equal(RglVersion.Current.ToString(), version);
    }

    [Fact]
    public void Chaque_fichier_copie_ou_nomme_par_l_installateur_existe()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(InstallerScriptTests).Assembly.Location)!, "..", "..", "..", "..", ".."));
        var files = Regex.Matches(Script(), @"(?:Source|SetupIconFile|LicenseFile)[:=] ?""?(?<path>\.\.\\[^"";\r\n]+)").ToList();
        Assert.True(files.Count >= 4, "le script doit nommer au moins l'icône, la licence, l'icône des fichiers et la licence copiée");
        foreach (var match in files)
        {
            var path = Path.Combine(root, "installer", match.Groups["path"].Value.Replace('\\', Path.DirectorySeparatorChar));
            // Un « dossier\* » désigne un dossier qui doit exister et ne pas être vide.
            if (path.EndsWith('*')) Assert.True(Directory.Exists(Path.GetDirectoryName(path)) && Directory.GetFiles(Path.GetDirectoryName(path)!).Length > 0, match.Groups["path"].Value);
            else Assert.True(File.Exists(path), match.Groups["path"].Value);
        }
        Assert.True(File.Exists(Path.Combine(root, "installer", "licences.txt")), "la page d'information des licences de l'installateur");
        Assert.Contains("InfoBeforeFile=licences.txt", Script());
    }

    [Fact]
    public void Les_dependances_installees_et_proposees_sont_nommees_et_la_doc_est_proposee_a_la_fin()
    {
        var script = Script();

        Assert.Contains("Installer les &dépendances (Zig, OpenSSL, Doxygen)", script);
        Assert.Contains("postinstall shellexec skipifsilent", script);
        Assert.Contains("PrepareToInstall", script);
    }
}
