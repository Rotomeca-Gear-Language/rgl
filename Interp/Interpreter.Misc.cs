using Rgl.IR.Expressions;
using Rgl.IR.Gears;
using Rgl.IR.Statements;

namespace Rgl.Interp;

internal sealed partial class Interpreter
{
    /// <summary>La valeur que lit <see cref="IrTapValue"/> : le premier paramètre pour un tap avant, la valeur rendue pour un tap après.</summary>
    private object? _tapValue;

    private void _RunTap(IrTap tap, object? value)
    {
        var saved = _tapValue;
        _tapValue = value;
        try { _Execute(tap.Statement); }
        finally { _tapValue = saved; }
    }

    private bool _TryEvaluateMisc(IrExpression expression, out object? result)
    {
        result = expression switch
        {
            IrTapValue => _tapValue,
            IrArrayPack pack => Composite.Clone(_Evaluate(pack.Value)),
            IrDatasetFind find => _DatasetFind(find),
            IrWith with => _With(with),
            _ => _Missing,
        };
        return !ReferenceEquals(result, _Missing);
    }

    /// <summary><c>Moves.find(nom)</c> : l'identifiant de l'entrée de ce nom (sa position), ou <see langword="null"/>.</summary>
    private object? _DatasetFind(IrDatasetFind find)
    {
        var names = (List<object?>)_Evaluate(find.Names)!;
        var text = (string)_Evaluate(find.Text)!;
        var index = names.FindIndex(n => string.Equals((string?)n, text, StringComparison.Ordinal));
        return index < 0 ? null : (Int128)index;
    }

    /// <summary><c>valeur with {…}</c> : une copie de la valeur, modifiée champ par champ.</summary>
    private object? _With(IrWith with)
    {
        _frame.Slots[with.Temp] = Composite.Clone(_Evaluate(with.Source));
        foreach (var change in with.Changes) _AssignContent(change);
        return _frame.Slots[with.Temp];
    }
}
