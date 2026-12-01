using Rgl.IR.Statements;
using Rgl.IR.Symbols;
using Rgl.IR.Types;

namespace Rgl.Interp;

internal sealed partial class Interpreter
{
    /// <summary>Les valeurs déjà fermées : une valeur à cycle de vie se ferme une seule fois, chez son dernier propriétaire.</summary>
    private readonly HashSet<object> _closed = new(ReferenceEqualityComparer.Instance);

    /// <summary>Vrai dès qu'un arrêt (abort) du programme commence : le C++ n'exécute alors aucun destructeur.</summary>
    private bool _stopping;

    private readonly Dictionary<IrBlock, VariableSymbol[]> _lifecycleVariables = [];

    private bool _SetStopping()
    {
        _stopping = true;
        return false;
    }

    /// <summary>Les variables que ce bloc déclare directement et dont le type a un cycle de vie, dans l'ordre de déclaration.</summary>
    private VariableSymbol[] _LifecycleVariablesOf(IrBlock block)
    {
        if (!_lifecycleVariables.TryGetValue(block, out var variables))
        {
            variables = [.. block.Statements.OfType<IrVariableDeclaration>().Select(d => d.Variable).Where(v => LifecycleRules.Has(v.Type) || v.Type is PrimitiveType { Kind: PrimitiveKind.FileStream })];
            _lifecycleVariables[block] = variables;
        }
        return variables;
    }

    /// <summary>
    /// À la sortie d'un bloc (fin, <c>return</c>, échec de guard) : les variables à cycle de vie qu'il a déclarées et qui ont encore leur valeur — ni déplacée
    /// ni retirée par <c>undefine</c> — sont fermées dans l'ordre inverse de leur déclaration, comme les destructeurs du C++.
    /// </summary>
    private void _CloseBlock(IrBlock block, VariableSymbol[] variables)
    {
        if (_stopping) return;
        for (var i = variables.Length - 1; i >= 0; i--)
        {
            if (!_frame.Slots.Remove(variables[i], out var value)) continue;
            _Close(value);
        }
    }

    /// <summary>
    /// Ferme une valeur : le gear de fin de son mold s'il en a un, puis ses champs à cycle de vie dans l'ordre inverse. Une valeur déjà fermée ne l'est
    /// pas deux fois.
    /// </summary>
    private void _Close(object? value)
    {
        if (value is RglStream stream)
        {
            stream.Stream?.Dispose();
            stream.Stream = null;
            return;
        }
        if (value is not RglMold mold || !mold.Mold.HasLifecycle || !_closed.Add(mold)) return;

        if (mold.Mold.Destructor is { } destructor)
            _RunGear(destructor, [mold], null, destructor.Declaration);

        for (var i = mold.Mold.Fields.Count - 1; i >= 0; i--)
            if (LifecycleRules.Has(mold.Mold.Fields[i].Type)) _Close(mold.Fields.GetValueOrDefault(mold.Mold.Fields[i].Name));
    }
}
