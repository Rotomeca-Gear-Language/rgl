using Rgl.IR.Expressions;
using Rgl.IR.Statements;
using Rgl.IR.Train;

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
                _Store(assignment.Variable, _Stored(assignment.Value));
                return Flow.Next;
            case IrUndefine undefine:
                _frame.Slots.Remove(undefine.Variable);
                return Flow.Next;
            case IrBlock block:
                if (block.IsArena) throw new InterpreterUnsupportedException(block.Span, "un bloc arena");
                return _ExecuteBlock(block);
            case IrContentAssignment content:
                _AssignContent(content);
                return Flow.Next;
            case IrExpressionStatement expression:
                _Evaluate(expression.Expression);
                return Flow.Next;
            case IrWrite write:
                _output.Write(Values.Text(_Evaluate(write.Value)));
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
            case IrReturn @return:
                if (@return.StopsFold) _stopFold = true;
                return new Flow(FlowKind.Return, Value: @return.Value is { } value ? _Stored(value) : null);
            default:
                throw new InterpreterUnsupportedException(statement.Span, _Describe(statement));
        }
    }

    private Flow _ExecuteBlock(IrBlock block)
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
        return _RunPath(entry.Main, entry.StartValue is { } start ? _Evaluate(start) : null);
    }

    private int _RunPath(IrPath path, object? start)
    {
        var value = start;
        foreach (var step in path.Steps)
        {
            if (step.Entry is not null) throw new InterpreterUnsupportedException(step.Value.Span, "une étape qui garde sa valeur d'entrée (point de reprise ou boucle)");
            if (step.Value is IrCall { Gear.Kind: not IR.Symbols.GearKind.Gear } guarded)
                throw new InterpreterUnsupportedException(guarded.Span, $"l'appel d'un {guarded.Gear.Kind.ToString().ToLowerInvariant()} dans un train");

            var previous = _pipeline;
            _pipeline = value;
            try { value = _Evaluate(step.Value); }
            finally { _pipeline = previous; }
        }

        switch (path.End)
        {
            case IrDone:
                return 0;
            case IrExit exit:
                return (int)(uint)(Int128)_Evaluate(exit.Code)!;
            case IrFail fail:
                // Comme le C++ généré : la valeur de l'échec est évaluée pour ses effets (seulement s'il y en a), le train rend 1.
                if (fail.Error is { } error && IrEffects.HasEffects(error)) _Evaluate(error);
                return 1;
            case IrEmit emit:
                return _Evaluate(emit.Call) is Int128 code ? (int)(uint)code : 0;
            default:
                throw new InterpreterUnsupportedException(path.End.Span, _Describe(path.End));
        }
    }

    private static string _Describe(object node) => "« " + node.GetType().Name + " »";
}
