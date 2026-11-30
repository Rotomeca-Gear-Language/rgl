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
        var arguments = invoke.Arguments.Select(_Stored).ToArray();
        if (invoke.Target is IrLambda inline) return _CallLambda(inline, _frame, arguments);

        var function = (RglFunction)_Evaluate(invoke.Target)!;
        return function.Gear is { } gear
            ? _RunGear(gear, arguments, null, invoke.Span)
            : _CallLambda(function.Lambda!, function.Captured, arguments);
    }

    private object? _CallLambda(IrLambda lambda, Frame? parent, object?[] arguments)
    {
        if (lambda.Parameters.Any(p => p.IsMutable))
            throw new InterpreterUnsupportedException(lambda.Span, "une lambda à paramètre mut");

        return _RunBody(_overflow, parent, false, () =>
        {
            for (var i = 0; i < arguments.Length; i++) _frame.Slots[lambda.Parameters[i]] = arguments[i];
            var flow = _ExecuteBlock(lambda.Body);
            return flow.Kind == FlowKind.Return ? flow.Value : null;
        });
    }

    /// <summary>
    /// Un parcours <c>||&gt;</c> : chaque élément traverse les étapes, la dernière rend l'élément du tableau résultat ; avec une accumulation <c>|+&gt;</c>,
    /// chaque élément est plié dans l'accumulateur, qui est le résultat. Un <c>done valeur</c> dans l'étape d'accumulation arrête à cet élément.
    /// </summary>
    private object? _Each(IrEach each)
    {
        if (each.Modifies || each.Stages.Any(s => s.Guard is not null || s.Rail is not null || s.Modifies) || each.Fold is { Guard: not null } or { Rail: not null })
            throw new InterpreterUnsupportedException(each.Span, "un parcours avec guard, rail ou modification sur place");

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
                foreach (var stage in each.Stages)
                {
                    _element = current;
                    _elementIndex = i;
                    current = _Evaluate(stage.Apply);
                }

                if (each.Fold is { } folded)
                {
                    _element = current;
                    _elementIndex = i;
                    _accumulator = accumulator;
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
