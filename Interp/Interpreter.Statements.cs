using Rgl.IR.Expressions;
using Rgl.IR.Statements;
using Rgl.IR.Train;
using Rgl.IR.Types;

namespace Rgl.Interp;

internal sealed partial class Interpreter
{
    /// <summary>Comment une instruction se termine : normalement, ou en quittant un switch ou un gear.</summary>
    private enum FlowKind
    {
        Next,
        Break,
        Goto,
        Return,
    }

    /// <summary>Le résultat de l'exécution d'une instruction.</summary>
    private readonly record struct Flow(FlowKind Kind, int SwitchId = 0, int Index = 0, object? Value = null)
    {
        public static readonly Flow Next = new(FlowKind.Next);
    }

    private Flow _Execute(IrStatement statement)
    {
        if (_debugger is not null && statement is not (IrBlock or IrTrainBody or IrEntryTrain)) _Check(statement.Span);
        try
        {
            return _ExecuteCore(statement);
        }
        catch (FlowEscapeException escape)
        {
            return (Flow)escape.Flow;
        }
    }

    private Flow _ExecuteCore(IrStatement statement)
    {
        switch (statement)
        {
            case IrVariableDeclaration declaration:
                _frame.Slots[declaration.Variable] = _Stored(declaration.Value);
                return Flow.Next;
            case IrAssignment assignment:
            {
                var replacement = _Stored(assignment.Value);
                // L'affectation ferme d'abord l'ancienne valeur.
                if (LifecycleRules.Has(assignment.Variable.Type) && _Find(assignment.Variable) is { } owner && owner.Slots.TryGetValue(assignment.Variable, out var previous) && !ReferenceEquals(previous, replacement))
                    _Close(previous);
                _Store(assignment.Variable, replacement);
                return Flow.Next;
            }
            case IrUndefine undefine:
                if (_frame.Slots.Remove(undefine.Variable, out var undefined)) _Close(undefined);
                return Flow.Next;
            case IrBlock block:
                return _ExecuteBlock(block);
            case IrContentAssignment content:
                _AssignContent(content);
                return Flow.Next;
            case IrFailStatement fail:
                throw new GuardFailureException(_Failure(_Evaluate(fail.Error), fail.Span));
            case IrTrainBody body:
                return new Flow(FlowKind.Return, Value: _RunPath(body.Main, body.StartValue is { } startValue ? _Evaluate(startValue) : null, callable: true));
            case IrWriteXml writeXml:
                _WriteXml(writeXml);
                return Flow.Next;
            case IrWriteJson writeJson:
                _WriteJson(writeJson);
                return Flow.Next;
            case IrWriteFile writeFile:
                _WriteFile(writeFile);
                return Flow.Next;
            case IrExpressionStatement expression:
                _Evaluate(expression.Expression);
                return Flow.Next;
            case IrWrite write:
                _output.Write(Composite.TypedText(_Evaluate(write.Value), write.Value.Type, false));
                return Flow.Next;
            case IrIf conditional:
                if ((bool)_Evaluate(conditional.Condition)!) return _ExecuteBlock(conditional.Then);
                return conditional.Else is { } otherwise ? _Execute(otherwise) : Flow.Next;
            case IrSwitch @switch:
                return _ExecuteSwitch(@switch);
            case IrBreak @break:
                return new Flow(FlowKind.Break, SwitchId: @break.SwitchId);
            case IrGoto @goto:
                return new Flow(FlowKind.Goto, SwitchId: @goto.SwitchId, Index: @goto.SectionIndex);
            case IrReturn { Value: IrCall tailCall } tail when _gear is { } gear && Emit.TailCalls.IsTailCall(tail, gear):
                return new Flow(FlowKind.Return, Value: new TailCallRequest(tailCall.Arguments.Select(_Stored).ToArray()));
            case IrReturn @return:
                if (@return.StopsFold) _stopFold = true;
                if (@return.IsDone) _finished = true;
                return new Flow(FlowKind.Return, Value: @return.Value is { } value ? _Stored(value) : null);
            default:
                throw new InterpreterUnsupportedException(statement.Span, _Describe(statement));
        }
    }

    private Flow _ExecuteBlock(IrBlock block)
    {
        var lifecycle = _LifecycleVariablesOf(block);
        if (lifecycle.Length == 0) return _ExecuteStatements(block);

        // Les valeurs à cycle de vie du bloc se ferment à sa sortie, quelle qu'elle soit.
        try
        {
            return _ExecuteStatements(block);
        }
        finally
        {
            _CloseBlock(block, lifecycle);
        }
    }

    private Flow _ExecuteStatements(IrBlock block)
    {
        foreach (var statement in block.Statements)
        {
            var flow = _Execute(statement);
            if (flow.Kind != FlowKind.Next) return flow;
        }
        return Flow.Next;
    }

    /// <summary>
    /// Un switch : la première section dont le test est vrai, sinon <c>default</c> ; les sections se suivent (pas de rupture
    /// implicite), <c>break</c> sort, <c>goto</c> saute à une section.
    /// </summary>
    private Flow _ExecuteSwitch(IrSwitch @switch)
    {
        _frame.Switches[@switch.Id] = _Evaluate(@switch.Subject);

        var start = -1;
        for (var i = 0; i < @switch.Sections.Count && start < 0; i++)
            if (@switch.Sections[i].Test is { } test && (bool)_Evaluate(test)!) start = i;
        if (start < 0)
            start = @switch.Sections.ToList().FindIndex(s => s.Test is null);

        for (var i = start; i >= 0 && i < @switch.Sections.Count;)
        {
            var flow = _ExecuteBlock(@switch.Sections[i].Body);
            switch (flow.Kind)
            {
                case FlowKind.Next:
                    i++;
                    break;
                case FlowKind.Break when flow.SwitchId == @switch.Id:
                    return Flow.Next;
                case FlowKind.Goto when flow.SwitchId == @switch.Id:
                    i = flow.Index;
                    break;
                default:
                    return flow;
            }
        }
        return Flow.Next;
    }

    /// <summary>
    /// Le train d'entrée : la valeur de départ traverse les étapes, puis la fin du chemin donne le code de sortie.
    /// </summary>
    private int _RunEntry(IrEntryTrain entry)
    {
        if (entry.Arguments is { } arguments)
            _frame.Slots[arguments] = _arguments.Cast<object?>().ToList();
        if (_debugger is not null) _callStack.Add(_NewDebugFrame("train", _frame));
        try
        {
            return (int)(Int128)_RunPath(entry.Main, entry.StartValue is { } start ? _Evaluate(start) : null, callable: false)!;
        }
        finally
        {
            if (_debugger is not null) _callStack.RemoveAt(_callStack.Count - 1);
        }
    }

    private static string _Describe(object node) => "« " + node.GetType().Name + " »";
}
