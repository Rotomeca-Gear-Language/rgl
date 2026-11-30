using Rgl.IR.Expressions;

namespace Rgl.Interp;

/// <summary>Une durée : un nombre entier de millisecondes sur 64 bits signés.</summary>
/// <param name="Milliseconds">Les millisecondes.</param>
internal readonly record struct RglDuration(long Milliseconds);

/// <summary>Un instant en UTC : des millisecondes depuis 1970-01-01T00:00:00Z, sur 64 bits signés.</summary>
/// <param name="Milliseconds">Les millisecondes depuis l'époque.</param>
internal readonly record struct RglDateTime(long Milliseconds);

internal sealed partial class Interpreter
{
    private bool _TryEvaluateTemporal(IrExpression expression, out object? result)
    {
        result = expression switch
        {
            IrDurationConstant duration => new RglDuration(duration.Milliseconds),
            IrDurationMilliseconds milliseconds => _Evaluate(milliseconds.Value) switch { RglDuration d => (Int128)d.Milliseconds, RglDateTime t => (Int128)t.Milliseconds, var other => other },
            IrDurationOf of => new RglDuration(_Milliseconds(_Evaluate(of.Value))),
            IrDateTimeOf of => new RglDateTime(_Milliseconds(_Evaluate(of.Value))),
            IrNow => new RglDateTime(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()),
            _ => _Missing,
        };
        return !ReferenceEquals(result, _Missing);
    }

    private static long _Milliseconds(object? value) => value is Int128 integer ? (long)integer : (long)(Int128)value!;

    /// <summary>
    /// Une opération où une durée ou une date entre : durée ± durée, durée ± entier (des millisecondes), durée × entier, durée ÷ entier, durée ÷ durée (un
    /// entier), date ± durée, date − date (une durée). Un débordement ou une division par zéro arrête toujours le programme.
    /// </summary>
    private object? _Temporal(IrBinary binary, object? left, object? right)
    {
        static Int128 Ms(object? value) => value switch
        {
            RglDuration d => d.Milliseconds,
            RglDateTime t => t.Milliseconds,
            _ => (Int128)value!,
        };

        Int128 result;
        switch (binary.Operator)
        {
            case IrBinaryOperator.Add:
                result = Ms(left) + Ms(right);
                break;
            case IrBinaryOperator.Subtract:
                result = Ms(left) - Ms(right);
                break;
            case IrBinaryOperator.Multiply:
                result = Ms(left) * Ms(right);
                break;
            case IrBinaryOperator.Divide:
                if (Ms(right) == 0) throw new ProgramStopException("division entière par zéro");
                result = Ms(left) / Ms(right);
                break;
            default:
                throw new InterpreterUnsupportedException(binary.Span, $"l'opérateur {binary.Operator} sur des durées");
        }

        // durée ÷ durée donne un entier ; le reste donne une durée ou une date selon le type de l'expression.
        if (binary.Type is IR.Types.PrimitiveType { Kind: IR.Types.PrimitiveKind.Duration or IR.Types.PrimitiveKind.DateTime } temporal)
        {
            if (result < long.MinValue || result > long.MaxValue)
                throw new ProgramStopException(temporal.Kind == IR.Types.PrimitiveKind.Duration ? "débordement de durée" : "débordement de date");
            return temporal.Kind == IR.Types.PrimitiveKind.Duration ? new RglDuration((long)result) : new RglDateTime((long)result);
        }
        return result;
    }

    /// <summary>Le texte ISO 8601 UTC d'un instant : <c>2026-10-24T10:30:00Z</c>, avec <c>.mmm</c> si les millisecondes ne sont pas nulles.</summary>
    internal static string IsoText(long milliseconds)
    {
        var days = Math.DivRem(milliseconds, 86_400_000L, out var rest);
        if (rest < 0)
        {
            rest += 86_400_000L;
            days--;
        }

        // Jours depuis 1970 → date civile (algorithme de Howard Hinnant).
        var z = days + 719_468;
        var era = (z >= 0 ? z : z - 146_096) / 146_097;
        var dayOfEra = z - era * 146_097;
        var yearOfEra = (dayOfEra - dayOfEra / 1_460 + dayOfEra / 36_524 - dayOfEra / 146_096) / 365;
        var year = yearOfEra + era * 400;
        var dayOfYear = dayOfEra - (365 * yearOfEra + yearOfEra / 4 - yearOfEra / 100);
        var mp = (5 * dayOfYear + 2) / 153;
        var day = dayOfYear - (153 * mp + 2) / 5 + 1;
        var month = mp < 10 ? mp + 3 : mp - 9;
        if (month <= 2) year++;

        var yearText = year is >= 0 and <= 9999 ? year.ToString("0000") : (year < 0 ? "-" : "+") + Math.Abs(year).ToString("000000");
        var text = $"{yearText}-{month:00}-{day:00}T{rest / 3_600_000:00}:{rest / 60_000 % 60:00}:{rest / 1000 % 60:00}";
        if (rest % 1000 != 0) text += "." + (rest % 1000).ToString("000");
        return text + "Z";
    }
}
