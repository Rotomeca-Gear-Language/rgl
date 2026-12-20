using Rgl.IR.Symbols;

namespace Rgl.Interp;

/// <summary>Une valeur de mold : ses champs par nom.</summary>
/// <param name="mold">Le mold dont elle est faite, qui donne l'ordre des champs et dit si c'est une erreur.</param>
internal sealed class RglMold(MoldSymbol mold)
{
    /// <summary>Le mold.</summary>
    public MoldSymbol Mold { get; } = mold;

    /// <summary>Les valeurs des champs, par nom.</summary>
    public Dictionary<string, object?> Fields { get; } = [];
}

/// <summary>Un tuple : ses éléments, modifiables un à un par une variable <c>mut</c>.</summary>
/// <param name="items">Les éléments.</param>
internal sealed class RglTuple(object?[] items)
{
    /// <summary>Les éléments.</summary>
    public object?[] Items { get; } = items;
}

/// <summary>Une variante d'enum.</summary>
/// <param name="Enum">L'enum.</param>
/// <param name="Index">Le rang de la variante.</param>
internal sealed record RglEnum(EnumSymbol Enum, int Index)
{
    /// <summary>Le nom de la variante.</summary>
    public string Name => Enum.Variants[Index].Name;
}

/// <summary>Ordre des clés d'un dictionnaire : les entiers par valeur, les textes octet par octet, comme le runtime.</summary>
internal sealed class KeyComparer : IComparer<object>
{
    /// <summary>L'ordre unique.</summary>
    public static readonly KeyComparer Instance = new();

    /// <inheritdoc/>
    public int Compare(object? x, object? y) => (x, y) switch
    {
        (Int128 a, Int128 b) => a.CompareTo(b),
        (string a, string b) => string.CompareOrdinal(a, b),
        (bool a, bool b) => a.CompareTo(b),
        (RglEnum a, RglEnum b) => a.Index.CompareTo(b.Index),
        _ => 0,
    };
}

/// <summary>Opérations communes aux valeurs composées : copie, égalité et texte.</summary>
internal static class Composite
{
    /// <summary>Un nouveau dictionnaire vide, trié par clé.</summary>
    public static SortedDictionary<object, object?> NewDictionary() => new(KeyComparer.Instance);

    /// <summary>Copie profonde : RGL copie à chaque affectation, deux variables ne partagent jamais leur contenu.</summary>
    public static object? Clone(object? value)
    {
        switch (value)
        {
            case List<object?> list:
                return list.Select(Clone).ToList();
            case RglMold mold:
            {
                var copy = new RglMold(mold.Mold);
                foreach (var (name, field) in mold.Fields) copy.Fields[name] = Clone(field);
                return copy;
            }
            case RglTuple tuple:
                return new RglTuple([.. tuple.Items.Select(Clone)]);
            case RglUnion union:
                return union with { Value = Clone(union.Value) };
            case RglResult result:
                return result with { Value = Clone(result.Value) };
            case SortedDictionary<object, object?> dictionary:
            {
                var copy = NewDictionary();
                foreach (var (key, item) in dictionary) copy[key] = Clone(item);
                return copy;
            }
            default:
                return value;
        }
    }

    /// <summary>L'égalité de deux valeurs, champ par champ et élément par élément.</summary>
    public static bool Equal(object? left, object? right)
    {
        switch (left, right)
        {
            case (null, null):
                return true;
            case (null, _) or (_, null):
                return false;
            case (Int128 a, Int128 b):
                return a == b;
            case (string a, string b):
                return string.Equals(a, b, StringComparison.Ordinal);
            case (bool a, bool b):
                return a == b;
            case (RglEnum a, RglEnum b):
                return a == b;
            case (RglSymbol a, RglSymbol b):
                return a == b;
            case (RglDuration a, RglDuration b):
                return a == b;
            case (RglDateTime a, RglDateTime b):
                return a == b;
            case (List<object?> a, List<object?> b):
                return a.Count == b.Count && a.Zip(b).All(p => Equal(p.First, p.Second));
            case (RglUnion a, RglUnion b):
                return a.Union.Members[a.Index] == b.Union.Members[b.Index] && Equal(a.Value, b.Value);
            case (RglResult a, RglResult b):
                return a.IsOk == b.IsOk && Equal(a.Value, b.Value);
            case (RglTuple a, RglTuple b):
                return a.Items.Zip(b.Items).All(p => Equal(p.First, p.Second));
            case (RglMold a, RglMold b):
                return a.Fields.Count == b.Fields.Count && a.Fields.All(f => b.Fields.TryGetValue(f.Key, out var other) && Equal(f.Value, other));
            case (SortedDictionary<object, object?> a, SortedDictionary<object, object?> b):
                return a.Count == b.Count && a.All(e => b.TryGetValue(e.Key, out var other) && Equal(e.Value, other));
            default:
                return ToDouble(left) == ToDouble(right);
        }
    }

    /// <summary>Un entier ou un flottant vu comme un flottant.</summary>
    public static double ToDouble(object? value) => value is Int128 integer ? (double)integer : (double)value!;

    /// <summary>
    /// Le texte d'une valeur composée, comme l'écrit un gabarit : <c>[1, "a"]</c>, <c>[k: v]</c> (<c>[:]</c> vide), <c>(1, "a")</c>,
    /// <c>{nom: "Héros"}</c>, « message (où) » pour une erreur, le nom d'une variante.
    /// </summary>
    public static string Text(object? value, bool quoted)
    {
        switch (value)
        {
            case string text when quoted:
                return "\"" + text + "\"";
            case List<object?> list:
                return "[" + string.Join(", ", list.Select(i => Text(i, true))) + "]";
            case SortedDictionary<object, object?> dictionary:
                return dictionary.Count == 0 ? "[:]" : "[" + string.Join(", ", dictionary.Select(e => Text(e.Key, true) + ": " + Text(e.Value, true))) + "]";
            case RglTuple tuple:
                return "(" + string.Join(", ", tuple.Items.Select(i => Text(i, true))) + ")";
            case RglEnum variant:
                return variant.Name;
            case RglUnion union:
                // Comme le C++ : un membre d'union s'écrit comme un champ, une chaîne entre guillemets.
                return Text(union.Value, true);
            case RglResult result:
                return (result.IsOk ? "ok(" : "err(") + Text(result.Value, true) + ")";
            case RglMold { Mold.IsError: true } error:
                return Values.Text(error.Fields.GetValueOrDefault("message")) + " (" + Values.Text(error.Fields.GetValueOrDefault("where")) + ")";
            case RglMold mold:
                return "{" + string.Join(", ", mold.Mold.Fields.Select(f => f.Name + ": " + Text(mold.Fields[f.Name], true))) + "}";
            default:
                return Values.Text(value);
        }
    }

    /// <summary>
    /// Le texte d'une valeur dont on connaît le type : un <c>float</c> s'écrit avec ses propres chiffres les plus courts (<c>1.1</c>, pas <c>1.100000023841858</c>),
    /// aussi dans un tableau, un tuple, un dictionnaire, un mold ou un nullable. Sans flottant à écrire, c'est <see cref="Text"/>.
    /// </summary>
    public static string TypedText(object? value, IR.Types.IrType type, bool quoted)
    {
        switch (type)
        {
            case IR.Types.PrimitiveType { Kind: IR.Types.PrimitiveKind.Float } when value is double number:
                return Values.FloatText(number, single: true);
            case IR.Types.NullableType nullable:
                return value is null ? "null" : TypedText(value, nullable.Inner, quoted);
            case IR.Types.IngotType ingot:
                return TypedText(value, ingot.Base, quoted);
            case IR.Types.ArrayType array when value is List<object?> list:
                return "[" + string.Join(", ", list.Select(i => TypedText(i, array.Element, true))) + "]";
            case IR.Types.TupleType tuple when value is RglTuple items:
                return "(" + string.Join(", ", items.Items.Select((i, k) => TypedText(i, tuple.Elements[k], true))) + ")";
            case IR.Types.DictionaryType dictionary when value is SortedDictionary<object, object?> entries:
                return entries.Count == 0 ? "[:]" : "[" + string.Join(", ", entries.Select(e => Text(e.Key, true) + ": " + TypedText(e.Value, dictionary.Value, true))) + "]";
            case IR.Types.MoldType { Symbol.IsError: false } moldType when value is RglMold mold:
                return "{" + string.Join(", ", moldType.Symbol.Fields.Select(f => f.Name + ": " + TypedText(mold.Fields[f.Name], f.Type, true))) + "}";
            default:
                return Text(value, quoted);
        }
    }

    /// <summary>Le nombre de caractères Unicode d'un texte (pas d'unités UTF-16).</summary>
    public static int Length(string text)
    {
        var count = 0;
        foreach (var _ in text.EnumerateRunes()) count++;
        return count;
    }

    /// <summary>Le caractère de rang <paramref name="index"/> d'un texte, en caractères Unicode.</summary>
    public static string Character(string text, int index)
    {
        var rank = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (rank++ == index) return rune.ToString();
        }
        throw new ArgumentOutOfRangeException(nameof(index));
    }
}
