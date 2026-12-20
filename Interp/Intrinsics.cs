using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Rgl.IR.Symbols;

namespace Rgl.Interp;

/// <summary>Ce que les équivalents C# d'un bloc C++ de la std peuvent toucher : l'entrée, l'erreur et les arguments du programme.</summary>
/// <param name="Input">D'où <c>readAll</c> lit.</param>
/// <param name="Error">Où <c>writeStderr</c> écrit.</param>
/// <param name="Arguments">Les arguments du programme.</param>
internal sealed record IntrinsicContext(TextReader Input, TextWriter Error, IReadOnlyList<string> Arguments);

/// <summary>Le programme appelle <c>exit</c> : il s'arrête avec ce code, sans abort.</summary>
/// <param name="code">Le code de sortie.</param>
internal sealed class ProgramExitException(int code) : Exception("exit")
{
    /// <summary>Le code de sortie.</summary>
    public int Code { get; } = code;
}

/// <summary>
/// Les blocs <c>cpp { … }</c> de la std, que l'interpréteur ne peut pas compiler, remplacés par leur équivalent C#. Un bloc se reconnaît à son texte exact
/// (<see cref="Normalize"/>) : si la std change un bloc, il n'a plus d'équivalent et le programme est refusé, au lieu de s'exécuter autrement que compilé.
/// Les chaînes sont lues en caractères Unicode comme le runtime (les octets UTF-8 d'une <c>string</c>) ; les erreurs de domaine donnent les mêmes valeurs que le C++.
/// </summary>
internal static partial class Intrinsics
{
    /// <summary>Le texte d'un bloc sans ses <c>#include</c>, espaces réduits à un.</summary>
    public static string Normalize(string block)
    {
        var lines = block.Split('\n').Select(l => l.Trim()).Where(l => !l.StartsWith("#include", StringComparison.Ordinal));
        return Regex.Replace(string.Join(' ', lines), @"\s+", " ").Trim();
    }

    /// <summary>L'équivalent du bloc C++ de ce gear natif, ou <see langword="null"/> s'il n'y en a pas.</summary>
    public static Func<IntrinsicContext, object?[], object?>? Find(GearSymbol symbol)
    {
        if (symbol.InlineCpp is not { } block) return null;
        return _names.TryGetValue(Normalize(block.Text), out var name) && _implementations.TryGetValue(name, out var implementation) ? implementation : null;
    }

    private static byte[] _Utf8(object? text) => Encoding.UTF8.GetBytes((string)text!);

    private static string _Text(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    private static bool _Continuation(byte b) => (b & 0xC0) == 0x80;

    /// <summary>Le rang en caractères d'un décalage en octets.</summary>
    private static long _RankOf(byte[] text, int offset)
    {
        long rank = 0;
        for (var i = 0; i < offset; i++) if (!_Continuation(text[i])) rank++;
        return rank;
    }

    private static int _ByteAfter(byte[] text, int rank)
    {
        var offset = 0;
        for (var r = 0; r < rank && offset < text.Length; r++)
        {
            offset++;
            while (offset < text.Length && _Continuation(text[offset])) offset++;
        }
        return offset;
    }

    private static int _Find(byte[] text, byte[] what, int from = 0, bool last = false)
    {
        if (last)
        {
            for (var i = text.Length - what.Length; i >= 0; i--)
                if (text.AsSpan(i, what.Length).SequenceEqual(what)) return i;
            return -1;
        }
        var found = text.AsSpan(from).IndexOf(what);
        return found < 0 ? -1 : found + from;
    }

    private static string _Substring(string s, long start, long stop)
    {
        var bytes = _Utf8(s);
        var n = _RankOf(bytes, bytes.Length);
        var from0 = start < 0 ? start + n : start;
        var to0 = stop < 0 ? stop + n : stop;
        var from = from0 < 0 ? 0 : from0 > n ? n : from0;
        var to = to0 < from ? from : to0 > n ? n : to0;
        if (from == to) return "";
        var a = _ByteAfter(bytes, (int)from);
        var b = a + _ByteAfter(bytes[a..], (int)(to - from));
        return _Text(bytes[a..b]);
    }

    private static object? _Split(string s, string separator)
    {
        if (separator.Length == 0) return new List<object?> { s };
        var text = _Utf8(s);
        var cut = _Utf8(separator);
        var parts = new List<object?>();
        var start = 0;
        for (var found = _Find(text, cut); found >= 0; found = _Find(text, cut, start))
        {
            parts.Add(_Text(text[start..found]));
            start = found + cut.Length;
        }
        parts.Add(_Text(text[start..]));
        return parts;
    }

    private static string _Reverse(string s)
    {
        var runes = s.EnumerateRunes().ToList();
        runes.Reverse();
        return string.Concat(runes.Select(r => r.ToString()));
    }

    private static string _AsciiCase(string s, bool upper) =>
        string.Create(s.Length, (s, upper), static (target, state) =>
        {
            for (var i = 0; i < state.s.Length; i++)
            {
                var c = state.s[i];
                target[i] = state.upper ? (c is >= 'a' and <= 'z' ? (char)(c - 32) : c) : (c is >= 'A' and <= 'Z' ? (char)(c + 32) : c);
            }
        });


    private static byte[] _Bytes(object? array) => [.. ((List<object?>)array!).Select(b => (byte)(Int128)b!)];

    /// <summary>Un texte de formulaire ou d'adresse : <c>+</c> est une espace, <c>%XX</c> un octet ; <see langword="null"/> si un <c>%</c> est mal formé ou si le résultat n'est pas de l'UTF-8 valide.</summary>
    private static object? _UrlDecode(string text)
    {
        var bytes = new List<byte>();
        var source = Encoding.UTF8.GetBytes(text);
        for (var i = 0; i < source.Length; i++)
        {
            if (source[i] == '+') bytes.Add((byte)' ');
            else if (source[i] == '%')
            {
                if (i + 2 >= source.Length || !Uri.IsHexDigit((char)source[i + 1]) || !Uri.IsHexDigit((char)source[i + 2])) return null;
                bytes.Add(Convert.ToByte(((char)source[i + 1]).ToString() + (char)source[i + 2], 16));
                i += 2;
            }
            else bytes.Add(source[i]);
        }
        try { return new UTF8Encoding(false, true).GetString([.. bytes]); }
        catch (DecoderFallbackException) { return null; }
    }

    /// <summary>Les mots d'un texte : lettres, chiffres, <c>_</c> et tout octet non ASCII ; une apostrophe ou un tiret entre deux caractères de mot reste dans le mot.</summary>
    private static object? _SplitWords(string text)
    {
        var view = Encoding.UTF8.GetBytes(text);
        static bool IsWord(byte c) => c >= 0x80 || c is >= (byte)'0' and <= (byte)'9' or >= (byte)'a' and <= (byte)'z' or >= (byte)'A' and <= (byte)'Z' || c == '_';
        var result = new List<object?>();
        var start = 0;
        var inside = false;
        for (var i = 0; i <= view.Length; i++)
        {
            var word = i < view.Length && IsWord(view[i]);
            if (i < view.Length && !word && inside && (view[i] == '\'' || view[i] == '-') && i + 1 < view.Length && IsWord(view[i + 1])) word = true;
            if (word && !inside)
            {
                start = i;
                inside = true;
            }
            if (!word && inside)
            {
                result.Add(Encoding.UTF8.GetString(view, start, i - start));
                inside = false;
            }
        }
        return result;
    }

    /// <summary>Remplace chaque <c>{{ nom }}</c> dont le nom est connu par sa valeur ; un nom inconnu reste tel quel.</summary>
    private static string _FillTemplate(string text, List<string> names, List<string> replacements)
    {
        var view = text;
        var output = new StringBuilder();
        var i = 0;
        while (i < view.Length)
        {
            if (view[i] == '{' && i + 1 < view.Length && view[i + 1] == '{')
            {
                var close = view.IndexOf("}}", i + 2, StringComparison.Ordinal);
                if (close >= 0)
                {
                    var name = view[(i + 2)..close].Trim(' ', '\t');
                    var k = names.IndexOf(name);
                    if (k >= 0)
                    {
                        output.Append(replacements[k]);
                        i = close + 2;
                        continue;
                    }
                }
            }
            output.Append(view[i]);
            i++;
        }
        return output.ToString();
    }

    private static object? _Number(long value) => (Int128)value;

    private static readonly Dictionary<string, Func<IntrinsicContext, object?[], object?>> _implementations = new(StringComparer.Ordinal)
    {
        ["textLower"] = (_, a) => _AsciiCase((string)a[0]!, false),
        ["textUpper"] = (_, a) => _AsciiCase((string)a[0]!, true),
        ["textReverse"] = (_, a) => _Reverse((string)a[0]!),
        ["textRepeat"] = (_, a) => string.Concat(Enumerable.Repeat((string)a[0]!, (int)(Int128)a[1]!)),
        ["textSplit"] = (_, a) => _Split((string)a[0]!, (string)a[1]!),
        ["textSubstring"] = (_, a) => _Substring((string)a[0]!, (long)(Int128)a[1]!, (long)(Int128)a[2]!),
        ["textIndexOf"] = (_, a) =>
        {
            var text = _Utf8(a[0]);
            var found = _Find(text, _Utf8(a[1]));
            return found < 0 ? null : _Number(_RankOf(text, found));
        },
        ["textLastIndexOf"] = (_, a) =>
        {
            var text = _Utf8(a[0]);
            var found = _Find(text, _Utf8(a[1]), last: true);
            return found < 0 ? null : _Number(_RankOf(text, found));
        },
        ["textReplace"] = (_, a) => ((string)a[1]!).Length == 0 ? a[0] : ((string)a[0]!).Replace((string)a[1]!, (string)a[2]!, StringComparison.Ordinal),
        ["textJoin"] = (_, a) => string.Join((string)a[1]!, ((List<object?>)a[0]!).Cast<string>()),

        ["sqrt"] = (_, a) => Math.Sqrt((double)a[0]!),
        ["cbrt"] = (_, a) => Math.Cbrt((double)a[0]!),
        ["hypot"] = (_, a) => double.Hypot((double)a[0]!, (double)a[1]!),
        ["powDD"] = (_, a) => Math.Pow((double)a[0]!, (double)a[1]!),
        ["powDI"] = (_, a) => Math.Pow((double)a[0]!, (double)(Int128)a[1]!),
        ["powII"] = (_, a) =>
        {
            // Le C++ calcule en int 32 bits : le résultat se réduit modulo 2^32, comme le matériel.
            var result = 1L;
            var b = (long)(Int128)a[0]!;
            var e = (ulong)(Int128)a[1]!;
            while (e != 0)
            {
                if ((e & 1) != 0) result = (int)(result * b);
                e >>= 1;
                if (e != 0) b = (int)(b * b);
            }
            return (Int128)(int)result;
        },
        ["sinh"] = (_, a) => Math.Sinh((double)a[0]!),
        ["cosh"] = (_, a) => Math.Cosh((double)a[0]!),
        ["tanh"] = (_, a) => Math.Tanh((double)a[0]!),
        ["asinh"] = (_, a) => Math.Asinh((double)a[0]!),
        ["exp2"] = (_, a) => Math.Pow(2, (double)a[0]!),
        ["isFinite"] = (_, a) => double.IsFinite((double)a[0]!),
        ["isInf"] = (_, a) => double.IsInfinity((double)a[0]!),
        ["isNan"] = (_, a) => double.IsNaN((double)a[0]!),
        ["popCount"] = (_, a) => (Int128)System.Numerics.BitOperations.PopCount((ulong)(long)(Int128)a[0]!),
        ["floorMod"] = (_, a) =>
        {
            long x = (long)(Int128)a[0]!, y = (long)(Int128)a[1]!;
            if (y == 0 || y == -1) return (Int128)0;
            var r = x % y;
            return (Int128)(r != 0 && (r < 0) != (y < 0) ? r + y : r);
        },
        ["floorDiv"] = (_, a) =>
        {
            long x = (long)(Int128)a[0]!, y = (long)(Int128)a[1]!;
            if (y == 0) return (Int128)0;
            if (y == -1) return (Int128)(x == long.MinValue ? long.MinValue : -x);
            var q = x / y;
            if (x % y != 0 && (x < 0) != (y < 0)) --q;
            return (Int128)q;
        },
        ["ceilDiv"] = (_, a) =>
        {
            long x = (long)(Int128)a[0]!, y = (long)(Int128)a[1]!;
            if (y == 0) return (Int128)0;
            if (y == -1) return (Int128)(x == long.MinValue ? long.MinValue : -x);
            var q = x / y;
            if (x % y != 0 && (x < 0) == (y < 0)) ++q;
            return (Int128)q;
        },

        ["readAll"] = (c, _) => c.Input.ReadToEnd(),
        ["writeStderr"] = (c, a) =>
        {
            c.Error.Write((string)a[0]!);
            c.Error.Flush();
            return null;
        },
        ["arguments"] = (c, _) => c.Arguments.Cast<object?>().ToList(),
        ["cpuCount"] = (_, _) => (Int128)Math.Max(1, Environment.ProcessorCount),
        ["exit"] = (_, a) => throw new ProgramExitException((int)(Int128)a[0]!),
        ["steadyNow"] = (_, _) => (Int128)(System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency),
        ["terminalInput"] = (_, _) => !Console.IsInputRedirected,
        ["terminalOutput"] = (_, _) => !Console.IsOutputRedirected,
        ["enableAnsi"] = (_, _) => !Console.IsOutputRedirected,
        ["terminalColumns"] = (_, _) => (Int128)80,
        ["terminalRows"] = (_, _) => (Int128)24,

        ["bitsToFloat"] = (_, a) => (double)BitConverter.UInt32BitsToSingle((uint)(Int128)a[0]!),
        ["bitsToDouble"] = (_, a) => BitConverter.UInt64BitsToDouble((ulong)(Int128)a[0]!),
        ["doubleToBits"] = (_, a) => (Int128)BitConverter.DoubleToUInt64Bits((double)a[0]!),
        ["asInt64"] = (_, a) => (Int128)unchecked((long)(ulong)(Int128)a[0]!),
        ["asUint64"] = (_, a) => (Int128)unchecked((ulong)(long)(Int128)a[0]!),
        ["base64Encode"] = (_, a) => Convert.ToBase64String(_Bytes(a[0])),
        ["hexEncode"] = (_, a) => Convert.ToHexStringLower(_Bytes(a[0])),
        ["hexDecode"] = (_, a) =>
        {
            var text = (string)a[0]!;
            if (text.Length % 2 != 0 || !text.All(Uri.IsHexDigit)) return null;
            return Convert.FromHexString(text).Select(b => (object?)(Int128)b).ToList();
        },
        ["urlDecode"] = (_, a) => _UrlDecode((string)a[0]!),
        ["splitWords"] = (_, a) => _SplitWords((string)a[0]!),
        ["fillTemplate"] = (_, a) => _FillTemplate((string)a[0]!, ((List<object?>)a[1]!).Cast<string>().ToList(), ((List<object?>)a[2]!).Cast<string>().ToList()),
        ["sha256Hex"] = (_, a) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(_Bytes(a[0]))),
        ["hmacSha256Hex"] = (_, a) => Convert.ToHexStringLower(System.Security.Cryptography.HMACSHA256.HashData(_Bytes(a[0]), _Bytes(a[1]))),
        ["sha1Hex"] = (_, a) => Convert.ToHexStringLower(System.Security.Cryptography.SHA1.HashData(_Bytes(a[0]))),
        ["md5Hex"] = (_, a) => Convert.ToHexStringLower(System.Security.Cryptography.MD5.HashData(_Bytes(a[0]))),
        ["uuid4"] = (_, _) => Guid.NewGuid().ToString("D"),
        ["randomBytes"] = (_, a) => System.Security.Cryptography.RandomNumberGenerator.GetBytes((int)(Int128)a[0]!).Select(b => (object?)(Int128)b).ToList(),
        ["platform"] = (_, _) => OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : OperatingSystem.IsLinux() ? "linux" : "unknown",
        ["isPrime"] = (_, a) =>
        {
            var n = (ulong)(Int128)a[0]!;
            if (n < 2) return false;
            if (n < 4) return true;
            if (n % 2 == 0 || n % 3 == 0) return false;
            for (ulong i = 5; i <= n / i; i += 6) if (n % i == 0 || n % (i + 2) == 0) return false;
            return true;
        },
        ["sortedDoubles"] = (_, a) => ((List<object?>)a[0]!).Cast<double>().Order().Cast<object?>().ToList(),
        ["readPassword"] = (c, _) => c.Input.ReadLine() ?? "",
        ["stripMarks"] = (_, a) => string.Concat(((string)a[0]!).Normalize(NormalizationForm.FormD).Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)),
        ["localOffset"] = (_, a) =>
        {
            var instant = DateTimeOffset.FromUnixTimeMilliseconds((long)(Int128)a[0]!);
            return (Int128)(long)TimeZoneInfo.Local.GetUtcOffset(instant).TotalMilliseconds;
        },
        ["executablePath"] = (_, _) => Environment.ProcessPath,
        ["unicodeNormalize"] = (_, a) => ((string)a[0]!).Normalize((int)(Int128)a[1]! switch
        {
            0 => NormalizationForm.FormC,
            1 => NormalizationForm.FormD,
            2 => NormalizationForm.FormKC,
            _ => NormalizationForm.FormKD,
        }),
    };
}
