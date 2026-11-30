using Rgl.IR.Expressions;
using Rgl.IR.Statements;
using Rgl.IR.Symbols;
using Rgl.IR.Types;
using Rgl.Text;

namespace Rgl.Interp;

internal sealed partial class Interpreter
{
    /// <summary>Les valeurs « évaluées d'abord » des valeurs de mold en cours de construction, la plus récente en dernier (voir <see cref="IrPart"/>).</summary>
    private readonly List<Dictionary<IrExpression, object?>> _partScopes = [];

    /// <summary>La valeur que lit <see cref="IrTargetValue"/> : celle de la cible d'une affectation composée.</summary>
    private object? _targetValue;

    /// <summary>Vrai si l'expression désigne un emplacement : en ranger la valeur ailleurs la copie.</summary>
    private static bool _IsPlace(IrExpression expression) => expression switch
    {
        IrVariableReference or IrParameterReference or IrMemberAccess or IrIndex or IrTupleItem => true,
        IrNonNull nonNull => _IsPlace(nonNull.Value),
        IrRetype retype => _IsPlace(retype.Value),
        _ => false,
    };

    /// <summary>La valeur de <paramref name="expression"/> prête à être rangée : copiée si elle vient d'un emplacement.</summary>
    private object? _Stored(IrExpression expression)
    {
        var value = _Evaluate(expression);
        return _IsPlace(expression) ? Composite.Clone(value) : value;
    }

    private bool _TryEvaluateCollection(IrExpression expression, out object? result)
    {
        result = expression switch
        {
            IrArrayValue array => _Array(array),
            IrRange range => _Range(range),
            IrTupleValue tuple => new RglTuple([.. tuple.Elements.Select(_Stored)]),
            IrDictionaryValue dictionary => _Dictionary(dictionary),
            IrMoldValue mold => _Mold(mold),
            IrPart part => _Part(part),
            IrMemberAccess access => _Field(_Evaluate(access.Target), access.Field.Name, access.Span),
            IrIndex index => _Index(index),
            IrTupleItem item => ((RglTuple)_Evaluate(item.Target)!).Items[item.Position],
            IrLength length => _Evaluate(length.Target) switch
            {
                string text => (Int128)Composite.Length(text),
                List<object?> list => list.Count,
                SortedDictionary<object, object?> dictionary => dictionary.Count,
                _ => throw new InterpreterUnsupportedException(length.Span, "la longueur de ce type"),
            },
            IrContains contains => ((SortedDictionary<object, object?>)_Evaluate(contains.Target)!).ContainsKey(_Evaluate(contains.Key)!),
            IrEnumValue value => new RglEnum(value.Enum.Symbol, value.Index),
            IrArrayConvert convert => _ConvertArray(convert),
            IrPush push => _Push(push),
            IrAdd add => _AddEntry(add),
            IrDictionaryParts parts => _DictionaryParts(parts),
            IrDictionaryPut put => _Put(put),
            IrDictionaryWithout without => _Without(without),
            IrNonNull nonNull => _Evaluate(nonNull.Value),
            IrCoalesce coalesce => _Coalesce(coalesce),
            IrEmptyCoalesce empty => _EmptyCoalesce(empty),
            IrSafeAccess safe => _Evaluate(safe.Target) is { } target ? _Field(target, safe.Field.Name, safe.Span) : null,
            IrTargetValue => _targetValue,
            IrRowCount rows => _RowCount(rows),
            _ => _Missing,
        };
        return !ReferenceEquals(result, _Missing);
    }

    private static readonly object _Missing = new();

    /// <summary>Le nombre de lignes de colonnes : strict, elles doivent avoir la même taille (sinon arrêt) ; sinon la plus courte donne le nombre.</summary>
    private object? _RowCount(IrRowCount rows)
    {
        var sizes = rows.Columns.Select(c => ((List<object?>)_Evaluate(c)!).Count).ToList();
        if (rows.Strict && sizes.Distinct().Count() > 1) throw new ProgramStopException("les colonnes n'ont pas la même taille", rows.Span);
        return (Int128)(sizes.Count == 0 ? 0 : sizes.Min());
    }

    private object? _Array(IrArrayValue array)
    {
        var list = new List<object?>();
        foreach (var part in array.Parts)
        {
            if (part.IsSpread) list.AddRange(((List<object?>)_Evaluate(part.Value)!).Select(Composite.Clone));
            else list.Add(_Stored(part.Value));
        }
        return list;
    }

    private object? _Range(IrRange range)
    {
        var start = (Int128)_Evaluate(range.Start)!;
        var end = (Int128)_Evaluate(range.End)!;
        var step = (Int128)_Evaluate(range.Step)!;
        if (step == 0) throw new ProgramStopException("pas d'intervalle nul", range.Span);

        var list = new List<object?>();
        for (var value = start; step > 0 ? (range.IsExclusive ? value < end : value <= end) : (range.IsExclusive ? value > end : value >= end); value += step)
            list.Add(value);
        return list;
    }

    private object? _Dictionary(IrDictionaryValue dictionary)
    {
        var result = Composite.NewDictionary();
        foreach (var (key, value) in dictionary.Entries)
            result[_Evaluate(key)!] = _Stored(value);
        return result;
    }

    private object? _Mold(IrMoldValue mold)
    {
        var scope = new Dictionary<IrExpression, object?>(ReferenceEqualityComparer.Instance);
        _partScopes.Add(scope);
        try
        {
            foreach (var part in mold.Parts) scope[part] = _Evaluate(part);
            var value = new RglMold(mold.Mold.Symbol);
            for (var i = 0; i < mold.Mold.Symbol.Fields.Count; i++)
                value.Fields[mold.Mold.Symbol.Fields[i].Name] = _Stored(mold.Fields[i]);
            return value;
        }
        finally
        {
            _partScopes.RemoveAt(_partScopes.Count - 1);
        }
    }

    private object? _Part(IrPart part)
    {
        for (var i = _partScopes.Count - 1; i >= 0; i--)
            if (_partScopes[i].TryGetValue(part.Value, out var value)) return value;
        throw new InterpreterUnsupportedException(part.Span, "une valeur de mold dont la partie n'est pas évaluée");
    }

    private object? _Field(object? target, string name, SourceSpan span) =>
        target is RglMold mold && mold.Fields.TryGetValue(name, out var value)
            ? value
            : throw new ProgramStopException($"champ « {name} » absent", span);

    /// <summary><c>??</c> : la valeur de gauche si elle n'est pas null (ou si c'est un résultat ok), sinon celle de droite.</summary>
    private object? _Coalesce(IrCoalesce coalesce)
    {
        var left = _Evaluate(coalesce.Left);
        return left switch
        {
            RglResult { IsOk: true } ok => ok.Value,
            RglResult => _Evaluate(coalesce.Right),
            null => _Evaluate(coalesce.Right),
            _ => left,
        };
    }

    private object? _EmptyCoalesce(IrEmptyCoalesce empty)
    {
        var left = _Evaluate(empty.Left);
        var isEmpty = left switch
        {
            null => true,
            string text => text.Length == 0,
            List<object?> list => list.Count == 0,
            _ => false,
        };
        return isEmpty ? _Evaluate(empty.Right) : left;
    }

    /// <summary>Un index entier ramené dans le tableau : négatif, il compte depuis la fin.</summary>
    private static bool _Resolve(Int128 index, int count, out int resolved)
    {
        var position = index < 0 ? index + count : index;
        resolved = (int)Int128.Clamp(position, -1, count);
        return position >= 0 && position < count;
    }

    private object? _Index(IrIndex index)
    {
        var target = _Evaluate(index.Target);
        var key = _Evaluate(index.Index)!;
        switch (target)
        {
            case List<object?> list:
                if (!_Resolve((Int128)key, list.Count, out var at)) throw _Fail($"index {key} hors limites pour un tableau de {list.Count} élément(s)", index.Span, guardMessage: "index hors limites");
                return list[at];
            case string text:
                if (!_Resolve((Int128)key, Composite.Length(text), out var rank)) throw _Fail($"index {key} hors limites pour un tableau de {Composite.Length(text)} élément(s)", index.Span, guardMessage: "index hors limites");
                return Composite.Character(text, rank);
            case SortedDictionary<object, object?> dictionary:
                return dictionary.TryGetValue(key, out var value) ? value : throw _Fail("clé absente du dictionnaire", index.Span);
            default:
                throw new InterpreterUnsupportedException(index.Span, "l'accès par index à ce type");
        }
    }

    private object? _ConvertArray(IrArrayConvert convert)
    {
        var list = (List<object?>)_Evaluate(convert.Value)!;
        if (convert.Mode == ArrayConversion.Safe || convert.Target.Fits((ulong)list.Count)) return list;
        if (convert.Mode == ArrayConversion.Optional) return null;
        throw _Fail(_ArraySizeMessage(convert.Target, list.Count), convert.Span, cast: true, guardMessage: $"la taille du tableau ne convient pas à {convert.Target}");
    }

    private static string _ArraySizeMessage(ArrayType target, int count) => target.Kind switch
    {
        ArrayKind.Fixed => $"tableau de taille différente d'un tableau [T;N] ({count} élément(s))",
        ArrayKind.NonEmpty => "tableau vide là où un tableau [T+] est attendu (0 élément(s))",
        _ => $"tableau hors des bornes d'un tableau borné ({count} élément(s))",
    };

    private object? _Push(IrPush push)
    {
        var list = (List<object?>)_Evaluate(push.Target)!;
        if (push.Target.Type is ArrayType { Maximum: { } max } && (uint)list.Count >= max)
            throw _Fail($"ajout dans un tableau borné déjà plein ({list.Count} élément(s))", push.Span, guardMessage: "ajout dans un tableau borné déjà plein");
        list.Add(_Stored(push.Value));
        return null;
    }

    private object? _AddEntry(IrAdd add)
    {
        var dictionary = (SortedDictionary<object, object?>)_Evaluate(add.Target)!;
        var key = _Evaluate(add.Key)!;
        if (!dictionary.TryAdd(key, _Stored(add.Value)))
            throw _Fail("clé déjà présente dans le dictionnaire", add.Span);
        return null;
    }

    private object? _DictionaryParts(IrDictionaryParts parts)
    {
        var dictionary = (SortedDictionary<object, object?>)_Evaluate(parts.Target)!;
        return (parts.Values ? dictionary.Values.Select(Composite.Clone) : dictionary.Keys.Cast<object?>()).ToList();
    }

    private object? _Put(IrDictionaryPut put)
    {
        var copy = (SortedDictionary<object, object?>)Composite.Clone(_Evaluate(put.Target))!;
        copy[_Evaluate(put.Key)!] = _Stored(put.Value);
        return copy;
    }

    private object? _Without(IrDictionaryWithout without)
    {
        var copy = (SortedDictionary<object, object?>)Composite.Clone(_Evaluate(without.Target))!;
        copy.Remove(_Evaluate(without.Key)!);
        return copy;
    }

    /// <summary>
    /// <c>a[i] &lt;- v</c>, <c>p.x &lt;- v</c>, <c>t.Item1 &lt;- v</c> : le conteneur est lu (sans copie : c'est celui de la variable) puis modifié en place.
    /// Une affectation composée relit l'ancienne valeur par <see cref="IrTargetValue"/>.
    /// </summary>
    private void _AssignContent(IrContentAssignment assignment)
    {
        var previous = _targetValue;
        _targetValue = assignment.Value is not IrTargetValue && _UsesTargetValue(assignment.Value) ? _Evaluate(assignment.Target) : null;
        var value = _Stored(assignment.Value);
        _targetValue = previous;

        switch (assignment.Target)
        {
            case IrMemberAccess access:
                ((RglMold)_Evaluate(access.Target)!).Fields[access.Field.Name] = value;
                break;
            case IrIndex index:
            {
                var key = _Evaluate(index.Index)!;
                switch (_Evaluate(index.Target))
                {
                    case List<object?> list:
                        if (!_Resolve((Int128)key, list.Count, out var at)) throw _Fail($"index {key} hors limites pour un tableau de {list.Count} élément(s)", index.Span, guardMessage: "index hors limites");
                        list[at] = value;
                        break;
                    case SortedDictionary<object, object?> dictionary:
                        if (!dictionary.ContainsKey(key)) throw _Fail("clé absente du dictionnaire", index.Span);
                        dictionary[key] = value;
                        break;
                }
                break;
            }
            case IrTupleItem item:
                ((RglTuple)_Evaluate(item.Target)!).Items[item.Position] = value;
                break;
            case IrParameterReference parameter:
                (_Find(parameter.Parameter) ?? _frame).Slots[parameter.Parameter] = value;
                break;
            default:
                throw new InterpreterUnsupportedException(assignment.Span, "cette cible d'affectation");
        }
    }

    private static bool _UsesTargetValue(IrExpression expression) =>
        expression is IrTargetValue || IrEffects.Children(expression).Any(_UsesTargetValue);
}
