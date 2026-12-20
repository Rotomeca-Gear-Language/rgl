using Rgl.IR.Expressions;
using Rgl.IR.Symbols;
using Rgl.IR.Types;

namespace Rgl.Interp;

internal sealed partial class Interpreter
{
    /// <summary>Une valeur de type fonction : une lambda avec les variables qu'elle a capturées, ou un gear.</summary>
    private sealed record RglFunction(IrLambda? Lambda, Frame? Captured, GearSymbol? Gear);

    private object? _element;
    private int _elementIndex;
    private object? _accumulator;
    private bool _stopFold;

    /// <summary>La valeur finale du paramètre mut qui a reçu l'élément d'un parcours modifiant : elle remplace l'élément dans le tableau.</summary>
    private object? _mutOut = _Unset;

    /// <summary>
    /// Une lambda devenue valeur : elle capture par copie les variables visibles à cet endroit, qu'elle ne peut que lire ;
    /// ce qui change ensuite dans la fonction qui l'a écrite ne la touche pas.
    /// </summary>
    private RglFunction _MakeLambda(IrLambda lambda)
    {
        var captured = new Frame();
        var chain = new List<Frame>();
        for (var frame = _frame; frame is not null; frame = frame.Parent) chain.Add(frame);
        for (var i = chain.Count - 1; i >= 0; i--)
            foreach (var (symbol, value) in chain[i].Slots) captured.Slots[symbol] = Composite.Clone(value);
        return new RglFunction(lambda, captured, null);
    }

    /// <summary>
    /// L'appel d'une fonction. Une lambda écrite à l'endroit de l'appel (étape de parcours, <c>v |&gt; (x) =&gt; …</c>) s'exécute sur place, dans le frame
    /// courant : elle voit les variables elles-mêmes, pas des copies. Une fonction passée comme valeur utilise ce qu'elle a capturé ou son gear.
    /// </summary>
    private object? _Invoke(IrInvoke invoke)
    {
        var parameters = (invoke.Target as IrLambda)?.Parameters;
        var arguments = invoke.Arguments.Select((a, i) => parameters is not null && parameters[i].IsMutable ? _Evaluate(a) : _Stored(a)).ToArray();
        if (invoke.Target is IrLambda inline) return _CallLambda(inline, _frame, arguments);

        var function = (RglFunction)_Evaluate(invoke.Target)!;
        return function.Gear is { } gear
            ? _RunGear(gear, arguments, null, invoke.Span)
            : _CallLambda(function.Lambda!, function.Captured, arguments);
    }

    private object? _CallLambda(IrLambda lambda, Frame? parent, object?[] arguments)
    {
        return _RunBody(_overflow, parent, false, () =>
        {
            for (var i = 0; i < arguments.Length; i++) _frame.Slots[lambda.Parameters[i]] = arguments[i];
            var flow = _ExecuteBlock(lambda.Body);
            if (lambda.Parameters.Count > 0 && lambda.Parameters[0].IsMutable) _mutOut = _frame.Slots[lambda.Parameters[0]];
            return flow.Kind == FlowKind.Return ? flow.Value : null;
        }, "lambda");
    }

    /// <summary>
    /// Un parcours <c>||&gt;</c> : chaque élément traverse les étapes, la dernière rend l'élément du tableau résultat ; avec une accumulation <c>|+&gt;</c>,
    /// chaque élément est plié dans l'accumulateur, qui est le résultat. Un <c>done valeur</c> dans l'étape d'accumulation arrête à cet élément.
    /// </summary>
    private object? _Each(IrEach each)
    {
        var source = (List<object?>)_Evaluate(each.Source)!;
        var savedElement = _element;
        var savedIndex = _elementIndex;
        var savedAccumulator = _accumulator;
        try
        {
            var results = new List<object?>();
            var accumulator = each.Fold is { } fold ? _Stored(fold.Seed) : null;
            var producesElements = each.Stages.Count == 0 || each.Stages[^1].Output is not null;

            for (var i = 0; i < source.Count; i++)
            {
                var current = source[i];
                var dropped = false;
                foreach (var stage in each.Stages)
                {
                    _element = current;
                    _elementIndex = i;
                    if (stage.Guard is not { } guard)
                    {
                        _mutOut = _Unset;
                        current = _Evaluate(stage.Apply);
                        // Une étape qui modifie sur place : l'élément de la source est celui que l'étape a laissé.
                        if (stage.Modifies && !ReferenceEquals(_mutOut, _Unset)) source[i] = _mutOut;
                        continue;
                    }

                    var outcome = (RglGuarded)_Call((IrCall)stage.Apply, raw: true)!;
                    if (outcome.Failed)
                    {
                        // |!|> : l'échec finit le chemin ; ||> : l'élément est abandonné, après son rail s'il en a un.
                        if (stage.IsStrict) _EndPathOnFailure(stage.Rail, outcome.Error);
                        if (stage.Rail is { } rail && _RunPath(rail, outcome.Error, _pathCallable, perElement: true) is var result && !ReferenceEquals(result, _ContinueElement))
                            throw new PathEndException(result);
                        dropped = true;
                        break;
                    }
                    if (guard.ReturnType is not PrimitiveType { Kind: PrimitiveKind.Void }) current = outcome.Value;
                }
                if (dropped) continue;

                if (each.Fold is { } folded)
                {
                    _element = current;
                    _elementIndex = i;
                    _accumulator = accumulator;
                    if (folded.Guard is not null)
                    {
                        var outcome = (RglGuarded)_Call((IrCall)folded.Apply, raw: true)!;
                        if (outcome.Failed) _EndPathOnFailure(folded.Rail, outcome.Error);
                        accumulator = outcome.Value;
                        if (outcome.Finished) break;
                        continue;
                    }
                    accumulator = _Evaluate(folded.Apply);
                    if (_stopFold)
                    {
                        _stopFold = false;
                        break;
                    }
                }
                else if (producesElements)
                {
                    results.Add(Composite.Clone(current));
                }
            }

            return each.Fold is not null ? accumulator : producesElements ? results : null;
        }
        finally
        {
            _element = savedElement;
            _elementIndex = savedIndex;
            _accumulator = savedAccumulator;
        }
    }
}
