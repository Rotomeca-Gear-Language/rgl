using Rgl.Text;

namespace Rgl.Interp;

/// <summary>Ce que le débogueur fait après un arrêt.</summary>
internal enum StepAction
{
    /// <summary>Continuer jusqu'au prochain point d'arrêt.</summary>
    Continue,

    /// <summary>S'arrêter à l'instruction suivante de la même fonction (ou d'une fonction appelante) : un appel est passé d'un bloc.</summary>
    StepOver,

    /// <summary>S'arrêter à la prochaine instruction, même dans la fonction appelée.</summary>
    StepIn,

    /// <summary>Continuer jusqu'à la sortie de la fonction courante.</summary>
    StepOut,
}

/// <summary>Une variable vue par le débogueur : son nom, son type RGL, sa valeur écrite comme un gabarit l'écrirait, et de quoi la déplier.</summary>
internal sealed class DebugVariable(string name, string type, string value, Func<IReadOnlyList<DebugVariable>>? children = null)
{
    /// <summary>Le nom dans le source (ou <c>[0]</c>, <c>x</c>, <c>Item1</c> pour ce qu'une valeur contient).</summary>
    public string Name { get; } = name;

    /// <summary>Le type RGL ; vide quand il n'est pas connu.</summary>
    public string Type { get; } = type;

    /// <summary>La valeur, écrite comme un gabarit l'écrit (une chaîne entre guillemets), coupée à 200 caractères.</summary>
    public string Value { get; } = value;

    /// <summary>Ce que la valeur contient (éléments, champs) ; vide pour une valeur simple. Calculé à la demande.</summary>
    public IReadOnlyList<DebugVariable> Children => children?.Invoke() ?? [];

    /// <summary>Vrai si la valeur contient quelque chose à déplier.</summary>
    public bool HasChildren => children is not null;
}

/// <summary>Un appel en cours : le gear (ou la lambda), l'instruction où il en est, et ses variables.</summary>
internal sealed class DebugFrame(string name, Func<IReadOnlyList<DebugVariable>> variables)
{
    /// <summary>Le nom du gear, <c>train</c> pour le train d'entrée, <c>lambda</c> pour une lambda.</summary>
    public string Name { get; } = name;

    /// <summary>L'instruction en cours (la dernière vue par le débogueur) ; vide avant la première.</summary>
    public SourceSpan? Position { get; set; }

    /// <summary>Les variables et paramètres visibles dans cet appel, puis les constantes du fichier.</summary>
    public IReadOnlyList<DebugVariable> Variables => variables();
}

/// <summary>Un arrêt : pourquoi, où, et la pile des appels (le plus récent en premier).</summary>
/// <param name="Reason"><c>breakpoint</c>, <c>step</c> ou <c>entry</c>.</param>
/// <param name="Position">L'instruction sur le point de s'exécuter.</param>
/// <param name="Stack">Les appels en cours, le plus récent d'abord.</param>
internal sealed record StopInfo(string Reason, SourceSpan Position, IReadOnlyList<DebugFrame> Stack);

/// <summary>
/// Ce qui décide quand un programme interprété s'arrête : points d'arrêt par fichier et ligne, pas à pas. L'interpréteur l'appelle avant chaque instruction
/// (<see cref="Check"/>) ; à un arrêt, <see cref="OnStop"/> s'exécute sur le fil du programme — il peut y attendre, un client de débogage par exemple — et
/// rend ce qu'il faut faire ensuite. Rien ici ne connaît le protocole du client.
/// </summary>
internal sealed class Debugger
{
    private readonly Dictionary<string, HashSet<uint>> _breakpoints = new(StringComparer.OrdinalIgnoreCase);
    private StepAction _mode = StepAction.Continue;
    private int _depth;
    private (string Path, uint Line, int Depth)? _previous;
    private bool _stopOnEntry;
    private volatile bool _pauseRequested;
    private volatile bool _aborted;

    /// <summary>Appelé à chaque arrêt, sur le fil du programme ; rend l'action suivante.</summary>
    public Func<StopInfo, StepAction>? OnStop { get; set; }

    /// <summary>Vrai pour s'arrêter à la toute première instruction (raison <c>entry</c>).</summary>
    public bool StopOnEntry
    {
        get => _stopOnEntry;
        set => _stopOnEntry = value;
    }

    /// <summary>Remplace les points d'arrêt d'un fichier par ces lignes (numérotées à partir de 1).</summary>
    public void SetBreakpoints(string path, IEnumerable<uint> lines) => _breakpoints[_Key(path)] = [.. lines];

    /// <summary>Demande un arrêt à la prochaine instruction (raison <c>pause</c>), d'un autre fil que celui du programme.</summary>
    public void RequestPause() => _pauseRequested = true;

    /// <summary>Demande la fin du programme : le prochain contrôle lève <see cref="DebuggerAbortedException"/>, qui le déroule.</summary>
    public void Abort() => _aborted = true;

    /// <summary>Retire tous les points d'arrêt.</summary>
    public void ClearBreakpoints() => _breakpoints.Clear();

    private static string _Key(string path) => Path.IsPathRooted(path) ? Path.GetFullPath(path) : path;

    private bool _HasBreakpoint(string path, uint line) =>
        _breakpoints.TryGetValue(_Key(path), out var lines) && lines.Contains(line)
        || _breakpoints.TryGetValue(Path.GetFileName(path), out lines) && lines.Contains(line);

    /// <summary>
    /// Appelé avant une instruction. S'arrête si un point d'arrêt est sur cette ligne, ou si le pas demandé est atteint ; une même ligne exécutée de suite
    /// (plusieurs instructions, un appel qui revient) ne s'arrête pas deux fois.
    /// </summary>
    /// <param name="span">L'instruction.</param>
    /// <param name="depth">Le nombre d'appels en cours.</param>
    /// <param name="stack">Fabrique la pile, seulement si on s'arrête.</param>
    public void Check(SourceSpan span, int depth, Func<IReadOnlyList<DebugFrame>> stack)
    {
        if (_aborted) throw new DebuggerAbortedException();

        var path = span.Source.Path;
        var line = span.StartPosition.Line.Value;
        var here = (path, line, depth);
        var isNew = _previous is null || _previous.Value != here;
        _previous = here;
        var pause = _pauseRequested;
        if (!isNew && !pause) return;

        string? reason = null;
        if (pause)
        {
            _pauseRequested = false;
            reason = "pause";
        }
        else if (_stopOnEntry)
        {
            _stopOnEntry = false;
            reason = "entry";
        }
        else if (_HasBreakpoint(path, line))
        {
            reason = "breakpoint";
        }
        else
        {
            reason = _mode switch
            {
                StepAction.StepIn => "step",
                StepAction.StepOver when depth <= _depth => "step",
                StepAction.StepOut when depth < _depth => "step",
                _ => null,
            };
        }
        if (reason is null || OnStop is null) return;

        var action = OnStop(new StopInfo(reason, span, stack()));
        _mode = action;
        _depth = depth;
    }
}

/// <summary>Lancée dans le programme quand le client de débogage le termine : elle le déroule sans exécuter la suite.</summary>
internal sealed class DebuggerAbortedException : Exception
{
}
