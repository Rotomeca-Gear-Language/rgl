using System.Text;
using Rgl.IR.Expressions;
using Rgl.IR.Types;
using Rgl.Text;

namespace Rgl.Interp;

internal sealed partial class Interpreter
{
    private bool _TryEvaluateAsyncIo(IrExpression expression, out object? result)
    {
        result = expression switch
        {
            IrAsyncFile file => _AsyncFile(file),
            IrAsyncSpawn spawn => _AsyncSpawn(spawn),
            _ => _Missing,
        };
        return !ReferenceEquals(result, _Missing);
    }

    /// <summary>
    /// Une promesse remplie par un travail que la boucle exécute à son tour, dans l'ordre des demandes (le pool du runtime ne le fait pas dans le fil de l'appelant) :
    /// l'effet n'a lieu qu'au moment où la boucle y arrive, par exemple à l'<c>await</c>.
    /// </summary>
    private RglPromise _Deferred(bool isVoid, Func<object?> work)
    {
        var promise = new RglPromise { IsVoid = isVoid, State = PromiseState.Suspended };
        var timer = new Timer(System.Diagnostics.Stopwatch.GetTimestamp(), _timerSequence++, promise, work);
        promise.Timer = timer;
        _timers.Add(timer);
        return promise;
    }

    /// <summary>Une <c>AsyncException</c> dont le genre est la variante donnée de <c>AsyncKind</c> (<c>IoError</c>, <c>Timeout</c>…).</summary>
    private object? _AsyncError(string kind, string message, SourceSpan span)
    {
        if (_program.AsyncException is not { } mold) return message;
        var error = new RglMold(mold);
        foreach (var field in mold.Fields)
        {
            error.Fields[field.Name] = field.Name switch
            {
                "message" => message,
                "where" => _Position(span),
                "kind" when field.Type is EnumType type => new RglEnum(type.Symbol, type.Symbol.Variants.First(v => v.Name == kind).Index),
                _ => _Zero(field.Type),
            };
        }
        return error;
    }

    private static object? _Failed(bool isVoid, object? error) => isVoid ? error : new RglResult(false, error);

    /// <summary><c>readAsync</c>, <c>readBytesAsync</c> et <c>writeAsync</c> : une lecture ou une écriture de fichier entier ; un échec est une <c>AsyncException</c> de genre <c>IoError</c>.</summary>
    private object? _AsyncFile(IrAsyncFile file)
    {
        var path = (string)_Evaluate(file.Path)!;
        var data = file.Text is { } text ? _Evaluate(text) : null;
        var isVoid = file.Promise.Value is PrimitiveType { Kind: PrimitiveKind.Void };
        var wantsBytes = file.Promise.Value is ArrayType;

        return _Deferred(isVoid, () =>
        {
            try
            {
                if (file.Text is not null)
                {
                    File.WriteAllBytes(path, data is string written ? Encoding.UTF8.GetBytes(written) : _ToArray(data));
                    return null;
                }

                var bytes = File.ReadAllBytes(path);
                if (wantsBytes) return new RglResult(true, _Bytes(bytes));
                var content = _strictUtf8.GetString(bytes);
                return new RglResult(true, content.Length > 0 && content[0] == '\uFEFF' ? content[1..] : content);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or DecoderFallbackException)
            {
                return _Failed(isVoid, _AsyncError("IoError", _IoMessage(e), file.Span));
            }
        });
    }

    /// <summary><c>spawnAsync</c> : le processus se lance quand la boucle y arrive ; un délai donne le genre <c>Timeout</c>, tout autre échec <c>IoError</c>.</summary>
    private object? _AsyncSpawn(IrAsyncSpawn spawn)
    {
        var executable = (string)_Evaluate(spawn.Executable)!;
        var arguments = spawn.Arguments.Select(a => (string)_Evaluate(a)!).ToList();
        var resultMold = ((MoldType)spawn.Promise.Value).Symbol;

        return _Deferred(false, () =>
        {
            var outcome = _RunProcess(executable, arguments, spawn.Options);
            return outcome.Failure is { } kind
                ? new RglResult(false, _AsyncError(kind == "Timeout" ? "Timeout" : "IoError", outcome.Message, spawn.Span))
                : new RglResult(true, _ProcessResult(resultMold, outcome));
        });
    }
}
