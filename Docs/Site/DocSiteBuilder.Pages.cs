using System.Text;

namespace Rgl.Docs.Site;

internal sealed partial class DocSiteBuilder
{
    /// <summary>Une entrée du sommaire « Sur cette page ».</summary>
    private sealed record TocItem(string Id, string Label, bool Sub = false);

    private static string _Rel(string from, string to, string? anchor = null)
    {
        var directory = Path.GetDirectoryName(from)?.Replace('\\', '/');
        var relative = Path.GetRelativePath(string.IsNullOrEmpty(directory) ? "." : directory, to).Replace('\\', '/');
        return anchor is null ? relative : relative + "#" + anchor;
    }

    /// <summary>Le résolveur de liens d'une page : un nom de symbole écrit en code mène à sa page.</summary>
    private Func<string, string?> _Links(string from) =>
        written => _Resolve(written) is { } found ? _Rel(from, found.Page.Path, found.Anchor) : null;

    private string _Inline(string markdown, string from) => DocMarkdown.Inline(markdown, _Links(from));

    private static string _Id(string text) => _FileName(text);

    // ----- Les écritures communes -----

    private static string _Section(StringBuilder sb, List<TocItem> toc, string id, string title, string? tocLabel = null)
    {
        toc.Add(new TocItem(id, tocLabel ?? title));
        sb.Append("<h2 id=\"").Append(id).Append("\" class=\"title rd-section-title\">").Append(DocHtml.Escape(title)).Append("</h2>\n");
        return id;
    }

    private static string _Dl(IEnumerable<(string Term, string Html, bool Label)> items)
    {
        var sb = new StringBuilder("<dl class=\"rd-dl\">");
        foreach (var (term, html, label) in items)
            sb.Append(label ? "<dt class=\"label\">" : "<dt>").Append(DocHtml.Escape(term)).Append("</dt><dd>").Append(html).Append("</dd>");
        return sb.Append("</dl>\n").ToString();
    }

    private static string _Table(string caption, string[] headers, IEnumerable<(string? Id, string[] Cells)> rows, bool compact = false)
    {
        var sb = new StringBuilder(compact ? "<rds-table compact>\n" : "<rds-table>\n");
        sb.Append("<table><caption>").Append(DocHtml.Escape(caption)).Append("</caption>\n<thead><tr>");
        foreach (var header in headers) sb.Append("<th>").Append(DocHtml.Escape(header)).Append("</th>");
        sb.Append("</tr></thead>\n<tbody>\n");
        foreach (var (id, cells) in rows)
        {
            sb.Append(id is null ? "<tr>" : $"<tr id=\"{DocHtml.Escape(id)}\">");
            foreach (var cell in cells) sb.Append("<td>").Append(cell).Append("</td>");
            sb.Append("</tr>\n");
        }
        return sb.Append("</tbody></table>\n</rds-table>\n").ToString();
    }

    private static string _Code(string text) => "<code>" + DocHtml.Escape(text) + "</code>";

    private static string _SignatureHtml(string signature) => DocHighlighter.Html(signature);

    private string _SourceFile(DocEntry entry)
    {
        var path = entry.NameSpan.Source.Path;
        string relative;
        try { relative = Path.GetRelativePath(_input.Root, path).Replace('\\', '/'); }
        catch (ArgumentException) { relative = Path.GetFileName(path); }
        if (relative.StartsWith("..", StringComparison.Ordinal)) relative = Path.GetFileName(path);
        return relative;
    }

    private string _SourceLine(DocEntry entry) => $"{_SourceFile(entry)}:{entry.NameSpan.StartPosition.Line.Value}";

    // ----- Ce qu'une signature permet de lire -----

    /// <summary>Le type d'un champ ou d'une constante : sa signature sans son nom.</summary>
    private static string _TypeOfMember(DocEntry member)
    {
        var text = member.Signature;
        if (member.Kind == DocKind.Constant && text.StartsWith("const ", StringComparison.Ordinal)) text = text[6..];
        return text.EndsWith(member.Name, StringComparison.Ordinal) ? text[..^member.Name.Length].Trim() : text;
    }

    /// <summary>Le type renvoyé par un gear ou un guard, écrit comme dans sa signature.</summary>
    private static string _ReturnText(DocEntry member)
    {
        if (member.Kind == DocKind.Constant) return _TypeOfMember(member);
        var at = member.Signature.LastIndexOf("):", StringComparison.Ordinal);
        return at < 0 ? "" : member.Signature[(at + 2)..].Trim();
    }

    private static string _KindWord(DocEntry entry) => entry.Kind switch
    {
        DocKind.Mold => "mold", DocKind.Enum => "enum", DocKind.Error => "error", DocKind.Ingot => "ingot",
        DocKind.Gear => "gear", DocKind.Guard => "guard", DocKind.Emit => "emit", DocKind.Train => "train",
        DocKind.Constant => "constante", DocKind.Extension => "extend", DocKind.Field => "champ", _ => "variante",
    };

    // ----- Les blocs d'une page -----

    private string _Head(DocPage page, string from)
    {
        var main = page.Main;
        var sb = new StringBuilder();
        var project = DocHtml.Escape(_input.ProjectName);
        var moduleLink = _FirstPageOf(page.Module) is { } first ? _Rel(from, first.Path) : _Rel(from, "index.html");
        sb.Append("<rds-breadcrumb><a href=\"").Append(_Rel(from, "index.html")).Append("\">").Append(project).Append("</a><a href=\"").Append(moduleLink).Append("\">")
            .Append(DocHtml.Escape(page.Module)).Append("</a><span>").Append(DocHtml.Escape(page.Title)).Append("</span></rds-breadcrumb>\n");

        sb.Append("<div class=\"rd-head\">\n<div class=\"rd-badges\">\n");
        var kindWord = page.Entries.Select(_KindWord).Distinct().Count() == 1 ? _KindWord(main) : "gear";
        sb.Append("<rds-badge tone=\"brand\" appearance=\"bold\">").Append(kindWord).Append("</rds-badge>\n");
        sb.Append(main.IsPublic ? "<rds-badge tone=\"success\" icon=\"check\">public</rds-badge>\n" : "<rds-badge tone=\"neutral\">privé</rds-badge>\n");
        var generics = page.Kind == PageKind.Type || page.Kind == PageKind.Extension ? main.Target.TypeParameters.Count : page.Entries.Max(e => e.Target.TypeParameters.Count);
        if (generics > 0) sb.Append("<rds-badge tone=\"neutral\">générique · ").Append(generics).Append(generics > 1 ? " paramètres" : " paramètre").Append("</rds-badge>\n");
        sb.Append("<span class=\"rd-source\"><rds-icon name=\"file\"></rds-icon>").Append(DocHtml.Escape(_SourceLine(main))).Append("</span>\n</div>\n");
        sb.Append("<h1 class=\"display rd-title\">").Append(DocHtml.Escape(page.Title)).Append("</h1>\n");
        if (main.Comment?.Summary is { Markdown.Length: > 0 } summary)
            sb.Append("<p class=\"body-lg rd-lead\">").Append(_Inline(summary.Markdown, from)).Append("</p>\n");
        return sb.Append("</div>\n").ToString();
    }

    private DocPage? _FirstPageOf(string module) =>
        _pages.Where(p => p.Module == module).OrderBy(p => _GroupOrder(p)).ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase).FirstOrDefault();

    private string _ImportBlock(DocPage page)
    {
        var names = new List<string> { page.Name };
        names.AddRange(page.Creation.Select(c => c.Name).Distinct());
        var list = string.Join(", ", names.Distinct());
        var text = _input.UseStd ? $"use <{page.Module}> only {{{list}}};" : $"import {page.Module} only {{{list}}};";
        return DocBlocks.Code("import", text, highlight: true);
    }

    private string _Signature(DocPage page, string from)
    {
        var main = page.Main;
        var text = main.Signature;
        if (main.Kind is DocKind.Mold or DocKind.Error && page.Members.Count > 0)
            text = main.Signature + " {\n" + string.Concat(page.Members.Select(m => "    " + m.Signature + ";\n")) + "}";
        else if (main.Kind == DocKind.Enum && page.Members.Count > 0)
            text = main.Signature + " {\n" + string.Join(",\n", page.Members.Select(m => "    " + m.Name)) + "\n}";
        return DocBlocks.Code(_SourceFile(main), text, highlight: true);
    }

    private string _TypeParams(DocComment comment, string from) =>
        _Dl(comment.TypeParams.Select(p => (p.Name, _Inline(p.Text.Markdown, from), false)));

    private string _ParamsAndReturn(DocComment comment, string from)
    {
        var items = comment.Params.Select(p => (p.Name, _Inline(p.Text.Markdown, from), false)).ToList();
        if (comment.Returns is { Markdown.Length: > 0 } returns) items.Add(("Retour", _Inline(returns.Markdown, from), true));
        return _Dl(items);
    }

    private string _Fails(DocComment comment, string from) =>
        _Table("Échecs", ["Type", "Cas"], comment.Fails.Select(f => ((string?)null, new[] { _Code(f.Type), _Inline(f.Text.Markdown, from) })));

    private string _Examples(DocComment comment, string from, StringBuilder sb, List<TocItem> toc)
    {
        if (comment.Examples.Count == 0) return "";
        _Section(sb, toc, "exemple", comment.Examples.Count > 1 ? "Exemples" : "Exemple");
        foreach (var example in comment.Examples) sb.Append(DocMarkdown.Render(example.Markdown, _Links(from)).Html);
        return "";
    }

    private void _Custom(StringBuilder sb, DocComment comment, string from)
    {
        foreach (var custom in comment.Custom)
            sb.Append("<rds-callout tone=\"neutral\" heading=\"").Append(DocHtml.Escape(custom.Name)).Append("\">")
                .Append(DocMarkdown.Render(custom.Text.Markdown, _Links(from)).Html).Append("</rds-callout>\n");
    }

    private void _SeeAlso(StringBuilder sb, List<TocItem> toc, DocComment comment, string from)
    {
        if (comment.SeeAlso.Count == 0) return;
        _Section(sb, toc, "voir", "Voir aussi");
        sb.Append("<div class=\"rd-tags\">");
        foreach (var reference in comment.SeeAlso)
        {
            var href = _Resolve(reference.Cref) is { } found ? _Rel(from, found.Page.Path, found.Anchor) : null;
            sb.Append(href is null ? "<rds-tag size=\"sm\">" : $"<rds-tag href=\"{DocHtml.Escape(href)}\" size=\"sm\">").Append(DocHtml.Escape(reference.Cref)).Append("</rds-tag>");
        }
        sb.Append("</div>\n");
    }

    /// <summary>Une fiche : la signature sur une bande, puis le résumé, les paramètres, le résultat et les échecs.</summary>
    private string _Card(DocEntry entry, string id, string from, string? pageLink = null)
    {
        var comment = entry.Comment;
        var sb = new StringBuilder();
        sb.Append("<article id=\"").Append(DocHtml.Escape(id)).Append("\" class=\"rd-member\">\n<div class=\"rd-member-sig\">").Append(_SignatureHtml(entry.Signature)).Append("</div>\n<div class=\"rd-member-body\">\n");
        if (comment?.Summary is { Markdown.Length: > 0 } summary) sb.Append("<p class=\"body\">").Append(_Inline(summary.Markdown, from)).Append("</p>\n");
        if (comment is not null)
        {
            if (comment.TypeParams.Count > 0 || comment.Params.Count > 0 || comment.Returns is { Markdown.Length: > 0 })
                sb.Append(_Dl(comment.TypeParams.Select(p => (p.Name, _Inline(p.Text.Markdown, from), false))
                    .Concat(comment.Params.Select(p => (p.Name, _Inline(p.Text.Markdown, from), false)))
                    .Concat(comment.Returns is { Markdown.Length: > 0 } returns ? [("Retour", _Inline(returns.Markdown, from), true)] : [])));
            if (comment.Fails.Count > 0) sb.Append(_Fails(comment, from));
            foreach (var example in comment.Examples) sb.Append(DocMarkdown.Render(example.Markdown, _Links(from)).Html);
        }
        if (pageLink is not null) sb.Append("<p class=\"helper rd-note\"><a href=\"").Append(DocHtml.Escape(pageLink)).Append("\">Page du gear</a></p>\n");
        return sb.Append("</div>\n</article>\n").ToString();
    }

    private static bool _NeedsCard(DocEntry member) =>
        member.Comment is { } c && (c.Params.Count > 0 || c.Fails.Count > 0 || c.Examples.Count > 0 || c.TypeParams.Count > 0);

    // ----- Les sections qui dépendent de la nature de la page -----

    private void _Fields(StringBuilder sb, List<TocItem> toc, DocPage page, string from)
    {
        if (page.Members.Count == 0) return;
        var isEnum = page.Main.Kind == DocKind.Enum;
        _Section(sb, toc, isEnum ? "variantes" : "champs", isEnum ? "Variantes" : "Champs");
        sb.Append(isEnum
            ? _Table($"Variantes de {page.Title}", ["Nom", "Description"], page.Members.Select(m => ((string?)null, new[] { _Code(m.Name), _Summary(m, from) })))
            : _Table($"Champs de {page.Title}", ["Nom", "Type", "Description"], page.Members.Select(m => ((string?)null, new[] { _Code(m.Name), _Code(_TypeOfMember(m)), _Summary(m, from) }))));
    }

    private string _Summary(DocEntry entry, string from) =>
        entry.Comment?.Summary is { Markdown.Length: > 0 } summary ? _Inline(summary.Markdown, from) : "";

    private void _Creation(StringBuilder sb, List<TocItem> toc, DocPage page, string from)
    {
        if (page.Creation.Count == 0) return;
        _Section(sb, toc, "creation", "Création");
        var own = _pages.Where(p => p.Kind == PageKind.Gear && p.Module == page.Module).ToDictionary(p => p.Name);
        foreach (var gear in page.Creation)
            sb.Append(_Card(gear, _Id(gear.Name + "-creation"), from, own.TryGetValue(gear.Name, out var gearPage) ? _Rel(from, gearPage.Path) : null));
    }

    private void _Extensions(StringBuilder sb, List<TocItem> toc, DocPage page, string from)
    {
        if (page.Extensions.Count == 0) return;
        var title = page.Kind == PageKind.Extension ? "Membres" : "Extensions";
        _Section(sb, toc, page.Kind == PageKind.Extension ? "membres" : "extensions", title);
        var used = new HashSet<string>(StringComparer.Ordinal);

        string Unique(string name)
        {
            var id = _Anchor(name);
            for (var i = 2; !used.Add(id); i++) id = _Anchor(name) + "-" + i;
            return id;
        }

        foreach (var block in page.Extensions)
        {
            sb.Append("<p class=\"helper rd-note\">Déclarées par ").Append(_Code(block.Entry.Signature)).Append(" dans ").Append(_Code(_SourceFile(block.Entry)));
            if (block.Entry.Comment?.Summary is { Markdown.Length: > 0 } summary) sb.Append(" — ").Append(_Inline(summary.Markdown, from));
            sb.Append("</p>\n");

            var simple = new List<(string Id, DocEntry Member)>();
            foreach (var member in block.Members)
            {
                var id = Unique(member.Name);
                if (_NeedsCard(member))
                {
                    sb.Append(_Card(member, id, from));
                    toc.Add(new TocItem(id, member.Name, Sub: true));
                }
                else simple.Add((id, member));
            }
            if (simple.Count == 0) continue;
            sb.Append(_Table("Autres membres", ["Membre", "Retour", "Description"],
                simple.Select(s => ((string?)s.Id, new[] { _Code(s.Member.Kind == DocKind.Constant ? s.Member.Name : s.Member.Name + "()"), _Code(_ReturnText(s.Member)), _Summary(s.Member, from) })), compact: true));
            toc.Add(new TocItem(simple[0].Id, string.Join(" · ", simple.Select(s => s.Member.Name)), Sub: true));
        }
    }

    // ----- La page entière -----

    private string _Body(DocPage page, string from, List<TocItem> toc)
    {
        var sb = new StringBuilder();
        sb.Append(_Head(page, from));
        var main = page.Main;
        var comment = main.Comment;

        if (page.Kind != PageKind.Extension) sb.Append(_ImportBlock(page));

        if (page.Kind == PageKind.Gear && page.Entries.Count > 1)
        {
            _Section(sb, toc, "signatures", "Signatures");
            for (var i = 0; i < page.Entries.Count; i++)
            {
                var id = _Id(page.Name + "-" + (i + 1));
                sb.Append(_Card(page.Entries[i], id, from));
                toc.Add(new TocItem(id, $"{page.Name} ({i + 1})", Sub: true));
            }
        }
        else if (page.Kind != PageKind.Extension)
        {
            _Section(sb, toc, "signature", "Signature");
            sb.Append(_Signature(page, from));
        }

        if (comment is not null && !(page.Kind == PageKind.Gear && page.Entries.Count > 1))
        {
            if (comment.Remarks is { Markdown.Length: > 0 } remarks)
            {
                _Section(sb, toc, "remarques", "Remarques");
                sb.Append("<div class=\"rd-prose\">").Append(DocMarkdown.Render(remarks.Markdown, _Links(from)).Html).Append("</div>\n");
            }
            if (comment.TypeParams.Count > 0)
            {
                _Section(sb, toc, "generiques", "Paramètres génériques");
                sb.Append(_TypeParams(comment, from));
            }
            if (comment.Params.Count > 0 || comment.Returns is { Markdown.Length: > 0 })
            {
                _Section(sb, toc, "parametres", comment.Params.Count > 0 ? "Paramètres" : "Retour");
                sb.Append(_ParamsAndReturn(comment, from));
            }
            if (comment.Fails.Count > 0)
            {
                _Section(sb, toc, "echecs", "Échecs");
                sb.Append(_Fails(comment, from));
            }
        }

        _Fields(sb, toc, page, from);
        _Creation(sb, toc, page, from);
        _Extensions(sb, toc, page, from);

        if (comment is not null && !(page.Kind == PageKind.Gear && page.Entries.Count > 1))
            _Examples(comment, from, sb, toc);
        if (comment is not null)
        {
            _Custom(sb, comment, from);
            _SeeAlso(sb, toc, comment, from);
        }
        return sb.ToString();
    }
}
