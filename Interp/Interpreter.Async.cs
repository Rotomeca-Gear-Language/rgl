using System.Diagnostics;
using Rgl.IR;
using Rgl.IR.Expressions;
using Rgl.IR.Symbols;
using Rgl.IR.Types;
using Rgl.Text;

namespace Rgl.Interp;

/// <summary>L'état d'une promesse ; l'ordre est celui de <c>TaskState</c> dans la std.</summary>
internal enum PromiseState
{
    Ready,
    Running,
    Suspended,
    Completed,
    Cancelled,
}

/// <summary>Une promesse : le résultat futur d'une coroutine, d'un minuteur ou d'un travail.</summary>
internal sealed class RglPromise
{
    /// <summary>Où en est la tâche qui la remplit.</summary>
    public PromiseState State { get; set; } = PromiseState.Running;

    /// <summary>Vrai une fois terminée ou annulée.</summary>
    public bool Done => State is PromiseState.Completed or PromiseState.Cancelled;

    /// <summary>Ce que <c>await</c> rend : un résultat <c>T ! E</c>, ou <c>E?</c> pour une promesse sans valeur.</summary>
    public object? Outcome { get; set; }

    /// <summary>La coroutine qui la remplit ; <see langword="null"/> pour un minuteur ou un travail déjà fait.</summary>
    public Coroutine? Task { get; init; }

    /// <summary>Ce qui reprend quand elle se termine.</summary>
    public List<Action> Waiters { get; } = [];

    /// <summary>Vrai si la promesse n'a pas de valeur (<c>Promise&lt;void ! E&gt;</c>) : son résultat est <c>E?</c>.</summary>
    public bool IsVoid { get; init; }

    /// <summary>Le minuteur qui la remplit, annulé avec elle.</summary>
    public Timer? Timer { get; set; }

    /// <summary>Termine la promesse (une seule fois) et réveille ceux qui l'attendent.</summary>
    public void Complete(object? outcome, PromiseState state = PromiseState.Completed)
    {
        if (Done) return;
        Outcome = outcome;
        State = state;
        foreach (var waiter in Waiters.ToList()) waiter();
        Waiters.Clear();
    }
}

/// <summary>Un minuteur : à son échéance, sa promesse se termine.</summary>
internal sealed class Timer(long deadline, long sequence, RglPromise promise, Func<object?>? work = null)
{
    /// <summary>Le travail (lecture d'un fichier, processus) dont le résultat termine la promesse ; <see langword="null"/> pour un simple <c>sleep</c>.</summary>
    public Func<object?>? Work { get; } = work;

    /// <summary>L'échéance, en ticks de <see cref="Stopwatch"/>.</summary>
    public long Deadline { get; } = deadline;

    /// <summary>L'ordre de demande, qui départage deux échéances égales.</summary>
    public long Sequence { get; } = sequence;

    /// <summary>La promesse à terminer.</summary>
    public RglPromise Promise { get; } = promise;

    /// <summary>Vrai si le minuteur est annulé.</summary>
    public bool Cancelled { get; set; }
}

/// <summary>Une coroutine : un fil qui n'avance que quand la main lui est passée (une seule coroutine s'exécute à la fois).</summary>
internal sealed class Coroutine
{
    /// <summary>Réveille le fil quand c'est son tour.</summary>
    public SemaphoreSlim Wake { get; } = new(0);

    /// <summary>Qui reprend la main quand elle se suspend ou se termine.</summary>
    public Coroutine? ReturnTo { get; set; }

    /// <summary>L'état de l'interpréteur au moment où elle a cédé la main.</summary>
    public object? Saved { get; set; }

    /// <summary>La promesse de la coroutine.</summary>
    public RglPromise? Promise { get; set; }

    /// <summary>Ce qu'elle attend, annulé avec elle.</summary>
    public RglPromise? WaitingOn { get; set; }

    /// <summary>Une annulation est demandée : elle s'arrête à sa prochaine suspension.</summary>
    public bool Cancelling { get; set; }

    /// <summary>Vrai quand elle a fini.</summary>
    public bool Finished { get; set; }
}

/// <summary>Lancée dans une coroutine annulée pour la dérouler jusqu'au bout (les valeurs à cycle de vie se ferment).</summary>
internal sealed class CoroutineCancelledException : Exception
{
}

internal sealed partial class Interpreter
{
    private const int CoroutineStackSize = 16 * 1024 * 1024;

    private readonly Coroutine _root = new();
    private Coroutine? _currentCoroutine;
    private readonly Queue<Coroutine> _ready = new();
    private readonly List<Timer> _timers = [];
    private long _timerSequence;
    private int _unfinished;
    private Exception? _fatal;

    private Coroutine _Current => _currentCoroutine ?? _root;

    /// <summary>L'état de l'interpréteur propre à une coroutine, rangé quand elle cède la main.</summary>
    private sealed record ExecState(Frame Frame, OverflowMode Overflow, object? Pipeline, uint Depth, uint RecursionDepth, bool InGuard, bool Finished, object? Element,
        int ElementIndex, object? Accumulator, bool StopFold, object? MutOut, object? UnionMember, object? TargetValue, object? StepInput, bool PathCallable, GearSymbol? Gear,
        List<Dictionary<IrExpression, object?>> PartScopes, List<DebugFrame> CallStack);

    private ExecState _Capture() => new(_frame, _overflow, _pipeline, _depth, _recursionDepth, _inGuard, _finished, _element, _elementIndex, _accumulator, _stopFold, _mutOut,
        _unionMember, _targetValue, _stepInput, _pathCallable, _gear, _partScopes, _callStack);

    private void _Restore(ExecState state)
    {
        _frame = state.Frame;
        _overflow = state.Overflow;
        _pipeline = state.Pipeline;
        _depth = state.Depth;
        _recursionDepth = state.RecursionDepth;
        _inGuard = state.InGuard;
        _finished = state.Finished;
        _element = state.Element;
        _elementIndex = state.ElementIndex;
        _accumulator = state.Accumulator;
        _stopFold = state.StopFold;
        _mutOut = state.MutOut;
        _unionMember = state.UnionMember;
        _targetValue = state.TargetValue;
        _stepInput = state.StepInput;
        _pathCallable = state.PathCallable;
        _gear = state.Gear;
        _partScopes = state.PartScopes;
        _callStack = state.CallStack;
    }

    private ExecState _FreshState() => new(new Frame(), _program.Overflow, null, 0, 0, false, false, null, 0, null, false, _Unset, null, null, null, false, null, [], []);

    /// <summary>
    /// Passe la main de <paramref name="from"/> à <paramref name="to"/> : l'état de l'interpréteur de l'un est rangé, celui de l'autre rétabli. Sauf pour la
    /// dernière fois d'une coroutine qui se termine, <paramref name="from"/> attend ensuite qu'on la reprenne.
    /// </summary>
    private void _Transfer(Coroutine from, Coroutine to, bool final = false)
    {
        if (!final) from.Saved = _Capture();
        _currentCoroutine = ReferenceEquals(to, _root) ? null : to;
        _Restore((ExecState)to.Saved!);
        to.Wake.Release();
        if (final) return;
        from.Wake.Wait();
        if (_fatal is { } fatal) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(fatal).Throw();
    }

    /// <summary>
    /// L'appel d'un gear asynchrone : une coroutine, et sa promesse. <c>@async</c> et <c>@fire</c> démarrent tout de suite et rendent la main à l'appelant à leur
    /// première suspension ; <c>@task</c> attend son tour dans la file de la boucle.
    /// </summary>
    private object? _Spawn(GearSymbol symbol, object?[] arguments, bool[]? omitted, SourceSpan span, bool startNow)
    {
        var coroutine = new Coroutine { Saved = _FreshState() };
        var promise = new RglPromise
        {
            Task = coroutine,
            IsVoid = symbol.Promise is { Value: PrimitiveType { Kind: PrimitiveKind.Void } },
            State = startNow ? PromiseState.Running : PromiseState.Ready,
        };
        coroutine.Promise = promise;
        _StartThread(coroutine, promise, () => _RunGear(symbol, arguments, omitted, span));
        _Launch(coroutine, startNow);
        return symbol.Async == AsyncMode.Fire ? null : promise;
    }

    /// <summary>Une coroutine pour un gear ordinaire appelé par <c>task f(x)</c> : il attend son tour dans la file, comme un travail du pool.</summary>
    private object? _SpawnTask(IrCall call)
    {
        var arguments = call.Arguments.Select(_Stored).ToArray();
        var voidGear = call.Gear.ReturnType is PrimitiveType { Kind: PrimitiveKind.Void };
        var coroutine = new Coroutine { Saved = _FreshState() };
        var promise = new RglPromise { Task = coroutine, IsVoid = voidGear, State = PromiseState.Ready };
        coroutine.Promise = promise;
        _StartThread(coroutine, promise, () =>
        {
            var value = _RunGear(call.Gear, arguments, null, call.Span);
            return voidGear ? null : new RglResult(true, value);
        });
        _Launch(coroutine, startNow: false);
        return promise;
    }

    private void _Launch(Coroutine coroutine, bool startNow)
    {
        _unfinished++;
        if (!startNow)
        {
            _ready.Enqueue(coroutine);
            return;
        }
        var me = _Current;
        coroutine.ReturnTo = me;
        _Transfer(me, coroutine);
    }

    private void _StartThread(Coroutine coroutine, RglPromise promise, Func<object?> body)
    {
        var thread = new Thread(() =>
        {
            coroutine.Wake.Wait();
            object? outcome = null;
            var cancelled = false;
            try
            {
                if (coroutine.Cancelling) throw new CoroutineCancelledException();
                outcome = body();
            }
            catch (CoroutineCancelledException)
            {
                cancelled = true;
            }
            catch (ProgramStopException stop) when (_SetStopping() || true)
            {
                _fatal ??= stop;
            }
            catch (Exception e)
            {
                _fatal ??= e;
            }

            if (promise.IsVoid && outcome is RglResult result) outcome = result.IsOk ? null : result.Value;
            if (!cancelled) promise.Complete(outcome);
            coroutine.Finished = true;
            _unfinished--;
            _Transfer(coroutine, coroutine.ReturnTo ?? _root, final: true);
        }, CoroutineStackSize) { IsBackground = true };
        coroutine.Saved ??= _FreshState();
        thread.Start();
    }

    /// <summary>Suspend la coroutine courante jusqu'à ce que la promesse soit terminée ; rend son résultat. Une annulation demandée l'arrête ici.</summary>
    private object? _Await(RglPromise promise, SourceSpan span)
    {
        var me = _Current;
        if (me == _root) return _BlockUntil(promise);

        if (me.Cancelling) throw new CoroutineCancelledException();
        if (!promise.Done)
        {
            promise.Waiters.Add(() => _ready.Enqueue(me));
            me.WaitingOn = promise;
            if (me.Promise is { } own) own.State = PromiseState.Suspended;
            _Transfer(me, me.ReturnTo!);
            me.WaitingOn = null;
            if (me.Cancelling) throw new CoroutineCancelledException();
            if (me.Promise is { } resumed && !resumed.Done) resumed.State = PromiseState.Running;
        }
        return promise.Outcome;
    }

    /// <summary>
    /// Fait tourner la boucle sur le fil courant jusqu'à ce que <paramref name="done"/> soit vrai : les coroutines prêtes avancent, puis le minuteur le
    /// plus proche est attendu. Un programme qui ne peut plus avancer s'arrête.
    /// </summary>
    private void _RunLoop(Func<bool> done)
    {
        var me = _Current;
        while (!done())
        {
            if (_ready.TryDequeue(out var coroutine))
            {
                if (coroutine.Finished) continue;
                coroutine.ReturnTo = me;
                if (coroutine.Promise is { State: PromiseState.Ready } started) started.State = PromiseState.Running;
                _Transfer(me, coroutine);
                continue;
            }

            _timers.RemoveAll(t => t.Cancelled);
            if (_timers.Count == 0) throw new ProgramStopException("plus rien à exécuter : une tâche attend quelque chose qui n'arrivera pas");
            var next = _timers.OrderBy(t => t.Deadline).ThenBy(t => t.Sequence).First();
            var wait = (next.Deadline - Stopwatch.GetTimestamp()) * 1000 / Stopwatch.Frequency;
            if (wait > 0) Thread.Sleep((int)Math.Min(wait, int.MaxValue));
            _timers.Remove(next);
            next.Promise.Complete(next.Work?.Invoke());
        }
    }

    /// <summary>Attend sur place (gear <c>@sync</c>, fin du programme) la fin de la promesse.</summary>
    private object? _BlockUntil(RglPromise promise)
    {
        _RunLoop(() => promise.Done);
        return promise.Outcome;
    }

    private bool _TryEvaluateAsync(IrExpression expression, out object? result)
    {
        result = expression switch
        {
            IrAwait await => _Await((RglPromise)_Evaluate(await.Operand)!, await.Span),
            IrBlockOn block => _BlockUntil((RglPromise)_Evaluate(block.Operand)!),
            IrSleep sleep => _Sleep(sleep),
            IrWhenAny any => _WhenAny(any),
            IrTaskCall task => _SpawnTask(task.Call),
            IrCancel cancel => _CancelPromise((RglPromise)_Evaluate(cancel.Operand)!, cancel.Span),
            IrPromiseState state => new RglEnum(state.Enum.Symbol, (int)((RglPromise)_Evaluate(state.Operand)!).State),
            _ => _Missing,
        };
        return !ReferenceEquals(result, _Missing);
    }

    private object? _Sleep(IrSleep sleep)
    {
        var milliseconds = ((RglDuration)_Evaluate(sleep.Duration)!).Milliseconds;
        var promise = new RglPromise { IsVoid = true, State = PromiseState.Suspended };
        var timer = new Timer(Stopwatch.GetTimestamp() + Math.Max(0, milliseconds) * Stopwatch.Frequency / 1000, _timerSequence++, promise);
        promise.Timer = timer;
        _timers.Add(timer);
        return promise;
    }

    /// <summary>La première promesse finie parmi un tableau (dans l'ordre du tableau si plusieurs le sont déjà) ; les autres continuent.</summary>
    private object? _WhenAny(IrWhenAny any)
    {
        var promises = ((List<object?>)_Evaluate(any.Promises)!).Cast<RglPromise>().ToList();
        var result = new RglPromise { IsVoid = promises.Count > 0 && promises[0].IsVoid, State = PromiseState.Suspended };
        if (promises.Count == 0)
        {
            result.Complete(_CancelledOutcome(result.IsVoid, any.Span), PromiseState.Cancelled);
            return result;
        }

        foreach (var first in promises.Where(p => p.Done).Take(1))
        {
            result.Complete(first.Outcome);
            return result;
        }
        foreach (var promise in promises)
        {
            var captured = promise;
            promise.Waiters.Add(() => result.Complete(captured.Outcome));
        }
        return result;
    }

    /// <summary>Le résultat d'une tâche annulée : <c>err(AsyncException)</c> dont le genre est <c>Cancelled</c>, ou l'erreur seule pour une promesse sans valeur.</summary>
    private object? _CancelledOutcome(bool isVoid, SourceSpan span)
    {
        object? error = "tâche annulée";
        if (_program.AsyncException is { } mold)
        {
            var created = new RglMold(mold);
            foreach (var field in mold.Fields)
            {
                created.Fields[field.Name] = field.Name switch
                {
                    "message" => "tâche annulée",
                    "where" => _Position(span),
                    "kind" when field.Type is EnumType kind => new RglEnum(kind.Symbol, 0),
                    _ => _Zero(field.Type),
                };
            }
            error = created;
        }
        return isVoid ? error : new RglResult(false, error);
    }

    /// <summary>
    /// <c>cancel p</c> : une tâche suspendue s'arrête tout de suite — ce qu'elle attendait est annulé aussi, ses valeurs se ferment — et ceux qui l'attendent
    /// reçoivent <c>err(Cancelled)</c> ; une tâche qui s'exécute s'arrêtera à sa prochaine suspension. Une promesse terminée ne change pas.
    /// </summary>
    private object? _CancelPromise(RglPromise promise, SourceSpan span)
    {
        var target = promise;
        if (target.Done) return null;

        var owner = promise.Task;
        if (owner is null)
        {
            // Un minuteur ou un travail : annulé, sa promesse l'est avec lui.
            if (target.Timer is { } timer) timer.Cancelled = true;
            target.Complete(_CancelledOutcome(target.IsVoid, span), PromiseState.Cancelled);
            return null;
        }

        owner.Cancelling = true;
        var running = ReferenceEquals(owner, _Current);
        target.Complete(_CancelledOutcome(target.IsVoid, span), PromiseState.Cancelled);
        if (running) return null;

        if (owner.WaitingOn is { } waited) _CancelPromise(waited, span);

        // La coroutine suspendue est déroulée tout de suite ; une tâche qui n'a pas commencé ne s'exécutera jamais.
        if (target.State == PromiseState.Cancelled && owner.Saved is not null && !owner.Finished)
        {
            owner.ReturnTo = _Current;
            _Transfer(_Current, owner);
        }
        return null;
    }
}
