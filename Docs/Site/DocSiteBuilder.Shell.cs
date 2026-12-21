using System.Text;

namespace Rgl.Docs.Site;

internal sealed partial class DocSiteBuilder
{
    private static readonly string[] _groupTitles = ["Molds", "Enums", "Errors", "Ingots", "Trains", "Guards", "Gears", "Emits", "Constantes", "Extensions"];

    /// <summary>La place d'un sous-groupe de l'arborescence : molds, enums, errors, ingots, trains, guards, gears, emits, constantes, extensions.</summary>
    private static int _GroupOrder(DocPage page) => page.Kind switch
    {
        PageKind.Extension => 9,
        PageKind.Train => 4,
        PageKind.Constant => 8,
        _ => page.Main.Kind switch
        {
            DocKind.Mold => 0, DocKind.Enum => 1, DocKind.Error => 2, DocKind.Ingot => 3,
            DocKind.Guard => 5, DocKind.Emit => 7, _ => 6,
        },
    };

    /// <summary>La pastille de nature d'un élément de l'arborescence : sa lettre et sa classe.</summary>
    private static (char Letter, string Class) _Pill(DocPage page) => page.Kind switch
    {
        PageKind.Extension => ('X', "x"),
        PageKind.Train => ('T', "g"),
        PageKind.Constant => ('C', "g"),
        _ => page.Main.Kind switch
        {
            DocKind.Mold => ('M', "m"), DocKind.Enum => ('N', "m"), DocKind.Ingot => ('I', "m"), DocKind.Error => ('E', "e"),
            DocKind.Guard => ('R', "g"), _ => ('G', "g"),
        },
    };

    private sealed record TreeItem(string Label, string Href, char Letter, string Class, int Group, bool Current);

    private IEnumerable<string> _Modules() => _pages.Select(p => p.Module).Distinct(StringComparer.Ordinal).Order(StringComparer.OrdinalIgnoreCase);

    private string _Tree(string from, string? current)
    {
        var sb = new StringBuilder();
        var modules = _Modules().ToList();
        sb.Append("<rds-sidenav class=\"rgl-tree\" heading=\"").Append(DocHtml.Escape(_input.ProjectName)).Append(" · ").Append(modules.Count).Append(modules.Count > 1 ? " modules" : " module")
            .Append("\" label=\"Arborescence de la documentation\">\n<div class=\"rds-sn-list\">\n");
        sb.Append("<a class=\"rd-home\" href=\"").Append(_Rel(from, _Home)).Append('"').Append(current == _Home ? " aria-current=\"page\"" : "")
            .Append("><rds-icon name=\"house\"></rds-icon><span>Accueil (README)</span></a>\n");

        var present = new SortedSet<char>();
        foreach (var module in modules)
        {
            var items = new List<TreeItem>();
            foreach (var page in _pages.Where(p => p.Module == module))
            {
                var (letter, @class) = _Pill(page);
                items.Add(new TreeItem(page.Title, _Rel(from, page.Path), letter, @class, _GroupOrder(page), page.Path == current));
                if (page.Kind != PageKind.Extension)
                    foreach (var extension in page.Extensions)
                        items.Add(new TreeItem(extension.Entry.Name, _Rel(from, page.Path, "extensions"), 'X', "x", 9, false));
            }
            var open = items.Any(i => i.Current);
            sb.Append(open ? "<details open><summary>" : "<details><summary>").Append(DocHtml.Escape(module)).Append("</summary><div class=\"rds-sn-list\">");
            foreach (var group in items.GroupBy(i => i.Group).OrderBy(g => g.Key))
            {
                sb.Append(group.Any(i => i.Current) ? "<details open><summary>" : "<details><summary>").Append(_groupTitles[group.Key]).Append("</summary><div class=\"rds-sn-list\">");
                foreach (var item in group.OrderBy(i => i.Label, StringComparer.OrdinalIgnoreCase))
                {
                    present.Add(item.Letter);
                    sb.Append("<a href=\"").Append(DocHtml.Escape(item.Href)).Append('"').Append(item.Current ? " aria-current=\"page\"" : "").Append("><span class=\"kind ").Append(item.Class)
                        .Append("\" aria-hidden=\"true\">").Append(item.Letter).Append("</span><span>").Append(DocHtml.Escape(item.Label)).Append("</span></a>");
                }
                sb.Append("</div></details>");
            }
            sb.Append("</div></details>\n");
        }
        sb.Append("</div>\n</rds-sidenav>\n");

        // La légende ne montre que les natures présentes.
        var legend = new (char Letter, string Class, string Word)[] { ('M', "m", "mold"), ('N', "m", "enum"), ('I', "m", "ingot"), ('E', "e", "error"), ('G', "g", "gear"), ('R', "g", "guard"), ('T', "g", "train"), ('C', "g", "constante"), ('X', "x", "extend") };
        sb.Append("<div class=\"rd-legend\">");
        foreach (var entry in legend.Where(l => present.Contains(l.Letter)))
            sb.Append("<span><span class=\"kind ").Append(entry.Class).Append("\">").Append(entry.Letter).Append("</span>").Append(entry.Word).Append("</span>");
        return sb.Append("</div>\n").ToString();
    }

    private string _Shell(string from, string title, string? current, string main, IReadOnlyList<TocItem> toc)
    {
        var root = _Rel(from, "_assets/").TrimEnd('/');
        var first = _pages.OrderBy(p => p.Module, StringComparer.OrdinalIgnoreCase).ThenBy(p => _GroupOrder(p)).ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        var apiLink = first is null ? _Rel(from, _Home) : _Rel(from, first.Path);
        var sb = new StringBuilder();
        sb.Append("<!doctype html>\n<html lang=\"").Append(DocHtml.Escape(_input.Language)).Append("\" data-theme=\"code-dark\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n<title>")
            .Append(DocHtml.Escape(title)).Append(" — ").Append(DocHtml.Escape(_input.ProjectName)).Append("</title>\n")
            .Append("<link rel=\"stylesheet\" href=\"").Append(root).Append("/rotomeca/tokens.css\">\n")
            .Append("<link rel=\"stylesheet\" href=\"").Append(root).Append("/rotomeca/components/bundle.css\">\n")
            .Append("<link rel=\"stylesheet\" href=\"").Append(root).Append("/rgl-code-theme.css\">\n")
            .Append("<link rel=\"stylesheet\" href=\"").Append(root).Append("/rgl-doc.css\">\n")
            .Append("<script src=\"").Append(root).Append("/rotomeca/components/bundle.js\"></script>\n</head>\n<body>\n<div class=\"rgl\">\n");

        sb.Append("<rds-header>\n<a slot=\"brand\" class=\"rd-brand\" href=\"").Append(_Rel(from, _Home)).Append("\"><rds-icon name=\"settings\" size=\"lg\"></rds-icon>")
            .Append(DocHtml.Escape(_input.ProjectName)).Append(" <small>/ doc</small></a>\n<nav slot=\"nav\"><a href=\"").Append(_Rel(from, _Home)).Append('"').Append(current == _Home ? " aria-current=\"page\"" : "")
            .Append(">Accueil</a><a href=\"").Append(apiLink).Append('"').Append(current is not null && current != _Home ? " aria-current=\"page\"" : "").Append(">Référence API</a>").Append(_input.CppRuntime ? "<a href=\"" + _Rel(from, CppRuntimeDocs.Folder + "/index.html") + "\">Runtime C++</a>" : "")
            .Append(_input.Website is { } website ? "<a class=\"rd-website\" href=\"" + DocHtml.Escape(website) + "\" rel=\"noopener\">Site web</a>" : "").Append("</nav>\n");
        if (_input.Version is { Length: > 0 } version) sb.Append("<rds-badge slot=\"actions\" tone=\"brand\">v").Append(DocHtml.Escape(version)).Append("</rds-badge>\n");
        sb.Append("<rds-icon-button slot=\"actions\" icon=\"moon\" label=\"Basculer le mode nuit\" toggle id=\"rgl-theme-toggle\"></rds-icon-button>\n</rds-header>\n");

        sb.Append("<div class=\"rd-shell\">\n<aside class=\"rd-aside\">\n<rds-input-search name=\"filtre\" placeholder=\"Nom d'un symbole…\">Filtrer les symboles</rds-input-search>\n")
            .Append(_Tree(from, current)).Append("</aside>\n<main class=\"rd-main\">\n<div class=\"rd-page\">\n").Append(main).Append("</div>\n</main>\n");

        sb.Append("<nav class=\"toc\" aria-label=\"Sur cette page\">\n<p class=\"caption\">Sur cette page</p>\n");
        for (var i = 0; i < toc.Count; i++)
            sb.Append("<a href=\"#").Append(DocHtml.Escape(toc[i].Id)).Append('"').Append(i == 0 ? " class=\"on\"" : toc[i].Sub ? " class=\"sub\"" : "").Append(toc[i].Sub && i == 0 ? "" : "").Append('>').Append(DocHtml.Escape(toc[i].Label)).Append("</a>\n");
        sb.Append("</nav>\n</div>\n</div>\n<script src=\"").Append(root).Append("/rgl-doc.js\"></script>\n</body>\n</html>\n");
        return sb.ToString();
    }

    // ----- L'accueil -----

    private (string Html, List<TocItem> Toc) _Index()
    {
        var from = _Home;
        var sb = new StringBuilder();
        var toc = new List<TocItem>();
        sb.Append("<div class=\"rd-badges\"><rds-badge tone=\"neutral\" icon=\"file\">README.md</rds-badge><span class=\"helper rd-note\">Page d'accueil générée par ")
            .Append(_Code("rgl doc")).Append(" depuis le README du paquet</span></div>\n");

        if (_input.Readme is { Length: > 0 } readme)
        {
            var rendered = DocMarkdown.Render(readme, _Links(from), display: true);
            sb.Append("<div class=\"rd-prose\">").Append(rendered.Html).Append("</div>\n");
            toc.Add(new TocItem("top", _input.ProjectName));
            foreach (var heading in rendered.Headings) toc.Add(new TocItem(heading.Id, heading.Text));
        }
        else
        {
            sb.Append("<h1 class=\"display rd-title\">").Append(DocHtml.Escape(_input.ProjectName)).Append("</h1>\n");
            toc.Add(new TocItem("top", _input.ProjectName));
        }

        toc.Add(new TocItem("modules", "Modules du paquet"));
        sb.Append("<h2 id=\"modules\" class=\"headline rd-section-title\">Modules du paquet</h2>\n<div class=\"rd-grid\">\n");
        foreach (var module in _Modules())
        {
            var pages = _pages.Where(p => p.Module == module).ToList();
            var first = _FirstPageOf(module)!;
            var description = _input.ModuleDescriptions.TryGetValue(module, out var text) && text.Length > 0
                ? DocHtml.Escape(text)
                : $"{pages.Count} déclaration{(pages.Count > 1 ? "s" : "")} {(_input.IncludePrivate ? "documentée" : "publique")}{(pages.Count > 1 ? "s" : "")}";
            sb.Append("<rds-card href=\"").Append(_Rel(from, first.Path)).Append("\" heading=\"").Append(DocHtml.Escape(module)).Append("\" size=\"sm\">").Append(description).Append("</rds-card>\n");
        }
        sb.Append("</div>\n");
        return (sb.ToString(), toc);
    }

    // ----- La redirection vers le site web -----

    /// <summary>Le fichier de l'accueil du site : <c>index.html</c>, ou <c>accueil.html</c> quand <c>index.html</c> redirige vers le site web.</summary>
    private string _Home => _input.Website is null ? "index.html" : "accueil.html";

    private string _Redirect(string target)
    {
        var url = DocHtml.Escape(target);
        return "<!doctype html>\n<html lang=\"" + DocHtml.Escape(_input.Language) + "\">\n<head>\n<meta charset=\"utf-8\">\n<title>" + DocHtml.Escape(_input.ProjectName) + "</title>\n"
            + "<meta http-equiv=\"refresh\" content=\"0; url=" + url + "\">\n<link rel=\"canonical\" href=\"" + url + "\">\n"
            + "<script>location.replace(" + System.Text.Json.JsonSerializer.Serialize(target).Replace("<", "\\u003c") + ");</script>\n</head>\n<body>\n"
            + "<p>Redirection vers <a href=\"" + url + "\">le site web</a>… La <a href=\"accueil.html\">documentation</a> est ici.</p>\n</body>\n</html>\n";
    }

    // ----- L'écriture -----

    private IReadOnlyList<DocSiteFile> _Write()
    {
        var files = new List<DocSiteFile>();
        var (indexHtml, indexToc) = _Index();
        files.Add(new DocSiteFile(_Home, _Shell(_Home, _input.ProjectName, _Home, indexHtml, indexToc)));
        if (_input.Website is { } target) files.Add(new DocSiteFile("index.html", _Redirect(target)));
        foreach (var page in _pages)
        {
            var toc = new List<TocItem>();
            var body = _Body(page, page.Path, toc);
            files.Add(new DocSiteFile(page.Path, _Shell(page.Path, page.Title, page.Path, body, toc)));
        }
        return files;
    }
}
