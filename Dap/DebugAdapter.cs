using System.Text;
using System.Text.Json.Nodes;
using Rgl.Build;
using Rgl.Build.Toolchain;
using Rgl.Cli;
using Rgl.Diagnostics;
using Rgl.Interp;
using Rgl.IR;
using Rgl.Lsp;
using Rgl.Project;

namespace Rgl.Dap;

/// <summary>
/// Le serveur du protocole de débogage (DAP) pour l'interpréteur : <c>rgl debug</c>. Un client (VS Code) lui envoie <c>launch</c> avec le programme, ses points
/// d'arrêt, puis pilote l'exécution ; le programme tourne sur son propre fil et s'arrête dans <see cref="Debugger.OnStop"/> jusqu'à la commande suivante.
/// Les sorties du programme passent par des événements <c>output</c> (la sortie standard est le canal du protocole) ; son entrée standard est vide.
/// </summary>
internal sealed class DebugAdapter(Stream input, Stream output, CliContext context)
{
    private readonly JsonRpcChannel _channel = new(input, output);
    private readonly object _writeLock = new();
    private readonly Debugger _debugger = new();
    private readonly SemaphoreSlim _resume = new(0);
    private readonly Dictionary<int, Func<IReadOnlyList<DebugVariable>>> _references = [];
    private int _sequence;
    private int _nextReference;

    private bool _linesStartAt1 = true;
    private bool _columnsStartAt1 = true;
    private IrProgram? _program;
    private IReadOnlyList<string> _arguments = [];
    private bool _stopOnEntry;
    private Thread? _programThread;
    private volatile bool _terminating;
    private StopInfo? _stop;
    private StepAction _nextAction;

    /// <summary>Lit les requêtes jusqu'à la fin de l'entrée ou <c>disconnect</c> ; rend le code de sortie de <c>rgl debug</c> (0).</summary>
    public int Run()
    {
        _debugger.OnStop = _OnStop;
        while (_channel.Read() is { } message)
        {
            if (message["type"]?.GetValue<string>() != "request") continue;
            if (!_Handle(message)) break;
        }

        _Terminate();
        return 0;
    }

    // ---------------------------------------------------------------- envoi

    private void _Send(JsonObject message)
    {
        message["seq"] = Interlocked.Increment(ref _sequence);
        lock (_writeLock) _channel.Write(message);
    }

    private void _Event(string name, JsonObject? body = null) =>
        _Send(new JsonObject { ["type"] = "event", ["event"] = name, ["body"] = body ?? new JsonObject() });

    private void _Respond(JsonObject request, JsonObject? body = null) =>
        _Send(new JsonObject
        {
            ["type"] = "response",
            ["request_seq"] = request["seq"]!.GetValue<int>(),
            ["command"] = request["command"]!.GetValue<string>(),
            ["success"] = true,
            ["body"] = body ?? new JsonObject(),
        });

    private void _Fail(JsonObject request, string message) =>
        _Send(new JsonObject
        {
            ["type"] = "response",
            ["request_seq"] = request["seq"]!.GetValue<int>(),
            ["command"] = request["command"]!.GetValue<string>(),
            ["success"] = false,
            ["message"] = message,
        });

    private void _Output(string category, string text) =>
        _Event("output", new JsonObject { ["category"] = category, ["output"] = text });

    // ---------------------------------------------------------------- requêtes

    /// <summary>Traite une requête ; rend faux quand le client se déconnecte.</summary>
    private bool _Handle(JsonObject request)
    {
        var command = request["command"]?.GetValue<string>() ?? "";
        var arguments = request["arguments"] as JsonObject ?? new JsonObject();
        try
        {
            switch (command)
            {
                case "initialize":
                    _linesStartAt1 = arguments["linesStartAt1"]?.GetValue<bool>() ?? true;
                    _columnsStartAt1 = arguments["columnsStartAt1"]?.GetValue<bool>() ?? true;
                    _Respond(request, new JsonObject
                    {
                        ["supportsConfigurationDoneRequest"] = true,
                        ["supportsEvaluateForHovers"] = true,
                        ["supportsTerminateRequest"] = true,
                    });
                    break;
                case "launch":
                    _Launch(request, arguments);
                    break;
                case "setBreakpoints":
                    _SetBreakpoints(request, arguments);
                    break;
                case "setExceptionBreakpoints":
                    _Respond(request, new JsonObject { ["breakpoints"] = new JsonArray() });
                    break;
                case "configurationDone":
                    _Respond(request);
                    _Start();
                    break;
                case "threads":
                    _Respond(request, new JsonObject { ["threads"] = new JsonArray(new JsonObject { ["id"] = 1, ["name"] = "main" }) });
                    break;
                case "stackTrace":
                    _StackTrace(request);
                    break;
                case "scopes":
                    _Scopes(request, arguments);
                    break;
                case "variables":
                    _Variables(request, arguments);
                    break;
                case "evaluate":
                    _Evaluate(request, arguments);
                    break;
                case "continue":
                    _Resume(request, StepAction.Continue, new JsonObject { ["allThreadsContinued"] = true });
                    break;
                case "next":
                    _Resume(request, StepAction.StepOver);
                    break;
                case "stepIn":
                    _Resume(request, StepAction.StepIn);
                    break;
                case "stepOut":
                    _Resume(request, StepAction.StepOut);
                    break;
                case "pause":
                    _debugger.RequestPause();
                    _Respond(request);
                    break;
                case "terminate":
                case "disconnect":
                    _Respond(request);
                    return false;
                default:
                    _Fail(request, $"requête « {command} » non prise en charge");
                    break;
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _Fail(request, e.Message);
        }
        return true;
    }

    /// <summary>
    /// <c>launch</c> : lie le programme (<c>program</c> : un fichier <c>.rgl</c> ou un dossier de projet ; <c>args</c>, <c>stopOnEntry</c>, <c>cwd</c>). Les diagnostics
    /// d'une erreur de liaison sont écrits comme sortie d'erreur et la requête échoue.
    /// </summary>
    private void _Launch(JsonObject request, JsonObject arguments)
    {
        var program = arguments["program"]?.GetValue<string>();
        var workingDirectory = arguments["cwd"]?.GetValue<string>() ?? context.WorkingDirectory;
        var diagnostics = new DiagnosticBag();

        IrProgram? bound = null;
        if (program is not null)
        {
            var isFile = program.EndsWith(".rgl", StringComparison.OrdinalIgnoreCase);
            var project = RglProject.Load(isFile ? program : null, isFile ? null : program, workingDirectory, diagnostics);
            if (project is not null)
                bound = BuildPipeline.Run(project, context.CacheRoot, BuildOutput.Interpret, BuildProfile.Debug, context.Toolchain, diagnostics, context.Packages)?.Program;
        }
        else
        {
            diagnostics.Error("« program » manque : le fichier .rgl ou le dossier du projet à déboguer");
        }

        if (diagnostics.Items.Count > 0)
        {
            var text = new StringWriter();
            new DiagnosticRenderer(workingDirectory, false).Write(text, diagnostics.Items);
            _Output("stderr", text.ToString());
        }
        if (bound is null)
        {
            _Fail(request, "le programme ne se lie pas");
            _Event("terminated");
            return;
        }

        if (Interpreter.UnsupportedNative(bound) is { } native)
        {
            _Output("stderr", $"{native} : l'interpréteur ne sait pas l'exécuter.\n");
            _Fail(request, $"ce programme utilise {native}, que l'interpréteur ne sait pas exécuter");
            _Event("terminated");
            return;
        }

        _program = bound;
        _arguments = arguments["args"] is JsonArray array ? [.. array.Select(a => a!.GetValue<string>())] : [];
        _stopOnEntry = arguments["stopOnEntry"]?.GetValue<bool>() ?? false;
        _Respond(request);
        _Event("initialized");
    }

    private void _SetBreakpoints(JsonObject request, JsonObject arguments)
    {
        var path = arguments["source"]?["path"]?.GetValue<string>() ?? "";
        var lines = (arguments["breakpoints"] as JsonArray ?? [])
            .Select(b => _FromClientLine(b!["line"]!.GetValue<int>()))
            .ToList();
        _debugger.SetBreakpoints(path, lines);
        _Respond(request, new JsonObject
        {
            ["breakpoints"] = new JsonArray([.. lines.Select(l => (JsonNode)new JsonObject { ["verified"] = true, ["line"] = _ToClientLine(l) })]),
        });
    }

    private uint _FromClientLine(int line) => (uint)(_linesStartAt1 ? line : line + 1);

    private int _ToClientLine(uint line) => (int)(_linesStartAt1 ? line : line - 1);

    /// <summary>Lance le programme sur son fil, après <c>configurationDone</c> : les points d'arrêt sont alors tous posés.</summary>
    private void _Start()
    {
        if (_program is null) return;
        _debugger.StopOnEntry = _stopOnEntry;

        _programThread = new Thread(() =>
        {
            var code = 1;
            try
            {
                var interpreter = new Interpreter(_program, TextReader.Null, new EventWriter(this, "stdout"), new EventWriter(this, "stderr"), _arguments, _debugger);
                code = interpreter.Run();
            }
            catch (DebuggerAbortedException)
            {
            }
            catch (InterpreterUnsupportedException e)
            {
                _Output("stderr", $"erreur : {e.Message}\n");
            }
            catch (Exception e)
            {
                _Output("stderr", $"erreur interne de l'interpréteur : {e.Message}\n");
            }

            _Event("exited", new JsonObject { ["exitCode"] = code });
            _Event("terminated");
        }) { IsBackground = true };
        _programThread.Start();
    }

    /// <summary>Appelé sur le fil du programme à chaque arrêt : prévient le client et attend sa commande.</summary>
    private StepAction _OnStop(StopInfo info)
    {
        lock (_references) _references.Clear();
        _stop = info;
        _Event("stopped", new JsonObject
        {
            ["reason"] = info.Reason,
            ["threadId"] = 1,
            ["allThreadsStopped"] = true,
        });

        _resume.Wait();
        _stop = null;
        if (_terminating) throw new DebuggerAbortedException();
        return _nextAction;
    }

    private void _Resume(JsonObject request, StepAction action, JsonObject? body = null)
    {
        if (_stop is null)
        {
            _Fail(request, "le programme n'est pas arrêté");
            return;
        }
        _nextAction = action;
        _Respond(request, body);
        _resume.Release();
    }

    /// <summary>Arrête le programme s'il tourne encore : à l'arrêt il est réveillé pour se dérouler, sinon le prochain contrôle le coupe.</summary>
    private void _Terminate()
    {
        _terminating = true;
        _debugger.Abort();
        _resume.Release();
        _programThread?.Join(TimeSpan.FromSeconds(2));
    }

    // ---------------------------------------------------------------- pile et variables

    private void _StackTrace(JsonObject request)
    {
        var frames = new JsonArray();
        if (_stop is { } stop)
        {
            for (var i = 0; i < stop.Stack.Count; i++)
            {
                var frame = stop.Stack[i];
                var node = new JsonObject { ["id"] = i, ["name"] = frame.Name, ["line"] = 0, ["column"] = 0 };
                if (frame.Position is { } span)
                {
                    node["source"] = new JsonObject { ["name"] = Path.GetFileName(span.Source.Path), ["path"] = span.Source.Path };
                    node["line"] = _ToClientLine(span.StartPosition.Line.Value);
                    node["column"] = (int)span.StartPosition.Column.Value - (_columnsStartAt1 ? 0 : 1);
                }
                frames.Add(node);
            }
        }
        _Respond(request, new JsonObject { ["stackFrames"] = frames, ["totalFrames"] = frames.Count });
    }

    private int _Reference(Func<IReadOnlyList<DebugVariable>> variables)
    {
        lock (_references)
        {
            var id = ++_nextReference;
            _references[id] = variables;
            return id;
        }
    }

    private void _Scopes(JsonObject request, JsonObject arguments)
    {
        var scopes = new JsonArray();
        var id = arguments["frameId"]?.GetValue<int>() ?? 0;
        if (_stop is { } stop && id >= 0 && id < stop.Stack.Count)
        {
            var frame = stop.Stack[id];
            scopes.Add(new JsonObject { ["name"] = "Variables", ["variablesReference"] = _Reference(() => frame.Variables), ["expensive"] = false });
        }
        _Respond(request, new JsonObject { ["scopes"] = scopes });
    }

    private JsonObject _Describe(DebugVariable variable) => new()
    {
        ["name"] = variable.Name,
        ["value"] = variable.Value,
        ["type"] = variable.Type,
        ["variablesReference"] = variable.HasChildren ? _Reference(() => variable.Children) : 0,
    };

    private void _Variables(JsonObject request, JsonObject arguments)
    {
        var reference = arguments["variablesReference"]?.GetValue<int>() ?? 0;
        Func<IReadOnlyList<DebugVariable>>? variables;
        lock (_references) _references.TryGetValue(reference, out variables);
        _Respond(request, new JsonObject { ["variables"] = new JsonArray([.. (variables?.Invoke() ?? []).Select(v => (JsonNode)_Describe(v))]) });
    }

    /// <summary>
    /// <c>evaluate</c> : un nom de variable, avec des <c>.champ</c> et des <c>[rang]</c> (survol, console, espions). Une vraie expression n'est pas encore évaluée.
    /// </summary>
    private void _Evaluate(JsonObject request, JsonObject arguments)
    {
        var expression = (arguments["expression"]?.GetValue<string>() ?? "").Trim();
        var id = arguments["frameId"]?.GetValue<int>() ?? 0;
        if (_stop is not { } stop || id < 0 || id >= stop.Stack.Count)
        {
            _Fail(request, "le programme n'est pas arrêté");
            return;
        }

        var parts = System.Text.RegularExpressions.Regex.Matches(expression, @"[^.\[\]]+|\[\d+\]").Select(m => m.Value).ToList();
        var current = parts.Count == 0 ? null : stop.Stack[id].Variables.FirstOrDefault(v => v.Name == parts[0]);
        foreach (var part in parts.Skip(1))
        {
            var key = part;
            current = current?.Children.FirstOrDefault(c => c.Name == key);
        }

        if (current is null)
        {
            _Fail(request, $"« {expression} » n'est pas une variable visible ici");
            return;
        }
        _Respond(request, new JsonObject { ["result"] = current.Value, ["type"] = current.Type, ["variablesReference"] = current.HasChildren ? _Reference(() => current.Children) : 0 });
    }

    /// <summary>Une sortie du programme, envoyée au client en événements <c>output</c>.</summary>
    private sealed class EventWriter(DebugAdapter adapter, string category) : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value) => adapter._Output(category, value.ToString());

        public override void Write(string? value)
        {
            if (!string.IsNullOrEmpty(value)) adapter._Output(category, value);
        }
    }
}
