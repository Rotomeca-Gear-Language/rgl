using System.Globalization;
using System.Text.RegularExpressions;
using Rgl.IR.Expressions;
using Rgl.IR.Types;

namespace Rgl.Interp;

/// <summary>Un symbole <c>§nom</c> : deux symboles de même nom sont égaux.</summary>
/// <param name="Name">Le nom.</param>
internal sealed record RglSymbol(string Name)
{
    /// <inheritdoc/>
    public override string ToString() => Name;
}

internal sealed partial class Interpreter
{
    private static readonly Regex _decimal = new(@"^-?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex _special = new(@"^-?(inf|infinity|nan)$", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private bool _TryEvaluateCast(IrExpression expression, out object? result)
    {
        result = expression switch
        {
            IrSymbolConstant symbol => new RglSymbol(symbol.Name),
            IrParseNumber parse => _ParseNumber(parse),
            IrTryParseNumber parse => _ParseNumberOrNull(_Evaluate(parse.Text) as string, parse.Result.Inner as PrimitiveType),
            IrBoundCheck check => _BoundCheck(check),
            IrTryCast tryCast => _TryCast(tryCast),
            _ => _Missing,
        };
        return !ReferenceEquals(result, _Missing);
    }

    /// <summary>
    /// <c>texte as! T</c> : le texte entier doit être un nombre de ce type ; sinon le guard échoue avec une <c>CastError</c> qui garde le texte refusé
    /// et le type visé.
    /// </summary>
    private object? _ParseNumber(IrParseNumber parse)
    {
        var text = (string)_Evaluate(parse.Text)!;
        var parsed = _ParseNumberOrNull(text, parse.Target);
        if (parsed is not null) return parsed;

        var message = "« " + text + " » n'est pas un " + parse.Target;
        if (!_inGuard) throw new ProgramStopException(message, parse.Span);
        throw new GuardFailureException(_MakeError(_program.CastError, message, parse.Span, text, parse.Target.ToString()));
    }

    /// <summary>
    /// Un texte lu comme un nombre, comme <c>std::from_chars</c> : tout le texte, un signe <c>-</c> seulement, pas d'espace, un entier dans l'intervalle
    /// du type ; <see langword="null"/> si ce n'est pas un nombre de ce type.
    /// </summary>
    private static object? _ParseNumberOrNull(string? text, PrimitiveType? target)
    {
        if (text is null || target is null) return null;
        if (target.IsInteger)
        {
            if (text.Length == 0 || !text.All(c => c is >= '0' and <= '9' || c == '-') || text.LastIndexOf('-') > 0) return null;
            if (text == "-" || (text[0] == '-' && Values.Min(target.Kind) == 0)) return null;
            if (!Int128.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)) return null;
            return Values.Fits(number, target.Kind) && (target.Bounds is null || target.Bounds.Contains(_BoundsKey(number))) ? number : null;
        }

        if (!_decimal.IsMatch(text) && !_special.IsMatch(text)) return null;
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return null;
        if (double.IsInfinity(value) && !_special.IsMatch(text)) return null;
        var parsed = target.Kind == PrimitiveKind.Float ? (double)(float)value : value;
        return target.Bounds is null || target.Bounds.Contains(parsed) ? parsed : null;
    }

    private static object _BoundsKey(Int128 number) => number >= long.MinValue && number <= long.MaxValue ? (long)number : (double)number;

    private static bool _InBounds(NumericBounds bounds, object? value) =>
        value is Int128 integer ? bounds.Contains(_BoundsKey(integer)) : bounds.Contains(Composite.ToDouble(value));

    /// <summary>Une valeur qui entre dans un type borné : elle-même, ou l'arrêt du programme (l'échec du guard) hors des bornes.</summary>
    private object? _BoundCheck(IrBoundCheck check)
    {
        var value = _Evaluate(check.Value);
        if (check.Target.Bounds is null || value is null || _InBounds(check.Target.Bounds, value)) return value;
        throw _Fail($"valeur hors des bornes de {check.Target}", check.Span, cast: true);
    }

    /// <summary><c>v as? T</c> : la valeur convertie si elle tient dans <c>T</c> (et dans ses bornes), <see langword="null"/> sinon ; <see langword="null"/> reste <see langword="null"/>.</summary>
    private object? _TryCast(IrTryCast cast)
    {
        var value = _Evaluate(cast.Value);
        if (value is null || cast.Result.Inner is not PrimitiveType target) return null;

        object converted;
        if (target.Kind is PrimitiveKind.Float or PrimitiveKind.Double)
        {
            converted = _RoundTo(Composite.ToDouble(value), target);
        }
        else if (value is double number)
        {
            if (double.IsNaN(number) || Math.Abs(number) >= 1.9e19) return null;
            var truncated = (Int128)Math.Truncate(number);
            if (!Values.Fits(truncated, target.Kind)) return null;
            converted = truncated;
        }
        else
        {
            var integer = (Int128)value;
            if (!Values.Fits(integer, target.Kind)) return null;
            converted = integer;
        }
        return target.Bounds is null || _InBounds(target.Bounds, converted) ? converted : null;
    }
}
