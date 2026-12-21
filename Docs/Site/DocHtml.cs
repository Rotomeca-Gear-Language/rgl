using System.Net;

namespace Rgl.Docs.Site;

/// <summary>Échappement du texte écrit dans les pages : rien de ce qui vient d'un commentaire ou du README n'est recopié tel quel.</summary>
internal static class DocHtml
{
    /// <summary>Le texte, échappé pour un contenu ou un attribut.</summary>
    public static string Escape(string text) => WebUtility.HtmlEncode(text);
}

/// <summary>Les blocs que les pages et le Markdown écrivent de la même façon.</summary>
internal static class DocBlocks
{
    /// <summary>
    /// Un bloc de code : une barre (l'étiquette, le bouton « Copier ») puis le code. Le code d'un bloc <c>rgl</c> est coloré ; un autre est échappé tel quel.
    /// </summary>
    /// <param name="label">Ce que la barre affiche : le nom du fichier, ou la langue.</param>
    /// <param name="code">Le texte du bloc.</param>
    /// <param name="highlight">Vrai pour colorer le code comme du RGL.</param>
    public static string Code(string label, string code, bool highlight)
    {
        var body = highlight ? DocHighlighter.Html(code) : DocHtml.Escape(code);
        return "<div class=\"rd-code\"><div class=\"rd-code-bar\"><span>" + DocHtml.Escape(label)
            + "</span><rds-icon-button icon=\"copy\" size=\"sm\" label=\"Copier le code\"></rds-icon-button></div><pre class=\"rgl-code\"><code>" + body + "</code></pre></div>\n";
    }
}
