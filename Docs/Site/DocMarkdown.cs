using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Rgl.Docs.Site;

/// <summary>
/// Le Markdown des commentaires et du README en HTML. Aucun HTML brut n'est recopié (tout le texte est échappé), les blocs de code <c>rgl</c> sont
/// colorés par le lexer du compilateur, et un nom de symbole écrit en code est un lien quand une page le décrit.
/// </summary>
internal static class DocMarkdown
{
    private static readonly MarkdownPipeline _pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseAutoIdentifiers()
        .UseEmphasisExtras()
        .UseTaskLists()
        .DisableHtml()
        .Build();

    /// <summary>Un titre de niveau 2 du texte : de quoi bâtir le sommaire de la page.</summary>
    public sealed record Heading(string Id, string Text);

    /// <summary>Le résultat du rendu : le HTML et les titres de niveau 2.</summary>
    public sealed record Result(string Html, IReadOnlyList<Heading> Headings);

    /// <summary>Rend <paramref name="markdown"/> ; <paramref name="link"/> donne l'adresse de la page d'un symbole (ou <see langword="null"/> s'il n'en a pas).</summary>
    /// <param name="markdown">Le texte à rendre.</param>
    /// <param name="link">Résout le nom écrit en code vers une adresse relative ; <see langword="null"/> pour ne rien lier.</param>
    /// <param name="display">Vrai pour que le premier titre de niveau 1 soit le grand titre de la page (<c>display</c>).</param>
    public static Result Render(string markdown, Func<string, string?>? link = null, bool display = false)
    {
        var document = Markdown.Parse(markdown, _pipeline);

        if (display && document.Descendants<HeadingBlock>().FirstOrDefault(h => h.Level == 1) is { } first)
            first.GetAttributes().AddClass("display");

        if (link is not null)
            foreach (var code in document.Descendants<CodeInline>().ToList())
                if (link(code.Content) is { } href)
                {
                    var anchor = new LinkInline(href, "");
                    code.ReplaceBy(anchor);
                    anchor.AppendChild(code);
                }

        var headings = document.Descendants<HeadingBlock>()
            .Where(h => h.Level == 2 && h.GetAttributes().Id is not null)
            .Select(h => new Heading(h.GetAttributes().Id!, string.Concat(h.Inline?.Descendants<LiteralInline>().Select(l => l.Content.ToString()) ?? [])))
            .ToList();

        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        _pipeline.Setup(renderer);
        renderer.ObjectRenderers.Replace<CodeBlockRenderer>(new RglCodeBlockRenderer());
        renderer.Render(document);
        writer.Flush();
        return new Result(writer.ToString(), headings);
    }

    /// <summary>Rend le texte d'une balise en HTML simple, sans le paragraphe qui l'enveloppe quand il n'y en a qu'un.</summary>
    public static string Inline(string markdown, Func<string, string?>? link = null)
    {
        var html = Render(markdown, link).Html.Trim();
        return html.StartsWith("<p>", StringComparison.Ordinal) && html.EndsWith("</p>", StringComparison.Ordinal) && html.IndexOf("<p>", 3, StringComparison.Ordinal) < 0
            ? html[3..^4]
            : html;
    }

    /// <summary>Écrit un bloc de code avec sa barre : coloré si c'est du RGL.</summary>
    private sealed class RglCodeBlockRenderer : HtmlObjectRenderer<CodeBlock>
    {
        protected override void Write(HtmlRenderer renderer, CodeBlock block)
        {
            var language = (block as FencedCodeBlock)?.Info?.Trim();
            var code = block.Lines.ToString().TrimEnd('\r', '\n');
            renderer.Write(DocBlocks.Code(string.IsNullOrEmpty(language) ? "rgl" : language, code, DocHighlighter.Handles(language)));
        }
    }
}
