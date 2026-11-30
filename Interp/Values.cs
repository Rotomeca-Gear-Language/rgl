using System.Globalization;
using Rgl.IR.Types;

namespace Rgl.Interp;

/// <summary>
/// Les valeurs d'exécution : un entier (de toute taille) est un <see cref="Int128"/>, un flottant un <see cref="double"/>
/// (arrondi au <see cref="float"/> pour un <c>float</c>), puis <see cref="bool"/>, <see cref="string"/> et <see langword="null"/>.
/// </summary>
internal static class Values
{
    /// <summary>La plus petite valeur d'un entier de ce type.</summary>
    public static Int128 Min(PrimitiveKind kind) => kind switch
    {
        PrimitiveKind.Byte => sbyte.MinValue,
        PrimitiveKind.Short => short.MinValue,
        PrimitiveKind.Int => int.MinValue,
        PrimitiveKind.Long => long.MinValue,
        _ => 0,
    };

    /// <summary>La plus grande valeur d'un entier de ce type.</summary>
    public static Int128 Max(PrimitiveKind kind) => kind switch
    {
        PrimitiveKind.Byte => sbyte.MaxValue,
        PrimitiveKind.UByte => byte.MaxValue,
        PrimitiveKind.Short => short.MaxValue,
        PrimitiveKind.UShort => ushort.MaxValue,
        PrimitiveKind.Int => int.MaxValue,
        PrimitiveKind.UInt => uint.MaxValue,
        PrimitiveKind.Long => long.MaxValue,
        _ => ulong.MaxValue,
    };

    /// <summary>Vrai si <paramref name="value"/> tient dans un entier de ce type.</summary>
    public static bool Fits(Int128 value, PrimitiveKind kind) => value >= Min(kind) && value <= Max(kind);

    /// <summary>La valeur ramenée dans l'intervalle du type, par réduction modulo 2^n comme le fait le matériel.</summary>
    public static Int128 Wrap(Int128 value, PrimitiveKind kind)
    {
        var bits = _Bits(kind);
        var modulus = (UInt128)1 << bits;
        var reduced = (UInt128)value & (modulus - 1);
        if (Min(kind) < 0 && reduced >= modulus >> 1)
            return (Int128)reduced - (Int128)modulus;
        return (Int128)reduced;
    }

    /// <summary>Le nombre de bits d'un type entier.</summary>
    public static int Bits(PrimitiveKind kind) => _Bits(kind);

    private static int _Bits(PrimitiveKind kind) => kind switch
    {
        PrimitiveKind.Byte or PrimitiveKind.UByte => 8,
        PrimitiveKind.Short or PrimitiveKind.UShort => 16,
        PrimitiveKind.Int or PrimitiveKind.UInt => 32,
        _ => 64,
    };

    /// <summary>Le texte d'une valeur, tel qu'un gabarit ou une écriture sur la console l'écrit.</summary>
    public static string Text(object? value) => value switch
    {
        null => "null",
        string text => text,
        bool flag => flag ? "true" : "false",
        Int128 number => number.ToString(CultureInfo.InvariantCulture),
        double number => _DoubleText(number),
        RglDuration duration => duration.Milliseconds.ToString(CultureInfo.InvariantCulture) + "ms",
        RglDateTime instant => Interpreter.IsoText(instant.Milliseconds),
        RglMold or RglTuple or RglEnum or RglUnion or RglResult or List<object?> or SortedDictionary<object, object?> => Composite.Text(value, false),
        _ => value.ToString() ?? "",
    };

    /// <summary>Le plus court texte qui se relit pareil, avec toujours un point ou un exposant : <c>2.0</c>, <c>0.1</c>, <c>1e+20</c>.</summary>
    private static string _DoubleText(double number)
    {
        if (double.IsNaN(number)) return "nan";
        if (double.IsPositiveInfinity(number)) return "inf";
        if (double.IsNegativeInfinity(number)) return "-inf";

        var text = number.ToString("R", CultureInfo.InvariantCulture);
        if (text.Contains('E', StringComparison.Ordinal))
        {
            var parts = text.Split('E');
            var exponent = int.Parse(parts[1], CultureInfo.InvariantCulture);
            return parts[0] + "e" + (exponent < 0 ? "-" : "+") + Math.Abs(exponent).ToString("00", CultureInfo.InvariantCulture);
        }
        return text.Contains('.', StringComparison.Ordinal) ? text : text + ".0";
    }
}
