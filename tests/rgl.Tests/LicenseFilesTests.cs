namespace Rgl.Tests;

/// <summary>La répartition des licences est écrite là où chacun la cherche : le compilateur en EUPL, le runtime et la std en Apache-2.0 avec l'exception LLVM.</summary>
public class LicenseFilesTests
{
    private static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    private static string Read(string relative) => File.ReadAllText(Path.Combine(Root(), relative));

    [Theory]
    [InlineData("runtime/LICENSE")]
    [InlineData("std/LICENSE")]
    public void Le_runtime_et_la_std_ont_la_licence_Apache_avec_l_exception_LLVM(string file)
    {
        var text = Read(file);

        Assert.Contains("Apache License", text);
        Assert.Contains("LLVM Exceptions to the Apache 2.0 License", text);
    }

    [Fact]
    public void Le_compilateur_est_en_EUPL_et_les_documents_de_licence_existent()
    {
        Assert.StartsWith("EUROPEAN UNION PUBLIC LICENCE v. 1.2", Read("LICENSE"));
        Assert.Contains("EUPL-1.2", Read("REUSE.toml"));
        Assert.Contains("Apache-2.0 WITH LLVM-exception", Read("REUSE.toml"));
        Assert.Contains("CTRE", Read("THIRD-PARTY-NOTICES.md"));
        Assert.Contains("programme que produit", Read("LICENSING.md"));
        Assert.Contains("\"license\": \"EUPL-1.2\"", Read("editors/vscode/package.json"));
    }

    [Fact]
    public void Les_archives_de_release_portent_les_documents_de_licence()
    {
        var release = Read(".github/workflows/release.yml");

        Assert.Contains("LICENSE LICENSING.md THIRD-PARTY-NOTICES.md", release);
        Assert.Contains("cp -r licenses stage/licenses", release);
        Assert.Contains("win-arm64", release);
        Assert.Contains("linux-arm64", release);
    }

    [Theory]
    [InlineData("Apache-2.0-with-LLVM-exception.txt", "LLVM Exceptions")]
    [InlineData("MIT-dotnet.txt", "MIT License")]
    [InlineData("BSD-2-Clause-Markdig.txt", "Redistributions in binary form")]
    [InlineData("ISC-Rotomeca.txt", "ISC License")]
    [InlineData("Unicode-3.0.txt", "UNICODE LICENSE V3")]
    public void Les_textes_complets_des_licences_tierces_sont_la(string file, string marker)
    {
        Assert.Contains(marker, Read("licenses/" + file));
        Assert.Contains(file, Read("licenses/README.txt"));
    }

    [Fact]
    public void Les_paquets_linux_et_l_installateur_sont_produits_pour_chaque_plateforme()
    {
        var release = Read(".github/workflows/release.yml");

        Assert.Contains("-t deb", release);
        Assert.Contains("-t rpm", release);
        Assert.Contains("rgl-*.deb rgl-*.rpm", release);
        Assert.Contains("rgl-setup-*.exe", release);
    }
}
