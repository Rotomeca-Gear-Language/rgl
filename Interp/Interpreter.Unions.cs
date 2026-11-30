using Rgl.IR.Expressions;
using Rgl.IR.Statements;
using Rgl.IR.Types;

namespace Rgl.Interp;

/// <summary>Une valeur d'union : le rang du membre qu'elle porte (dans <see cref="Union"/>) et sa valeur.</summary>
/// <param name="Union">Le type de l'union.</param>
/// <param name="Index">Le rang du membre dans <paramref name="Union"/>.</param>
/// <param name="Value">La valeur du membre.</param>
internal sealed record RglUnion(UnionType Union, int Index, object? Value);

/// <summary>Une valeur de résultat <c>T ! E</c> : <c>ok(valeur)</c> ou <c>err(erreur)</c>.</summary>
/// <param name="IsOk">Vrai pour <c>ok</c>.</param>
/// <param name="Value">La valeur, ou l'erreur.</param>
internal sealed record RglResult(bool IsOk, object? Value);

/// <summary>
/// Une instruction (<c>return</c>, <c>break</c>…) exécutée dans le bras d'un <c>match</c> écrit comme expression : elle sort de la fonction qui
/// contient l'expression, comme en C++ où le bras est un <c>if</c>.
/// </summary>
/// <param name="flow">Comment l'instruction termine.</param>
internal sealed class FlowEscapeException(object flow) : Exception
{
    /// <summary>Le flux à reprendre dans l'instruction qui contient l'expression.</summary>
    public object Flow { get; } = flow;
}

internal sealed partial class Interpreter
{
    /// <summary>Le membre d'union en cours de conversion (<see cref="IrUnionMemberValue"/>).</summary>
    private object? _unionMember;

    private bool _TryEvaluateUnion(IrExpression expression, out object? result)
    {
        result = expression switch
        {
            IrToUnion to => new RglUnion(to.Union, to.Index, _Stored(to.Value)),
            IrUnionWiden widen => _Widen(widen),
            IrUnionConvert convert => _ConvertUnion(convert),
            IrUnionMemberValue => _unionMember,
            IrResultValue ok => new RglResult(ok.IsOk, _Stored(ok.Value)),
            IrUnionField field => _UnionField(field),
            IrMatch match => _Match(match),
            _ => _Missing,
        };
        return !ReferenceEquals(result, _Missing);
    }

    private object? _Widen(IrUnionWiden widen)
    {
        var value = _Evaluate(widen.Value);
        if (value is not RglUnion narrow) return new RglUnion(widen.Union, widen.Union.IndexOf(widen.Value.Type), value);
        return new RglUnion(widen.Union, widen.Union.IndexOf(narrow.Union.Members[narrow.Index]), narrow.Value);
    }

    private object? _ConvertUnion(IrUnionConvert convert)
    {
        var union = (RglUnion)_Evaluate(convert.Value)!;
        var saved = _unionMember;
        _unionMember = union.Value;
        try { return _Evaluate(convert.Branches[union.Index]); }
        finally { _unionMember = saved; }
    }

    private object? _UnionField(IrUnionField field)
    {
        var union = (RglUnion)_Evaluate(field.Target)!;
        var memberField = field.Fields.Count > union.Index ? field.Fields[union.Index] : field.Fields[0];
        var value = _Field(union.Value, memberField.Name, field.Span);

        // Si les membres n'ont pas le même type de champ, le résultat est une union de ces types : la valeur y entre par son type.
        if (field.Type is UnionType result && value is not RglUnion && memberField.Type is not UnionType)
            return new RglUnion(result, result.IndexOf(memberField.Type), value);
        return value;
    }

    /// <summary>
    /// Un <c>match</c> : le premier bras qui convient. Un bras de type ou <c>ok</c>/<c>err</c> lie la valeur reçue ; un bras <c>case</c> teste
    /// le sujet rangé comme celui d'un switch.
    /// </summary>
    private object? _Match(IrMatch match)
    {
        var subject = _Evaluate(match.Subject);
        _frame.Switches[match.SwitchId] = subject;

        foreach (var arm in match.Arms)
        {
            var received = subject;
            bool taken;
            switch (arm.Kind)
            {
                case IrMatchKind.Member:
                    taken = subject is RglUnion union && union.Index == arm.Index;
                    received = (subject as RglUnion)?.Value;
                    break;
                case IrMatchKind.Ok:
                    taken = subject is RglResult { IsOk: true };
                    received = (subject as RglResult)?.Value;
                    break;
                case IrMatchKind.Err:
                    taken = subject is RglResult { IsOk: false };
                    received = (subject as RglResult)?.Value;
                    break;
                case IrMatchKind.Case:
                    taken = (bool)_Evaluate(arm.Test!)!;
                    break;
                default:
                    taken = true;
                    break;
            }
            if (!taken) continue;

            if (arm.Binding is { } binding) _frame.Slots[binding] = Composite.Clone(received);
            if (arm.Value is { } value) return _Stored(value);
            if (arm.Body is { } body)
            {
                var flow = _ExecuteBlock(body);
                if (flow.Kind != FlowKind.Next) throw new FlowEscapeException(flow);
            }
            return null;
        }
        throw new ProgramStopException("aucun bras de match ne convient", match.Span);
    }
}
