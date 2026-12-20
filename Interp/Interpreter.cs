using Rgl.IR;
using Rgl.IR.Gears;
using Rgl.IR.Statements;
using Rgl.IR.Symbols;
using Rgl.IR.Train;
using Rgl.Text;

namespace Rgl.Interp;

/// <summary>
/// L'interpréteur de RGL : il parcourt l'IR liée d'un programme et l'exécute directement, sans C++ ni Clang. Il ne reçoit
/// que du code que le binder a accepté : les types et les noms sont déjà vérifiés, il n'y a rien à contrôler sauf ce qui
/// ne se sait qu'à l'exécution (débordement, division par zéro, profondeur de récursion).
/// Un nœud qu'il ne connaît pas encore lève <see cref="InterpreterUnsupportedException"/>.
/// </summary>
internal sealed partial class Interpreter
{
    /// <summary>Taille de la pile du fil d'exécution : une récursion profonde de RGL consomme celle de l'interpréteur.</summary>
    private const int StackSize = 512 * 1024 * 1024;

    private readonly IrProgram _program;
    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly TextWriter _error;
    private readonly IReadOnlyList<string> _arguments;
    private readonly Dictionary<GearSymbol, IrGear> _gears = [];
    private readonly Frame _globals = new();

    private Frame _frame;
    private OverflowMode _overflow;
    private object? _pipeline;
    private uint _depth;
    private uint _recursionDepth;
    private readonly HashSet<GearSymbol> _tailGears;
    private GearSymbol? _gear;

    /// <summary>Les arguments d'un appel terminal à soi-même, rendus à la boucle du gear à la place d'un appel.</summary>
    private sealed record TailCallRequest(object?[] Arguments);

    /// <summary>Prépare l'exécution de <paramref name="program"/>.</summary>
    /// <param name="program">Le programme lié.</param>
    /// <param name="input">D'où <c>&lt;- console</c> lit.</param>
    /// <param name="output">Où <c>-&gt; console</c> écrit.</param>
    /// <param name="error">Où l'arrêt d'un programme est expliqué.</param>
    /// <param name="arguments">Les arguments du programme, sans son nom.</param>
    /// <param name="debugger">Le débogueur attaché (points d'arrêt, pas à pas) ; <see langword="null"/> pour une exécution ordinaire.</param>
    public Interpreter(IrProgram program, TextReader input, TextWriter output, TextWriter error, IReadOnlyList<string> arguments, Debugger? debugger = null)
    {
        _debugger = debugger;
        _program = program;
        _input = input;
        _output = output;
        _error = error;
        _arguments = arguments;
        _overflow = program.Overflow;
        _frame = _globals;
        foreach (var gear in program.Gears)
            _gears[gear.Symbol] = gear;
        _tailGears = Emit.TailCalls.Of(program);
    }

    /// <summary>
    /// Exécute le programme : ses constantes, puis son train d'entrée. Renvoie le code de sortie ; un programme qui s'arrête
    /// (débordement, division par zéro…) l'explique sur la sortie d'erreur et rend 1.
    /// </summary>
    /// <exception cref="InterpreterUnsupportedException">Le programme utilise un nœud que l'interpréteur ne sait pas encore exécuter.</exception>
    public int Run()
    {
        var code = 0;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { code = _RunProgram(); }
            catch (ProgramStopException) when (_SetStopping()) { }
            catch (Exception e) { failure = e; }
        }, StackSize);
        thread.Start();
        thread.Join();
        _output.Flush();

        switch (failure)
        {
            case null:
                return code;
            case ProgramExitException exit:
                return exit.Code;
            case ProgramStopException stop:
                _error.WriteLine($"rgl : {stop.Message}{_Where(stop.Span)}");
                // Le programme compilé s'arrête par abort() : code de sortie 134 (SIGABRT).
                return 134;
            default:
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
                return 1;
        }
    }

    /// <summary>
    /// Ce qui empêche d'interpréter le programme : un gear natif sans équivalent C# (C++ à la main, bibliothèque C, bloc <c>cpp</c> d'un fichier du projet ou
    /// de la std qui n'en a pas), ou <see langword="null"/> si tout s'exécute. Les gears que le programme n'atteint pas ne sont pas liés : ils ne comptent pas.
    /// </summary>
    public static string? UnsupportedNative(IrProgram program)
    {
        if (program.Natives is { Count: > 0 }) return "une bibliothèque C liée par forge: native";
        foreach (var gear in program.Gears)
        {
            var symbol = gear.Symbol;
            if (!symbol.IsNative) continue;
            if (symbol.InlineCpp is { } block)
            {
                if (Intrinsics.Find(symbol) is null) return $"le bloc C++ de {Path.GetFileName(block.Source.Path)}:{block.StartPosition.Line}";
                continue;
            }
            return $"le gear natif « {symbol.Name} »";
        }
        return null;
    }

    private int _RunProgram()
    {
        foreach (var statement in _program.Statements)
        {
            switch (statement)
            {
                case IrEntryTrain entry:
                    return _RunEntry(entry);
                default:
                    _Execute(statement);
                    break;
            }
        }
        return 0;
    }

    /// <summary>Le frame (le courant, puis ceux qui l'entourent, puis les constantes du fichier) qui a une valeur pour <paramref name="symbol"/>.</summary>
    private Frame? _Find(object symbol)
    {
        for (var frame = _frame; frame is not null; frame = frame.Parent)
            if (frame.Slots.ContainsKey(symbol)) return frame;
        return _globals.Slots.ContainsKey(symbol) ? _globals : null;
    }

    private static string _Where(SourceSpan? span) =>
        span is { } s ? $" ({_Position(s)})" : "";

    /// <summary>Les variables et paramètres d'un appel de gear, et la valeur des switch en cours.</summary>
    private sealed class Frame
    {
        /// <summary>Le frame qui entoure celui-ci : celui où une lambda a été écrite. Les variables s'y cherchent de proche en proche.</summary>
        public Frame? Parent { get; init; }

        public Dictionary<object, object?> Slots { get; } = [];

        public Dictionary<int, object?> Switches { get; } = [];
    }
}
