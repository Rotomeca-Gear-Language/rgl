using System.Reflection;

namespace Rgl.Docs.Site;

/// <summary>Écrit le site sur le disque : les pages, puis les ressources du design system embarquées dans le compilateur sous <c>_assets/</c>.</summary>
internal static class DocSiteWriter
{
    private const string ResourcePrefix = "Rgl.DocSite/";

    /// <summary>
    /// Réécrit <paramref name="folder"/> entièrement : ce qui y était est supprimé. Rien n'est téléchargé, les polices venant de la feuille du design
    /// system (système de repli hors ligne).
    /// </summary>
    /// <param name="folder">Le dossier du site (<c>out/docs</c>).</param>
    /// <param name="files">Les pages, aux chemins relatifs.</param>
    /// <param name="keep">Les fichiers de ce dossier à ne pas supprimer (<c>api.json</c>, <c>api.xml</c>, écrits à part).</param>
    public static void Write(string folder, IReadOnlyList<DocSiteFile> files, IReadOnlySet<string>? keep = null)
    {
        if (Directory.Exists(folder))
            foreach (var entry in Directory.EnumerateFileSystemEntries(folder))
            {
                var name = Path.GetFileName(entry);
                if (keep is not null && keep.Contains(name)) continue;
                if (Directory.Exists(entry)) Directory.Delete(entry, recursive: true);
                else File.Delete(entry);
            }
        Directory.CreateDirectory(folder);

        foreach (var file in files)
        {
            var path = Path.Combine(folder, file.Path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file.Content);
        }

        var assembly = typeof(DocSiteWriter).Assembly;
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal)))
        {
            var path = Path.Combine(folder, "_assets", resource[ResourcePrefix.Length..].Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var input = assembly.GetManifestResourceStream(resource)!;
            using var output = File.Create(path);
            input.CopyTo(output);
        }
    }
}
