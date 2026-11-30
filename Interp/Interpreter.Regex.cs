using System.Text;
using System.Text.RegularExpressions;
using Rgl.IR.Expressions;

namespace Rgl.Interp;

/// <summary>Une expression régulière, déjà traduite pour .NET, avec son drapeau <c>g</c>.</summary>
/// <param name="Regex">L'expression compilée.</param>
/// <param name="Global">Vrai pour toutes les occurrences, faux pour la première seulement.</param>
internal sealed record RglRegex(Regex Regex, bool Global);

internal sealed partial class Interpreter
{
    private bool _TryEvaluateRegex(IrExpression expression, out object? result)
    {
        result = expression switch
        {
            IrRegexConstant constant => new RglRegex(_Translate(constant), constant.Global),
            IrRegexOp op => _RegexOperation(op),
            _ => _Missing,
        };
        return !ReferenceEquals(result, _Missing);
    }

    private object? _RegexOperation(IrRegexOp op)
    {
        var regex = (RglRegex)_Evaluate(op.Target)!;
        var subject = (string)_Evaluate(op.Subject)!;
        switch (op.Operation)
        {
            case RegexOperation.Test:
                return regex.Regex.IsMatch(subject);
            case RegexOperation.Match:
            {
                var match = regex.Regex.Match(subject);
                if (!match.Success) return null;
                return match.Groups.Cast<Group>().Select(g => (object?)(g.Success ? g.Value : "")).ToList();
            }
            case RegexOperation.Find:
            {
                var found = regex.Global ? regex.Regex.Matches(subject).Cast<Match>() : regex.Regex.Match(subject) is { Success: true } first ? [first] : [];
                return found.Select(m => (object?)m.Value).ToList();
            }
            default:
            {
                var replacement = (string)_Evaluate(op.Replacement!)!;
                var evaluator = new MatchEvaluator(m => _Expand(replacement, m));
                return regex.Global ? regex.Regex.Replace(subject, evaluator) : regex.Regex.Replace(subject, evaluator, 1);
            }
        }
    }

    /// <summary><c>$0</c> à <c>$9</c> et <c>$$</c> dans le texte de remplacement ; un groupe qui n'existe pas ou n'a pas participé donne le texte vide.</summary>
    private static string _Expand(string replacement, Match match)
    {
        var result = new StringBuilder();
        for (var i = 0; i < replacement.Length; i++)
        {
            if (replacement[i] != '$' || i + 1 >= replacement.Length)
            {
                result.Append(replacement[i]);
            }
            else if (replacement[i + 1] == '$')
            {
                result.Append('$');
                i++;
            }
            else if (replacement[i + 1] is >= '0' and <= '9')
            {
                var group = replacement[i + 1] - '0';
                if (group < match.Groups.Count && match.Groups[group].Success) result.Append(match.Groups[group].Value);
                i++;
            }
            else
            {
                result.Append('$');
            }
        }
        return result.ToString();
    }

    /// <summary>
    /// Le motif RGL traduit pour .NET : <c>.</c> passe les fins de ligne sauf avec le drapeau <c>m</c>, <c>$</c> ne vaut la fin du texte que sans <c>m</c>,
    /// <c>\d \w \s</c> et le drapeau <c>i</c> ne connaissent que l'ASCII, et les groupes nommés deviennent de simples groupes (numérotés dans l'ordre).
    /// </summary>
    private static Regex _Translate(IrRegexConstant constant)
    {
        var multiline = constant.Flags.Contains('m', StringComparison.Ordinal);
        var ignoreCase = constant.Flags.Contains('i', StringComparison.Ordinal);
        var pattern = constant.Pattern;
        var output = new StringBuilder();
        var inClass = false;

        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (c == '\\' && i + 1 < pattern.Length)
            {
                var next = pattern[++i];
                var (body, negated) = next switch
                {
                    'd' => ("0-9", false), 'D' => ("0-9", true),
                    'w' => ("A-Za-z0-9_", false), 'W' => ("A-Za-z0-9_", true),
                    's' => (" \\t\\n\\r\\f\\v", false), 'S' => (" \\t\\n\\r\\f\\v", true),
                    _ => ("", false),
                };
                if (body.Length == 0) output.Append('\\').Append(next);
                else if (inClass && !negated) output.Append(body);
                else output.Append('[').Append(negated ? "^" : "").Append(body).Append(']');
                continue;
            }
            if (inClass)
            {
                if (c == ']') inClass = false;
                output.Append(c);
                continue;
            }
            switch (c)
            {
                case '[':
                    inClass = true;
                    output.Append(c);
                    if (i + 1 < pattern.Length && pattern[i + 1] == '^') output.Append(pattern[++i]);
                    if (i + 1 < pattern.Length && pattern[i + 1] == ']') output.Append('\\').Append(pattern[++i]);
                    break;
                case '.':
                    output.Append(multiline ? "[^\\n]" : "[\\s\\S]");
                    break;
                case '$':
                    output.Append(multiline ? "(?=\\n|\\z)" : "\\z");
                    break;
                case '(' when i + 2 < pattern.Length && pattern[i + 1] == '?' && pattern[i + 2] == '<' && i + 3 < pattern.Length && pattern[i + 3] is not ('=' or '!'):
                {
                    var close = pattern.IndexOf('>', i);
                    output.Append('(');
                    i = close;
                    break;
                }
                default:
                    output.Append(c);
                    break;
            }
        }

        var options = RegexOptions.CultureInvariant | (multiline ? RegexOptions.Multiline : RegexOptions.None);
        var text = output.ToString();
        if (ignoreCase) text = "(?i)" + text;
        return new Regex(text, options);
    }
}
