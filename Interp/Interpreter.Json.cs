using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Rgl.IR.Expressions;
using Rgl.IR.Statements;
using Rgl.IR.Symbols;
using Rgl.IR.Types;
using Rgl.Text;

namespace Rgl.Interp;

/// <summary>Un JSON qui ne convient pas au type attendu : le chemin de la valeur fautive et ce qui n'allait pas.</summary>
/// <param name="Path">Le chemin de la valeur (<c>$.niveaux[1].x</c>).</param>
/// <param name="Reason">Ce qui n'allait pas.</param>
internal sealed class JsonMismatchException(string Path, string Reason) : Exception(Path + " : " + Reason)
{
    /// <summary>Le chemin de la valeur fautive.</summary>
    public string JsonPath { get; } = Path;

    /// <summary>Ce qui n'allait pas.</summary>
    public string Reason { get; } = Reason;
}

internal sealed partial class Interpreter
{
    private static readonly JsonSerializerOptions _jsonStrings = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private SourceSpan _jsonSpan;

    private bool _TryEvaluateJson(IrExpression expression, out object? result)
    {
        result = expression switch
        {
            IrReadJson read => _ReadJson(read),
            IrParseJson parse => _ParseJson(parse),
            IrToJson to => _ToJsonResult(to),
            _ => _Missing,
        };
        return !ReferenceEquals(result, _Missing);
    }

    /// <summary>Le <c>ParseError</c> d'un JSON refusé : message, position, code 400 et chemin de la valeur.</summary>
    private GuardFailureException _ParseFailure(string message, string input, SourceSpan span)
    {
        var error = _MakeError(_program.ParseError, message, span);
        if (error.Fields.ContainsKey("code")) error.Fields["code"] = (Int128)400;
        if (error.Fields.ContainsKey("input")) error.Fields["input"] = input;
        return new GuardFailureException(error);
    }

    private object? _ReadJson(IrReadJson read)
    {
        var path = (string)_Evaluate(read.Path)!;
        string text;
        try
        {
            text = _strictUtf8.GetString(File.ReadAllBytes(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            throw _IoFailure(_IoMessage(e), path, read.Span);
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return _FromJson(document.RootElement, read.Type, "$", read.Span);
        }
        catch (JsonException e)
        {
            throw _ParseFailure(_InvalidJson(e), "$", read.Span);
        }
        catch (JsonMismatchException e)
        {
            throw _ParseFailure(e.Message, e.JsonPath, read.Span);
        }
    }

    /// <summary><c>parseJson&lt;T&gt;(texte)</c> : <c>ok(valeur)</c>, ou <c>err(ParseError)</c> avec le chemin de la valeur fautive.</summary>
    private object? _ParseJson(IrParseJson parse)
    {
        var text = (string)_Evaluate(parse.Text)!;
        try
        {
            using var document = JsonDocument.Parse(text);
            return new RglResult(true, _FromJson(document.RootElement, parse.Target, "$", parse.Span));
        }
        catch (JsonException e)
        {
            return new RglResult(false, _ParseFailure(_InvalidJson(e), "$", parse.Span).Error);
        }
        catch (JsonMismatchException e)
        {
            return new RglResult(false, _ParseFailure(e.Message, e.JsonPath, parse.Span).Error);
        }
    }

    private object? _ToJsonResult(IrToJson to)
    {
        _jsonSpan = to.Span;
        try
        {
            return new RglResult(true, _JsonText(_Evaluate(to.Value), to.Value.Type, "$"));
        }
        catch (JsonMismatchException e)
        {
            return new RglResult(false, _ParseFailure(e.Message, e.JsonPath, to.Span).Error);
        }
    }

    /// <summary>Écrit le JSON d'une valeur dans un fichier (créé ou remplacé), indenté de deux espaces, avec un retour à la ligne final.</summary>
    private void _WriteJson(IrWriteJson write)
    {
        _jsonSpan = write.Span;
        var value = _Evaluate(write.Value);
        var path = (string)_Evaluate(write.Path)!;
        string text;
        try { text = _JsonText(value, write.Value.Type, "$"); }
        catch (JsonMismatchException e) { throw _ParseFailure(e.Message, e.JsonPath, write.Span); }

        try { File.WriteAllBytes(path, Encoding.UTF8.GetBytes(text + "\n")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw _IoFailure(_IoMessage(e), path, write.Span); }
    }

    /// <summary>Le message d'un JSON mal formé : sa ligne et sa colonne, puis ce que l'analyseur a refusé.</summary>
    private static string _InvalidJson(JsonException e) =>
        e.LineNumber is { } line && e.BytePositionInLine is { } column
            ? $"JSON invalide, ligne {line + 1}, colonne {column + 1} : {e.Message.Split(" Path:")[0].TrimEnd('.')}"
            : "JSON invalide : " + e.Message;

    private static string _KindName(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => "une chaîne",
        JsonValueKind.Number => element.GetRawText().AsSpan().IndexOfAny('.', 'e', 'E') >= 0 ? "un nombre" : "un entier",
        JsonValueKind.True or JsonValueKind.False => "un booléen",
        JsonValueKind.Null => "null",
        JsonValueKind.Array => "un tableau",
        _ => "un objet",
    };

    /// <summary>Un JSON converti en valeur du type attendu ; une valeur qui ne convient pas lève <see cref="JsonMismatchException"/> avec son chemin.</summary>
    private object? _FromJson(JsonElement element, IrType type, string path, SourceSpan span)
    {
        JsonMismatchException Expected(string what) => new(path, $"attendu {what}, reçu {_KindName(element)}");

        switch (type)
        {
            case NullableType nullable:
                return element.ValueKind == JsonValueKind.Null ? null : _FromJson(element, nullable.Inner, path, span);
            case IngotType ingot:
                return _FromJson(element, ingot.Base, path, span);
            case PrimitiveType { Kind: PrimitiveKind.Bool }:
                return element.ValueKind is JsonValueKind.True or JsonValueKind.False ? element.GetBoolean() : throw Expected("un bool");
            case PrimitiveType { Kind: PrimitiveKind.String or PrimitiveKind.MString }:
                return element.ValueKind == JsonValueKind.String ? element.GetString() : throw Expected(type is PrimitiveType { Kind: PrimitiveKind.MString } ? "une mstring" : "une string");
            case PrimitiveType { Kind: PrimitiveKind.Float or PrimitiveKind.Double } real:
                if (element.ValueKind != JsonValueKind.Number) throw Expected(real.ToString());
                return _RoundTo(element.GetDouble(), real);
            case PrimitiveType { IsInteger: true } integer:
            {
                if (element.ValueKind != JsonValueKind.Number) throw Expected(integer.Unbounded.ToString());
                var raw = element.GetRawText();
                if (raw.AsSpan().IndexOfAny('.', 'e', 'E') >= 0 || !Int128.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
                    throw Expected(integer.Unbounded.ToString());
                if (!Values.Fits(number, integer.Kind)) throw new JsonMismatchException(path, $"l'entier ne tient pas dans un {integer}");
                if (integer.Bounds is { } bounds && !_InBounds(bounds, number)) throw new JsonMismatchException(path, $"valeur hors des bornes de {integer}");
                return number;
            }
            case EnumType enumeration:
            {
                if (element.ValueKind != JsonValueKind.String) throw Expected("le nom d'une variante");
                var variant = enumeration.Symbol.Variants.FirstOrDefault(v => v.Name == element.GetString());
                return variant is null
                    ? throw new JsonMismatchException(path, "variante inconnue : attendu " + string.Join(", ", enumeration.Symbol.Variants.Select(v => v.Name)))
                    : new RglEnum(enumeration.Symbol, variant.Index);
            }
            case ArrayType array:
            {
                if (element.ValueKind != JsonValueKind.Array) throw Expected("un tableau");
                var items = element.EnumerateArray().Select((e, i) => _FromJson(e, array.Element, $"{path}[{i}]", span)).ToList();
                return array.Fits((ulong)items.Count) ? items : throw new JsonMismatchException(path, $"le tableau n'a pas une taille permise par {array}");
            }
            case DictionaryType dictionary:
            {
                if (element.ValueKind != JsonValueKind.Object) throw Expected("un objet");
                var result = Composite.NewDictionary();
                foreach (var property in element.EnumerateObject())
                    result[property.Name] = _FromJson(property.Value, dictionary.Value, $"{path}.{property.Name}", span);
                return result;
            }
            case TupleType tuple:
            {
                if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != tuple.Elements.Count) throw Expected($"un tableau de {tuple.Elements.Count} élément(s)");
                return new RglTuple([.. element.EnumerateArray().Select((e, i) => _FromJson(e, tuple.Elements[i], $"{path}[{i}]", span))]);
            }
            case MoldType moldType:
            {
                if (element.ValueKind != JsonValueKind.Object) throw Expected("un objet");
                var mold = new RglMold(moldType.Symbol);
                foreach (var field in moldType.Symbol.Fields)
                {
                    if (element.TryGetProperty(field.Name, out var value)) mold.Fields[field.Name] = _FromJson(value, field.Type, $"{path}.{field.Name}", span);
                    else if (_program.FieldDefaults.TryGetValue(field, out var fallback)) mold.Fields[field.Name] = _Evaluate(fallback);
                    else if (field.Type is NullableType) mold.Fields[field.Name] = null;
                    else throw new JsonMismatchException(path, $"champ « {field.Name} » manquant");
                }
                return mold;
            }
            default:
                throw new InterpreterUnsupportedException(span, $"la lecture d'un JSON de type {type}");
        }
    }

    /// <summary>Le JSON d'une valeur, indenté de deux espaces : un membre ou un élément par ligne, champs dans l'ordre du mold, clés de dictionnaire triées.</summary>
    private string _JsonText(object? value, IrType type, string path, int depth = 0)
    {
        var pad = new string(' ', 2 * (depth + 1));
        var close = new string(' ', 2 * depth);

        string Items(IEnumerable<string> lines, char open, char end)
        {
            var list = lines.ToList();
            return list.Count == 0 ? $"{open}{end}" : $"{open}\n{pad}{string.Join(",\n" + pad, list)}\n{close}{end}";
        }

        switch (type)
        {
            case NullableType nullable:
                return value is null ? "null" : _JsonText(value, nullable.Inner, path, depth);
            case IngotType ingot:
                return _JsonText(value, ingot.Base, path, depth);
            case PrimitiveType { Kind: PrimitiveKind.Bool }:
                return (bool)value! ? "true" : "false";
            case PrimitiveType { Kind: PrimitiveKind.String or PrimitiveKind.MString }:
                return JsonSerializer.Serialize((string)value!, _jsonStrings);
            case PrimitiveType { Kind: PrimitiveKind.Float or PrimitiveKind.Double }:
            {
                var number = (double)value!;
                if (double.IsNaN(number) || double.IsInfinity(number)) throw new JsonMismatchException(path, "NaN et l'infini ne s'écrivent pas en JSON");
                return Values.Text(number);
            }
            case PrimitiveType { IsInteger: true }:
                return ((Int128)value!).ToString(CultureInfo.InvariantCulture);
            case EnumType:
                return JsonSerializer.Serialize(((RglEnum)value!).Name, _jsonStrings);
            case ArrayType array:
                return Items(((List<object?>)value!).Select((e, i) => _JsonText(e, array.Element, $"{path}[{i}]", depth + 1)), '[', ']');
            case TupleType tuple:
                return Items(((RglTuple)value!).Items.Select((e, i) => _JsonText(e, tuple.Elements[i], $"{path}[{i}]", depth + 1)), '[', ']');
            case DictionaryType dictionary:
                return Items(((SortedDictionary<object, object?>)value!).Select(e => JsonSerializer.Serialize((string)e.Key, _jsonStrings) + ": " + _JsonText(e.Value, dictionary.Value, $"{path}.{e.Key}", depth + 1)), '{', '}');
            case MoldType moldType:
            {
                var mold = (RglMold)value!;
                return Items(moldType.Symbol.Fields.Select(f => JsonSerializer.Serialize(f.Name, _jsonStrings) + ": " + _JsonText(mold.Fields[f.Name], f.Type, $"{path}.{f.Name}", depth + 1)), '{', '}');
            }
            default:
                throw new InterpreterUnsupportedException(_jsonSpan, $"l'écriture d'un JSON de type {type}");
        }
    }
}
