using Rgl.IR.Symbols;
using Rgl.Text;

namespace Rgl.Interp;

internal sealed partial class Interpreter
{
    private Debugger? _debugger;

    /// <summary>Les appels en cours de la coroutine courante, le plus ancien en premier ; rempli seulement quand un débogueur est attaché.</summary>
    private List<DebugFrame> _callStack = [];

    /// <summary>
    /// Avant une instruction : le débogueur décide de s'arrêter ou non. Pas d'arrêt tant que le train d'entrée n'a pas commencé (les constantes du fichier
    /// s'initialisent avant).
    /// </summary>
    private void _Check(SourceSpan span)
    {
        if (_callStack.Count == 0) return;
        _callStack[^1].Position = span;
        _debugger!.Check(span, _callStack.Count, () => [.. Enumerable.Reverse(_callStack)]);
    }

    private DebugFrame _NewDebugFrame(string name, Frame frame) => new(name, () => _Variables(frame));

    /// <summary>Les variables d'un appel : celles de son cadre et des cadres qui l'entourent (lambda), puis les constantes du fichier.</summary>
    private IReadOnlyList<DebugVariable> _Variables(Frame frame)
    {
        var variables = new List<DebugVariable>();
        for (var current = frame; current is not null; current = current.Parent)
            _AddVariables(variables, current);
        if (!ReferenceEquals(frame, _globals) && frame.Parent is null) _AddVariables(variables, _globals);
        return variables;
    }

    private static void _AddVariables(List<DebugVariable> into, Frame frame)
    {
        foreach (var (symbol, value) in frame.Slots)
        {
            var (name, type) = symbol switch
            {
                VariableSymbol variable => (variable.Name, variable.Type.ToString()),
                ParameterSymbol parameter => (parameter.Name, parameter.Type.ToString()),
                _ => (null, ""),
            };
            if (name is null || into.Any(v => v.Name == name)) continue;
            into.Add(Describe(name, type, value));
        }
    }

    /// <summary>Une valeur pour le débogueur : écrite comme un gabarit l'écrit, et dépliable quand elle en contient d'autres.</summary>
    public static DebugVariable Describe(string name, string type, object? value)
    {
        var text = Composite.Text(value, true);
        if (text.Length > 200) text = text[..200] + "…";

        Func<IReadOnlyList<DebugVariable>>? children = value switch
        {
            List<object?> list when list.Count > 0 => () => [.. list.Select((item, i) => Describe($"[{i}]", "", item))],
            RglMold mold => () => [.. mold.Mold.Fields.Select(f => Describe(f.Name, f.Type.ToString(), mold.Fields.GetValueOrDefault(f.Name)))],
            RglTuple tuple => () => [.. tuple.Items.Select((item, i) => Describe($"Item{i + 1}", "", item))],
            SortedDictionary<object, object?> dictionary when dictionary.Count > 0 => () => [.. dictionary.Select(e => Describe(Composite.Text(e.Key, true), "", e.Value))],
            RglUnion union => () => [Describe("value", union.Union.Members[union.Index].ToString(), union.Value)],
            RglResult result => () => [Describe(result.IsOk ? "ok" : "err", "", result.Value)],
            _ => null,
        };
        return new DebugVariable(name, type, text, children);
    }
}
