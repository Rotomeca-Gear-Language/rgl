using Rgl.IR.Expressions;
using Rgl.IR.Statements;
using Rgl.IR.Symbols;
using Rgl.IR.Train;
using Rgl.IR.Types;
using Rgl.Text;

namespace Rgl.Interp;

/// <summary>Un chemin de train qui se termine depuis une expression (échec d'un <c>|!|&gt;</c>, rail d'une étape de parcours) : son résultat est celui du chemin.</summary>
/// <param name="result">Le code de sortie, ou la valeur du train.</param>
internal sealed class PathEndException(object? result) : Exception("fin de chemin")
{
    /// <summary>Le code de sortie, ou la valeur du train.</summary>
    public object? Result { get; } = result;
}

/// <summary><c>^N</c> : retour à un point de reprise avec une nouvelle valeur.</summary>
/// <param name="target">Le point visé.</param>
/// <param name="value">La valeur qui y remplace celle qui était rangée.</param>
internal sealed class ResumeException(CheckpointSymbol target, object? value) : Exception("reprise")
{
    /// <summary>Le point visé.</summary>
    public CheckpointSymbol Target { get; } = target;

    /// <summary>La valeur apportée.</summary>
    public object? Value { get; } = value;
}

internal sealed partial class Interpreter
{
    /// <summary>Ce que rend un chemin de rail d'élément qui finit normalement : l'élément est abandonné et le parcours continue.</summary>
    private static readonly object _ContinueElement = new();

    private static readonly object _Unset = new();

    /// <summary>La valeur qui entre dans l'étape en cours, lue par <see cref="IrStepInput"/>.</summary>
    private object? _stepInput;

    /// <summary>Vrai tant que le chemin en cours est celui d'un train appelable (il rend une valeur) ; faux pour le train d'entrée (il rend un code).</summary>
    private bool _pathCallable;

    private readonly Dictionary<(CheckpointSymbol, uint), uint> _resumeCounters = [];

    /// <summary>
    /// Un chemin de train. Dans le train d'entrée (<paramref name="callable"/> faux) il rend le code de sortie (un <see cref="Int128"/>) ; dans un train
    /// appelable il rend la valeur du train, ou lève l'échec. Une étape qui échoue lance son rail (qui finit le chemin) ; sans rail, le train échoue.
    /// Pour un rail d'élément (<paramref name="perElement"/>), <c>done</c> et un emit <c>void</c> rendent <see cref="_ContinueElement"/>.
    /// </summary>
    private object? _RunPath(IrPath path, object? start, bool callable, bool perElement = false)
    {
        var savedCallable = _pathCallable;
        _pathCallable = callable;
        try
        {
            return _RunSteps(path, start, callable, perElement);
        }
        finally
        {
            _pathCallable = savedCallable;
        }
    }

    private object? _RunSteps(IrPath path, object? start, bool callable, bool perElement)
    {
        var checkpoints = new Dictionary<CheckpointSymbol, int>();
        var inputs = new List<object?>();
        var resumed = _Unset;
        var value = start;

        for (var i = 0; i < path.Steps.Count;)
        {
            var step = path.Steps[i];
            if (_debugger is not null) _Check(step.Value.Span);
            if (inputs.Count == i) inputs.Add(value);
            value = inputs[i];

            try
            {
                var previous = _pipeline;
                _pipeline = value;
                object? outcome;
                try { outcome = _RunStep(step, i, checkpoints, ref resumed); }
                finally { _pipeline = previous; }

                if (outcome is RglGuarded guarded)
                {
                    if (guarded.Failed)
                    {
                        var error = _Wrap(guarded.Error, step.Errors);
                        if (step.Rail is { } rail) return _RunPath(rail, error, callable, perElement);
                        if (callable) throw new GuardFailureException(error);
                        return (Int128)1;
                    }
                    value = guarded.Value;
                }
                else
                {
                    value = outcome;
                }
                i++;
                if (inputs.Count == i) inputs.Add(value); else inputs[i] = value;
            }
            catch (PathEndException end)
            {
                return end.Result;
            }
            catch (ResumeException resume) when (checkpoints.ContainsKey(resume.Target))
            {
                i = checkpoints[resume.Target];
                resumed = resume.Value;
                inputs.RemoveRange(i + 1, inputs.Count - i - 1);
            }
        }

        if (_debugger is not null) _Check(path.End.Span);
        var saved = _pipeline;
        _pipeline = value;
        try
        {
            return _Terminate(path, value, callable, perElement, checkpoints);
        }
        finally
        {
            _pipeline = saved;
        }
    }

    /// <summary>Une étape : sa valeur d'entrée rangée (et le point de reprise posé devant elle), puis l'appel, une fois ou en boucle.</summary>
    private object? _RunStep(IrStep step, int index, Dictionary<CheckpointSymbol, int> checkpoints, ref object? resumed)
    {
        if (step.Entry is not { } entry)
            return step.Value is IrCall { Gear.Kind: GearKind.Guard } guard ? _Call(guard, raw: true) : _Evaluate(step.Value);

        object? input;
        if (!ReferenceEquals(resumed, _Unset))
        {
            input = resumed;
            resumed = _Unset;
        }
        else
        {
            input = _Stored(entry.Value);
            if (entry.Checkpoint is { } checkpoint)
            {
                checkpoints[checkpoint] = index;
                foreach (var key in _resumeCounters.Keys.Where(k => k.Item1 == checkpoint).ToList()) _resumeCounters[key] = 0;
            }
        }

        var call = (IrCall)step.Value;
        if (entry.Repeat is { } repeat) return _RunRepeat(step, call, repeat, input);

        var savedInput = _stepInput;
        _stepInput = input;
        try { return call.Gear.Kind == GearKind.Guard ? _Call(call, raw: true) : _Evaluate(call); }
        finally { _stepInput = savedInput; }
    }

    /// <summary>
    /// <c>g*</c> : le guard reçoit à chaque tour la valeur qu'il vient de rendre, jusqu'à un <c>done</c>, un <c>fail</c> ou la limite. Avec <c>&lt;!N&gt;</c> la limite
    /// atteinte fait échouer l'étape avec une <c>LoopError</c> ; avec <c>&lt;N&gt;</c> la dernière valeur passe à la suite.
    /// </summary>
    private RglGuarded _RunRepeat(IrStep step, IrCall call, IrRepeat repeat, object? input)
    {
        var limit = repeat.Limit?.Count ?? 0u;
        var savedInput = _stepInput;
        try
        {
            _stepInput = input;
            var result = (RglGuarded)_Call(call, raw: true)!;
            for (var turns = 1u; !result.Failed && !result.Finished; turns++)
            {
                if (limit != 0 && turns == limit)
                {
                    if (repeat.Limit!.FailsWhenReached)
                    {
                        var message = limit == 1 ? "1 tour dépassé" : $"{limit} tours dépassés";
                        return new RglGuarded(true, null, _Wrap(_MakeError(_program.LoopError, message, repeat.Span), step.Errors), false);
                    }
                    return result;
                }
                _stepInput = result.Value;
                result = (RglGuarded)_Call(call, raw: true)!;
            }
            return result;
        }
        finally
        {
            _stepInput = savedInput;
        }
    }

    private object? _Terminate(IrPath path, object? value, bool callable, bool perElement, Dictionary<CheckpointSymbol, int> checkpoints)
    {
        switch (path.End)
        {
            case IrDone:
                return perElement ? _ContinueElement : callable ? value : (Int128)0;
            case IrExit exit:
                return _Evaluate(exit.Code);
            case IrFail fail:
                if (callable) throw new GuardFailureException(_Failure(fail.Error is { } error ? _Evaluate(error) : null, fail.Span));
                // Comme le C++ généré : la valeur de l'échec est évaluée pour ses effets (seulement s'il y en a), le train rend 1.
                if (fail.Error is { } failure && IrEffects.HasEffects(failure)) _Evaluate(failure);
                return (Int128)1;
            case IrEmit emit:
                var emitted = _Evaluate(emit.Call);
                if (emitted is RglPromise main && !callable) return _RunMain(main);
                if (perElement && emit.Call.Gear.ReturnType is PrimitiveType { Kind: PrimitiveKind.Void }) return _ContinueElement;
                return callable ? emitted : emitted is Int128 ? emitted : (Int128)0;
            case IrResume resume:
                return _Resume(resume, value, callable, perElement);
            default:
                throw new InterpreterUnsupportedException(path.End.Span, _Describe(path.End));
        }
    }

    /// <summary>
    /// Un emit asynchrone qui termine le train d'entrée : la boucle tourne jusqu'à la fin de sa promesse et de toutes les tâches ; sa valeur est le code de sortie,
    /// et une erreur s'écrit sur la sortie d'erreur avec le code 1.
    /// </summary>
    private object? _RunMain(RglPromise main)
    {
        _RunLoop(() => main.Done && _unfinished == 0);
        switch (main.Outcome)
        {
            case RglResult { IsOk: true, Value: Int128 code }:
                return code;
            case RglResult { IsOk: false, Value: var error }:
                _error.WriteLine("rgl : " + Composite.Text(error, false));
                return (Int128)1;
            default:
                return (Int128)0;
        }
    }

    /// <summary>
    /// <c>^N</c> : retour au point de reprise avec la valeur courante. Une reprise limitée compte ses passages ; la limite atteinte, <c>&lt;N&gt;</c> continue
    /// par sa suite et <c>&lt;!N&gt;</c> fait échouer le train.
    /// </summary>
    private object? _Resume(IrResume resume, object? value, bool callable, bool perElement)
    {
        var carried = _Stored(resume.Value);
        if (resume.Limit is not { } limit) throw new ResumeException(resume.Target, carried);

        var key = (resume.Target, resume.Counter);
        var count = _resumeCounters.GetValueOrDefault(key);
        if (count < limit.Count)
        {
            _resumeCounters[key] = count + 1;
            throw new ResumeException(resume.Target, carried);
        }
        if (resume.Fallback is { } fallback) return _RunPath(fallback, value, callable, perElement);

        // <!N> : la limite atteinte fait échouer le train.
        if (!callable) return (Int128)1;
        var message = limit.Count == 1 ? "1 reprise dépassée" : $"{limit.Count} reprises dépassées";
        throw new GuardFailureException(_MakeError(_program.LoopError, message, resume.Span));
    }

    /// <summary>
    /// L'échec d'une étape de parcours qui ne se contente pas d'abandonner l'élément (<c>|!|&gt;</c>, accumulation) : son rail finit le chemin, sinon le guard
    /// qui l'exécute échoue, sinon le train d'entrée rend 1.
    /// </summary>
    private void _EndPathOnFailure(IrPath? rail, object? error)
    {
        if (rail is not null) throw new PathEndException(_RunPath(rail, error, _pathCallable));
        if (_inGuard) throw new GuardFailureException(error);
        throw new PathEndException((Int128)1);
    }
}
