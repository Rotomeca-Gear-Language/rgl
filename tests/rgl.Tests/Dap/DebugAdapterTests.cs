using System.IO.Pipes;
using System.Text.Json.Nodes;
using Rgl.Cli;
using Rgl.Dap;
using Rgl.Lsp;

namespace Rgl.Tests.Dap;

/// <summary>Le serveur de débogage (<c>rgl debug</c>) piloté comme le ferait VS Code, par des messages DAP sur deux tubes.</summary>
public sealed class DebugAdapterTests : IDisposable
{
    // Lignes : doubler = 1-4, t = 6-10, le train = 12.
    private const string Source = """
        gear doubler(int n): int {
            int r: n * 2;
            return r;
        }

        gear t(): void {
            int a: 5;
            int b: doubler(a);
            `{b}` -> console;
        }

        !train |> t |> done;
        """;

    private readonly TempDirectory _directory = new();
    private readonly TempDirectory _cache = new();
    private readonly AnonymousPipeServerStream _toServer = new(PipeDirection.Out);
    private readonly AnonymousPipeServerStream _fromServer = new(PipeDirection.In);
    private readonly JsonRpcChannel _client;
    private readonly Task<int> _server;
    private readonly List<JsonObject> _received = [];
    private readonly string _file;
    private int _seq;

    public DebugAdapterTests()
    {
        _file = Path.Combine(_directory.Path, "main.rgl");
        File.WriteAllText(_file, Source);

        var serverInput = new AnonymousPipeClientStream(PipeDirection.In, _toServer.ClientSafePipeHandle);
        var serverOutput = new AnonymousPipeClientStream(PipeDirection.Out, _fromServer.ClientSafePipeHandle);
        var context = new CliContext(TextWriter.Null, TextWriter.Null, _directory.Path, _cache.Path);
        _server = Task.Run(() => new DebugAdapter(serverInput, serverOutput, context).Run());
        _client = new JsonRpcChannel(_fromServer, _toServer);
    }

    public void Dispose()
    {
        _toServer.Dispose();
        _fromServer.Dispose();
        _directory.Dispose();
        _cache.Dispose();
    }

    private int Send(string command, JsonObject? arguments = null)
    {
        var id = ++_seq;
        _client.Write(new JsonObject { ["seq"] = id, ["type"] = "request", ["command"] = command, ["arguments"] = arguments ?? new JsonObject() });
        return id;
    }

    /// <summary>Lit jusqu'à ce que <paramref name="match"/> reconnaisse un message ; les autres restent dans <see cref="_received"/>.</summary>
    private JsonObject ReadUntil(Func<JsonObject, bool> match)
    {
        var found = _received.FirstOrDefault(match);
        if (found is not null)
        {
            _received.Remove(found);
            return found;
        }
        while (ReadMessage() is { } message)
        {
            if (match(message)) return message;
            _received.Add(message);
        }
        throw new InvalidOperationException("le serveur s'est arrêté avant le message attendu");
    }

    /// <summary>Une lecture avec délai : un serveur qui n'écrit plus fait échouer le test au lieu de le figer.</summary>
    private JsonObject? ReadMessage()
    {
        var read = Task.Run(() => _client.Read());
        if (!read.Wait(TimeSpan.FromSeconds(20)))
            throw new TimeoutException("aucun message du serveur de débogage en 20 s ; reçus : " + string.Join(" ", _received.Select(m => m["event"] ?? m["command"])));
        return read.Result;
    }

    private JsonObject Request(string command, JsonObject? arguments = null)
    {
        var id = Send(command, arguments);
        var response = ReadUntil(m => m["type"]?.GetValue<string>() == "response" && m["request_seq"]!.GetValue<int>() == id);
        Assert.True(response["success"]!.GetValue<bool>(), $"{command} : {response["message"]}");
        return response["body"] as JsonObject ?? new JsonObject();
    }

    private JsonObject Event(string name) => ReadUntil(m => m["type"]?.GetValue<string>() == "event" && m["event"]?.GetValue<string>() == name);

    private void Launch(int[] lines, bool stopOnEntry = false)
    {
        Request("initialize", new JsonObject { ["adapterID"] = "rgl", ["linesStartAt1"] = true, ["columnsStartAt1"] = true });
        Request("launch", new JsonObject { ["program"] = _file, ["stopOnEntry"] = stopOnEntry });
        Event("initialized");
        Request("setBreakpoints", new JsonObject
        {
            ["source"] = new JsonObject { ["path"] = _file },
            ["breakpoints"] = new JsonArray([.. lines.Select(l => (JsonNode)new JsonObject { ["line"] = l })]),
        });
        Request("configurationDone");
    }

    private string Output()
    {
        var text = new System.Text.StringBuilder();
        foreach (var message in _received.Where(m => m["event"]?.GetValue<string>() == "output").ToList())
            text.Append(message["body"]!["output"]!.GetValue<string>());
        return text.ToString();
    }

    [Fact]
    public void Un_point_d_arret_arrete_le_programme_avec_sa_pile_et_ses_variables()
    {
        Launch([8]);

        var stopped = Event("stopped");
        Assert.Equal("breakpoint", stopped["body"]!["reason"]!.GetValue<string>());

        var frames = Request("stackTrace", new JsonObject { ["threadId"] = 1 })["stackFrames"]!.AsArray();
        Assert.Equal(["t", "train"], frames.Select(f => f!["name"]!.GetValue<string>()));
        Assert.Equal(8, frames[0]!["line"]!.GetValue<int>());
        Assert.Equal(_file, frames[0]!["source"]!["path"]!.GetValue<string>());

        var scope = Request("scopes", new JsonObject { ["frameId"] = 0 })["scopes"]![0]!;
        var variables = Request("variables", new JsonObject { ["variablesReference"] = scope["variablesReference"]!.GetValue<int>() })["variables"]!.AsArray();
        var a = variables.Single(v => v!["name"]!.GetValue<string>() == "a")!;
        Assert.Equal(("5", "int"), (a["value"]!.GetValue<string>(), a["type"]!.GetValue<string>()));

        Request("continue", new JsonObject { ["threadId"] = 1 });
        Event("terminated");
        Assert.Equal("10", Output());
        Request("disconnect");
    }

    [Fact]
    public void Le_pas_a_pas_avance_ligne_par_ligne_et_entre_dans_un_appel()
    {
        Launch([8]);
        Event("stopped");

        Request("stepIn", new JsonObject { ["threadId"] = 1 });
        var step = Event("stopped");
        Assert.Equal("step", step["body"]!["reason"]!.GetValue<string>());
        var frames = Request("stackTrace", new JsonObject { ["threadId"] = 1 })["stackFrames"]!.AsArray();
        Assert.Equal(["doubler", "t", "train"], frames.Select(f => f!["name"]!.GetValue<string>()));
        Assert.Equal(2, frames[0]!["line"]!.GetValue<int>());

        Request("stepOut", new JsonObject { ["threadId"] = 1 });
        Event("stopped");
        Assert.Equal(9, Request("stackTrace", new JsonObject { ["threadId"] = 1 })["stackFrames"]![0]!["line"]!.GetValue<int>());

        Request("next", new JsonObject { ["threadId"] = 1 });
        Event("stopped");
        Assert.Equal(12, Request("stackTrace", new JsonObject { ["threadId"] = 1 })["stackFrames"]![0]!["line"]!.GetValue<int>());

        Request("continue", new JsonObject { ["threadId"] = 1 });
        Event("terminated");
        Request("disconnect");
    }

    [Fact]
    public void Evaluer_un_nom_rend_la_valeur_et_un_nom_inconnu_echoue()
    {
        Launch([9]);
        Event("stopped");

        var body = Request("evaluate", new JsonObject { ["expression"] = "b", ["frameId"] = 0, ["context"] = "hover" });
        Assert.Equal("10", body["result"]!.GetValue<string>());

        var id = Send("evaluate", new JsonObject { ["expression"] = "inconnu", ["frameId"] = 0 });
        var failure = ReadUntil(m => m["request_seq"]?.GetValue<int>() == id);
        Assert.False(failure["success"]!.GetValue<bool>());

        Request("disconnect");
    }

    [Fact]
    public void Arreter_a_l_entree_s_arrete_sur_la_premiere_instruction()
    {
        Launch([], stopOnEntry: true);

        Assert.Equal("entry", Event("stopped")["body"]!["reason"]!.GetValue<string>());
        Assert.Equal(12, Request("stackTrace", new JsonObject { ["threadId"] = 1 })["stackFrames"]![0]!["line"]!.GetValue<int>());

        Request("disconnect");
        Assert.Equal(0, _server.Result);
    }

    [Fact]
    public void Un_programme_qui_ne_se_lie_pas_echoue_au_lancement_avec_ses_diagnostics()
    {
        File.WriteAllText(_file, "!train |> inconnu;");
        Request("initialize", new JsonObject());

        var id = Send("launch", new JsonObject { ["program"] = _file });
        var response = ReadUntil(m => m["request_seq"]?.GetValue<int>() == id);

        Assert.False(response["success"]!.GetValue<bool>());
        Assert.Contains("E035", Output() + string.Concat(_received.Where(m => m["event"]?.GetValue<string>() == "output").Select(m => m["body"]!["output"]!.GetValue<string>())));
        Request("disconnect");
    }

    [Fact]
    public void Se_deconnecter_pendant_un_arret_termine_le_programme()
    {
        Launch([8]);
        Event("stopped");

        Request("disconnect");

        Assert.Equal(0, _server.Result);
    }
}
