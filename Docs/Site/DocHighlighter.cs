using System.Text;
using Rgl.Diagnostics;
using Rgl.Syntax;
using Rgl.Text;

namespace Rgl.Docs.Site;

/// <summary>
/// Colore du code RGL au moment de la génération, sans JavaScript : le lexer du compilateur découpe le texte et chaque morceau reçoit une classe
/// (<c>k</c> mot-clé, <c>t</c> type, <c>f</c> gear, <c>s</c> texte, <c>n</c> nombre, <c>c</c> commentaire). Un texte d'une autre langue est seulement échappé.
/// </summary>
internal static class DocHighlighter
{
    /// <summary>Les langues que la coloration lit : celle du compilateur, et le bloc sans langue des commentaires.</summary>
    public static bool Handles(string? language) => string.IsNullOrWhiteSpace(language) || language.Trim().Equals("rgl", StringComparison.OrdinalIgnoreCase);

    /// <summary>Le code en HTML coloré, sans balise englobante.</summary>
    public static string Html(string code)
    {
        var tokens = new Lexer(new SourceText("doc.rgl", code), new DiagnosticBag()).Tokenize().Tokens;
        var html = new StringBuilder();
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            foreach (var trivia in token.Before) _Trivia(html, trivia);
            if (token.Kind != TokenKind.EndOfFile) _Token(html, token, i > 0 ? tokens[i - 1] : null, i > 1 ? tokens[i - 2] : null, i + 1 < tokens.Count ? tokens[i + 1] : null);
            foreach (var trivia in token.After) _Trivia(html, trivia);
        }
        return html.ToString();
    }

    private static void _Trivia(StringBuilder html, Trivia trivia)
    {
        var text = DocHtml.Escape(trivia.Span.Text);
        if (trivia.Kind is TriviaKind.SingleComment or TriviaKind.DocComment or TriviaKind.BlockComment) html.Append("<span class=\"c\">").Append(text).Append("</span>");
        else html.Append(text);
    }

    private static void _Token(StringBuilder html, Token token, Token? previous, Token? beforePrevious, Token? next)
    {
        var text = DocHtml.Escape(token.Text);
        switch (_ClassOf(token, previous, beforePrevious, next))
        {
            case { } @class: html.Append("<span class=\"").Append(@class).Append("\">").Append(text).Append("</span>"); break;
            default: html.Append(text); break;
        }
    }

    private static string? _ClassOf(Token token, Token? previous, Token? beforePrevious, Token? next)
    {
        var kind = token.Kind;
        if (kind is TokenKind.IntegerLiteral or TokenKind.FloatLiteral or TokenKind.DurationLiteral) return "n";
        if (kind is TokenKind.StringLiteral or TokenKind.RawStringLiteral or TokenKind.TemplateStringLiteral or TokenKind.MutableStringLiteral or TokenKind.SymbolLiteral or TokenKind.RegexLiteral) return "s";
        if (SyntaxFacts.IsPrimitiveType(kind)) return "t";
        if (kind.ToString().EndsWith("Keyword", StringComparison.Ordinal)) return "k";
        if (kind != TokenKind.Identifier) return null;

        // « use <Module> » : le nom du module s'écrit comme un type.
        if (previous?.Kind == TokenKind.Less && beforePrevious?.Text == "use") return "t";
        // Le nom d'un gear à sa déclaration, ou appelé.
        if (previous?.Kind is TokenKind.GearKeyword or TokenKind.GuardKeyword or TokenKind.EmitKeyword or TokenKind.PureKeyword or TokenKind.UnsafeKeyword && next?.Kind is TokenKind.OpenParen or TokenKind.Less) return "f";
        if (next?.Kind == TokenKind.OpenParen && !char.IsUpper(token.Text[0])) return "f";
        return char.IsUpper(token.Text[0]) ? "t" : null;
    }
}
