using System.Diagnostics;
using System.Text;
using Rgl.IR.Expressions;
using Rgl.IR.Statements;
using Rgl.IR.Symbols;
using Rgl.IR.Types;
using Rgl.Text;

namespace Rgl.Interp;

/// <summary>Un flux de fichier ouvert (<c>file</c>) : ses copies partagent le même fichier et la même position, il se ferme par <c>close()</c>.</summary>
internal sealed class RglStream(string path, FileOpenMode mode, FileStream? stream)
{
    /// <summary>Le chemin donné à l'ouverture.</summary>
    public string Path { get; } = path;

    /// <summary>Le mode d'ouverture.</summary>
    public FileOpenMode Mode { get; } = mode;

    /// <summary>Le fichier ; <see langword="null"/> une fois fermé.</summary>
    public FileStream? Stream { get; set; } = stream;
}

internal sealed partial class Interpreter
{
    private static readonly UTF8Encoding _strictUtf8 = new(false, true);

    private bool _TryEvaluateFiles(IrExpression expression, out object? result)
    {
        result = expression switch
        {
            IrReadFile read => _ReadFile(read),
            IrStringToBytes toBytes => _Bytes(Encoding.UTF8.GetBytes((string)_Evaluate(toBytes.Value)!)),
            IrBytesToString toText => _BytesToString(toText),
            IrOpenFile open => _OpenFile(open),
            IrFileOp op => _FileOperation(op),
            IrSpawn spawn => _Spawn(spawn),
            _ => _Missing,
        };
        return !ReferenceEquals(result, _Missing);
    }

    /// <summary>Des octets : un tableau d'entiers <c>ubyte</c>.</summary>
    private static List<object?> _Bytes(byte[] data) => [.. data.Select(b => (object?)(Int128)b)];

    private static byte[] _ToArray(object? bytes) => [.. ((List<object?>)bytes!).Select(b => (byte)(Int128)b!)];

    /// <summary>L'échec d'une lecture ou d'une écriture : un guard le rend en <c>IoError</c> (message, position, code 5 et chemin).</summary>
    private Exception _IoFailure(string message, string path, SourceSpan span)
    {
        var error = _MakeError(_program.IoError, message, span);
        if (error.Fields.ContainsKey("code")) error.Fields["code"] = (Int128)5;
        if (error.Fields.ContainsKey("path")) error.Fields["path"] = path;
        return new GuardFailureException(error);
    }

    private static string _IoMessage(Exception e) => e switch
    {
        FileNotFoundException or DirectoryNotFoundException => "fichier introuvable",
        UnauthorizedAccessException => "accès refusé",
        DecoderFallbackException => "le fichier n'est pas de l'UTF-8 valide",
        _ => e.Message,
    };

    private object? _ReadFile(IrReadFile read)
    {
        var path = (string)_Evaluate(read.Path)!;
        try
        {
            var data = File.ReadAllBytes(path);
            if (!read.IsText) return _Bytes(data);
            var text = _strictUtf8.GetString(data);
            return text.Length > 0 && text[0] == '﻿' ? text[1..] : text;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            throw _IoFailure(_IoMessage(e), path, read.Span);
        }
    }

    /// <summary>Écrit un texte ou des octets : le fichier est créé ou remplacé.</summary>
    private void _WriteFile(IrWriteFile write)
    {
        var value = _Evaluate(write.Value);
        var path = (string)_Evaluate(write.Path)!;
        try
        {
            File.WriteAllBytes(path, value is string text ? Encoding.UTF8.GetBytes(text) : _ToArray(value));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw _IoFailure(_IoMessage(e), path, write.Span);
        }
    }

    /// <summary><c>octets as string</c> : <c>null</c> si ce n'est pas de l'UTF-8 valide ; avec <c>as!</c> (forcé), l'échec du guard par une <c>CastError</c>.</summary>
    private object? _BytesToString(IrBytesToString convert)
    {
        var data = _ToArray(_Evaluate(convert.Value));
        try
        {
            return _strictUtf8.GetString(data);
        }
        catch (DecoderFallbackException)
        {
            if (!convert.IsForced) return null;
            const string reason = "les octets ne sont pas de l'UTF-8 valide";
            if (!_inGuard) throw new ProgramStopException(reason, convert.Span);
            throw new GuardFailureException(_MakeError(_program.CastError, reason, convert.Span, "", "string"));
        }
    }

    private object? _OpenFile(IrOpenFile open)
    {
        var path = (string)_Evaluate(open.Path)!;
        try
        {
            var mode = open.Mode switch
            {
                FileOpenMode.Read => FileMode.Open,
                FileOpenMode.Write => FileMode.Create,
                _ => FileMode.Append,
            };
            var access = open.Mode == FileOpenMode.Read ? FileAccess.Read : FileAccess.Write;
            return new RglStream(path, open.Mode, new FileStream(path, mode, access, FileShare.ReadWrite));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw _IoFailure(_IoMessage(e), path, open.Span);
        }
    }

    private object? _FileOperation(IrFileOp op)
    {
        var stream = (RglStream)_Evaluate(op.Target)!;
        if (op.Operation == FileOperation.Close)
        {
            stream.Stream?.Dispose();
            stream.Stream = null;
            return null;
        }
        if (stream.Stream is null) throw _IoFailure("le flux est fermé", stream.Path, op.Span);

        var reading = op.Operation is FileOperation.ReadLine or FileOperation.ReadBytes;
        if (reading != (stream.Mode == FileOpenMode.Read)) throw _IoFailure("le flux n'est pas ouvert pour cette opération", stream.Path, op.Span);

        switch (op.Operation)
        {
            case FileOperation.ReadLine:
            {
                var line = new List<byte>();
                int next;
                var any = false;
                while ((next = stream.Stream.ReadByte()) >= 0)
                {
                    any = true;
                    if (next == '\n') break;
                    line.Add((byte)next);
                }
                if (!any) return null;
                if (line.Count > 0 && line[^1] == '\r') line.RemoveAt(line.Count - 1);
                try { return _strictUtf8.GetString([.. line]); }
                catch (DecoderFallbackException) { throw _IoFailure("le fichier n'est pas de l'UTF-8 valide", stream.Path, op.Span); }
            }
            case FileOperation.ReadBytes:
            {
                var count = (int)(Int128)_Evaluate(op.Argument!)!;
                var buffer = new byte[count];
                var read = stream.Stream.Read(buffer, 0, count);
                return _Bytes(buffer[..read]);
            }
            default:
            {
                var value = _Evaluate(op.Argument!);
                var data = value is string text ? Encoding.UTF8.GetBytes(text) : _ToArray(value);
                stream.Stream.Write(data);
                stream.Stream.Flush();
                return null;
            }
        }
    }

    /// <summary>
    /// <c>spawn "programme" "arg"…</c> : le programme est lancé, attendu, et le résultat est <c>ok(ProcessResult)</c> ou <c>err(SpawnError)</c>. Un programme RGL ne
    /// relance pas <c>rgl</c>.
    /// </summary>
    private object? _Spawn(IrSpawn spawn)
    {
        var executable = (string)_Evaluate(spawn.Executable)!;
        var arguments = spawn.Arguments.Select(a => (string)_Evaluate(a)!).ToList();
        var result = (ResultType)spawn.Type;
        var outcome = _RunProcess(executable, arguments, spawn.Options);

        if (outcome.Failure is { } kind)
        {
            var failure = ((MoldType)result.Error).Symbol;
            var error = new RglMold(failure);
            foreach (var field in failure.Fields)
                error.Fields[field.Name] = field.Name == "kind" && field.Type is EnumType type
                    ? new RglEnum(type.Symbol, type.Symbol.Variants.First(v => v.Name == kind).Index)
                    : field.Name == "message" ? outcome.Message : _Zero(field.Type);
            return new RglResult(false, error);
        }
        return new RglResult(true, _ProcessResult(((MoldType)result.Value).Symbol, outcome));
    }

    /// <summary>Ce qu'un processus a donné : un échec (<c>ExecNotFound</c>, <c>PermissionDenied</c>, <c>Timeout</c>, <c>IoError</c>) et son message, ou son code de sortie et ses sorties.</summary>
    private sealed record ProcessOutcome(string? Failure, string Message, int ExitCode, string Output, string Error);

    private RglMold _ProcessResult(MoldSymbol mold, ProcessOutcome outcome)
    {
        var value = new RglMold(mold);
        foreach (var field in mold.Fields)
        {
            value.Fields[field.Name] = field.Name switch
            {
                "exitCode" => (Int128)outcome.ExitCode,
                "stdout" => outcome.Output,
                "stderr" => outcome.Error,
                _ => _Zero(field.Type),
            };
        }
        return value;
    }

    /// <summary>Lance le programme, l'attend (jusqu'au délai) et rend ce qu'il a écrit. Un programme RGL ne relance pas <c>rgl</c>.</summary>
    private static ProcessOutcome _RunProcess(string executable, List<string> arguments, SpawnOptions options)
    {
        var name = Path.GetFileName(executable).ToLowerInvariant();
        if (name is "rgl" or "rgl.exe")
            return new ProcessOutcome("PermissionDenied", "un programme RGL ne relance pas rgl : cette décision reste à l'humain", 0, "", "");

        var start = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = options.Output != SpawnOutput.Inherit,
            RedirectStandardError = options.Error != SpawnOutput.Inherit,
            RedirectStandardInput = true,
            UseShellExecute = false,
            WorkingDirectory = options.WorkingDirectory ?? "",
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        foreach (var (key, value) in options.Environment) start.Environment[key] = value;

        Process process;
        try
        {
            process = Process.Start(start)!;
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            return new ProcessOutcome(e.NativeErrorCode is 2 or 3 ? "ExecNotFound" : e.NativeErrorCode == 5 ? "PermissionDenied" : "IoError", e.Message, 0, "", "");
        }

        using (process)
        {
            process.StandardInput.Close();
            var output = options.Output == SpawnOutput.Inherit ? null : process.StandardOutput.ReadToEndAsync();
            var error = options.Error == SpawnOutput.Inherit ? null : process.StandardError.ReadToEndAsync();
            if (options.TimeoutMs > 0 && !process.WaitForExit((int)options.TimeoutMs))
            {
                process.Kill(true);
                return new ProcessOutcome("Timeout", $"le programme ne s'est pas terminé en {options.TimeoutMs} ms", 0, "", "");
            }
            process.WaitForExit();
            return new ProcessOutcome(null, "", process.ExitCode,
                options.Output == SpawnOutput.Pipe && output is not null ? output.Result : "",
                options.Error == SpawnOutput.Pipe && error is not null ? error.Result : "");
        }
    }
}
