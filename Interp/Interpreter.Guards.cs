using Rgl.IR.Expressions;
using Rgl.IR.Gears;
using Rgl.IR.Symbols;
using Rgl.IR.Types;
using Rgl.Text;

namespace Rgl.Interp;

/// <summary>Ce que rend un guard : sa valeur, ou l'erreur qui l'a fait échouer ; <paramref name="Finished"/> dit qu'il s'est terminé par <c>done</c> (ce qui arrête une boucle <c>*</c>).</summary>
/// <param name="Failed">Vrai si le guard a échoué.</param>
/// <param name="Value">La valeur rendue ; <see langword="null"/> après un échec.</param>
/// <param name="Error">L'erreur, du type <see cref="GearSymbol.Errors"/> du guard ; <see langword="null"/> sans échec.</param>
/// <param name="Finished">Vrai si le guard a fini par <c>done</c>.</param>
internal sealed record RglGuarded(bool Failed, object? Value, object? Error, bool Finished);

/// <summary>L'échec d'un guard en cours d'exécution : <c>fail</c>, ou une opération qui échoue dans un guard (index, cast, division…) au lieu d'arrêter le programme.</summary>
/// <param name="error">La valeur d'erreur.</param>
internal sealed class GuardFailureException(object? error) : Exception("échec de guard")
{
    /// <summary>La valeur d'erreur.</summary>
    public object? Error { get; } = error;
}

internal sealed partial class Interpreter
{
    /// <summary>Vrai tant que le corps d'un guard (ou d'un train appelable) s'exécute : ce qui arrêterait le programme fait alors échouer le guard.</summary>
    private bool _inGuard;

    /// <summary>Vrai quand le guard en cours a exécuté <c>done</c>.</summary>
    private bool _finished;

    /// <summary>
    /// Ce qui arrête le programme, ou fait échouer le guard qui l'exécute avec un <c>Exception</c> (ou un <c>CastError</c> pour un cast) : le C++ généré
    /// fait de même, selon qu'une opération est dans un guard ou non.
    /// </summary>
    private Exception _Fail(string message, SourceSpan span, bool cast = false, string? guardMessage = null)
    {
        if (!_inGuard) return new ProgramStopException(message, span);
        return new GuardFailureException(_MakeError(cast ? _program.CastError : _program.Exception, guardMessage ?? message, span));
    }

    /// <summary>Une valeur d'erreur : message et position, puis les champs en plus (valeurs vides si non donnés).</summary>
    private RglMold _MakeError(MoldSymbol mold, string message, SourceSpan span, params object?[] more)
    {
        var error = new RglMold(mold);
        var values = new List<object?> { message, _Position(span) };
        values.AddRange(more);
        for (var i = 0; i < mold.Fields.Count; i++)
            error.Fields[mold.Fields[i].Name] = i < values.Count ? values[i] : _Zero(mold.Fields[i].Type);
        return error;
    }

    private static string _Position(SourceSpan span) => $"{Path.GetFileName(span.Source.Path)}:{span.Source.OriginalLine(span.StartPosition.Line)}:{span.StartPosition.Column}";

    /// <summary>La valeur vide d'un type : zéro, faux, texte vide, tableau vide, mold dont tous les champs sont vides.</summary>
    private object? _Zero(IrType type) => type switch
    {
        PrimitiveType { IsInteger: true } => (Int128)0,
        PrimitiveType { Kind: PrimitiveKind.Float or PrimitiveKind.Double } => 0.0,
        PrimitiveType { Kind: PrimitiveKind.Bool } => false,
        PrimitiveType { Kind: PrimitiveKind.String or PrimitiveKind.MString } => "",
        ArrayType => new List<object?>(),
        DictionaryType => Composite.NewDictionary(),
        MoldType mold => _MakeZeroMold(mold.Symbol),
        _ => null,
    };

    private RglMold _MakeZeroMold(MoldSymbol mold)
    {
        var value = new RglMold(mold);
        foreach (var field in mold.Fields) value.Fields[field.Name] = _Zero(field.Type);
        return value;
    }

    /// <summary>Une erreur envoyée par <c>fail</c> : copiée, avec le champ <c>where</c> réglé sur la position du <c>fail</c>.</summary>
    private object? _Failure(object? error, SourceSpan span)
    {
        var copy = Composite.Clone(error);
        if (_Unwrap(copy) is RglMold mold && mold.Mold.Fields.Any(f => f.Name == "where")) mold.Fields["where"] = _Position(span);
        return copy;
    }

    /// <summary>L'erreur sans son enveloppe d'union : la valeur de mold elle-même.</summary>
    private static object? _Unwrap(object? error) => error is RglUnion union ? union.Value : error;

    /// <summary>Une erreur rangée dans le type d'erreurs d'un guard : dans son union si c'en est une.</summary>
    private static object? _Wrap(object? error, IrType? errors)
    {
        var bare = _Unwrap(error);
        if (errors is not UnionType union || bare is not RglMold mold) return bare;
        var index = union.Members.ToList().FindIndex(m => m is MoldType type && type.Symbol == mold.Mold);
        return index < 0 ? bare : new RglUnion(union, index, bare);
    }

    /// <summary>
    /// L'appel d'un guard, ou d'un train qui peut échouer : un <see cref="RglGuarded"/>. Les corps s'exécutent dans <see cref="_RunGear"/> ;
    /// l'échec (par <c>fail</c> ou par une opération qui échoue) est attrapé ici et devient l'erreur rendue.
    /// </summary>
    private object? _GuardBody(GearSymbol symbol, IrGear gear)
    {
        try
        {
            var flow = _ExecuteBlock(gear.Body);
            if (flow.Kind == FlowKind.Return) return new RglGuarded(false, flow.Value, null, _finished);
            if (gear.ImplicitDone && symbol.Parameters.Count > 0)
                return new RglGuarded(false, _frame.Slots[symbol.Parameters[0]], null, true);
            return new RglGuarded(false, null, null, false);
        }
        catch (GuardFailureException failure)
        {
            return new RglGuarded(true, null, _Wrap(failure.Error, symbol.Errors), false);
        }
    }
}
