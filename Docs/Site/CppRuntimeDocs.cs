using System.Text;
using System.Text.RegularExpressions;

namespace Rgl.Docs.Site;

/// <summary>
/// La documentation du runtime C++ par Doxygen, rangée sous <c>out/docs/cpp</c> à côté du site : le fichier de configuration, puis un lien de retour
/// vers le site dans chaque page de Doxygen. Le site, lui, mène à <c>cpp/index.html</c> par son menu.
/// </summary>
internal static partial class CppRuntimeDocs
{
    /// <summary>Le dossier de Doxygen dans <c>out/docs</c>.</summary>
    public const string Folder = "cpp";

    [GeneratedRegex(@"<body[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex _Body();

    /// <summary>Le fichier de configuration : les en-têtes du runtime en entrée, du HTML seul en sortie, sans graphes (Graphviz n'est pas requis).</summary>
    /// <param name="runtimeRoot">Le dossier du runtime (celui qui contient <c>include/</c>).</param>
    /// <param name="output">Le dossier de sortie (<c>out/docs/cpp</c>).</param>
    public static string Doxyfile(string runtimeRoot, string output)
    {
        string Path(string path) => "\"" + path.Replace('\\', '/') + "\"";
        var sb = new StringBuilder();
        sb.Append("PROJECT_NAME = \"Runtime C++ de RGL\"\n");
        sb.Append("OUTPUT_DIRECTORY = ").Append(Path(output)).Append('\n');
        sb.Append("HTML_OUTPUT = .\n");
        sb.Append("INPUT = ").Append(Path(System.IO.Path.Combine(runtimeRoot, "include"))).Append('\n');
        sb.Append("FILE_PATTERNS = *.hpp *.h\n");
        sb.Append("RECURSIVE = YES\n");
        sb.Append("EXTRACT_ALL = YES\n");
        sb.Append("EXTRACT_STATIC = YES\n");
        sb.Append("JAVADOC_AUTOBRIEF = YES\n");
        sb.Append("QT_AUTOBRIEF = YES\n");
        sb.Append("MARKDOWN_SUPPORT = YES\n");
        sb.Append("GENERATE_HTML = YES\n");
        sb.Append("GENERATE_LATEX = NO\n");
        sb.Append("GENERATE_XML = NO\n");
        sb.Append("HAVE_DOT = NO\n");
        sb.Append("SEARCHENGINE = YES\n");
        sb.Append("QUIET = YES\n");
        sb.Append("WARN_IF_UNDOCUMENTED = NO\n");
        sb.Append("OUTPUT_LANGUAGE = French\n");
        return sb.ToString();
    }

    /// <summary>Ajoute à chaque page de Doxygen un lien vers l'accueil du site (les pages sont à plat, directement dans <c>cpp/</c>).</summary>
    /// <param name="folder">Le dossier <c>out/docs/cpp</c>.</param>
    /// <param name="home">Le fichier de l'accueil du site, à la racine de <c>out/docs</c>.</param>
    /// <returns>Le nombre de pages modifiées.</returns>
    public static int LinkBack(string folder, string home = "index.html")
    {
        var link = "href=\"../" + home + "\">← Documentation RGL";
        var bar = "<div style=\"padding:.5rem 1rem;font:14px system-ui,sans-serif;background:#0f172a\"><a style=\"color:#93c5fd;text-decoration:none\" " + link + "</a></div>";
        var count = 0;
        foreach (var file in Directory.EnumerateFiles(folder, "*.html"))
        {
            var text = File.ReadAllText(file);
            if (text.Contains(link, StringComparison.Ordinal)) continue;
            var changed = _Body().Replace(text, match => match.Value + bar, 1);
            if (changed == text) continue;
            File.WriteAllText(file, changed);
            count++;
        }
        return count;
    }
}
