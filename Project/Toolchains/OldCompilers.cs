using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Rgl.Diagnostics;

namespace Rgl.Project.Toolchains;

/// <summary>Une version d'un ancien compilateur publiée sur les releases du dépôt : son archive et le fichier d'empreintes qui l'accompagne.</summary>
/// <param name="Version">La version exacte (majeure, mineure et patch).</param>
/// <param name="ArchiveName">Le nom de l'archive, tel qu'écrit dans le fichier d'empreintes.</param>
/// <param name="ArchiveUrl">Où télécharger l'archive.</param>
/// <param name="FingerprintsUrl">Où télécharger le fichier d'empreintes SHA-256.</param>
internal sealed record ToolchainRelease(RglVersion Version, string ArchiveName, string ArchiveUrl, string FingerprintsUrl);

/// <summary>Le résultat de la recherche d'une release : elle, ou la raison pour laquelle on ne l'a pas.</summary>
internal sealed record ToolchainFind(ToolchainRelease? Release, string? Error);

/// <summary>D'où viennent les anciens compilateurs ; les tests y mettent une source figée.</summary>
internal interface IToolchainSource
{
    /// <summary>La dernière release de la majeure et de la mineure demandées, pour une plateforme (<c>win-x64</c>, <c>linux-x64</c>…).</summary>
    ToolchainFind Find(RglVersion requirement, string platform);

    /// <summary>Télécharge <paramref name="url"/> dans <paramref name="destination"/>.</summary>
    /// <returns>Le message d'erreur, ou <see langword="null"/> si le fichier est écrit.</returns>
    string? Download(string url, string destination);
}

/// <summary>Lance un compilateur installé ailleurs avec les arguments de l'utilisateur ; les tests y mettent un faux.</summary>
internal interface ICompilerLauncher
{
    /// <summary>Lance <paramref name="executable"/> en lui laissant l'entrée et les sorties du terminal, et attend sa fin.</summary>
    /// <returns>Son code de sortie.</returns>
    int Run(string executable, IReadOnlyList<string> arguments, string workingDirectory);
}

/// <summary>Le lanceur du système.</summary>
internal sealed class ProcessCompilerLauncher : ICompilerLauncher
{
    /// <inheritdoc/>
    public int Run(string executable, IReadOnlyList<string> arguments, string workingDirectory)
    {
        var start = new System.Diagnostics.ProcessStartInfo(executable) { WorkingDirectory = workingDirectory, UseShellExecute = false };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = System.Diagnostics.Process.Start(start) ?? throw new InvalidOperationException($"« {executable} » n'a pas pu être lancé");
        process.WaitForExit();
        return process.ExitCode;
    }
}

/// <summary>Les releases GitHub du dépôt du compilateur : une archive <c>rgl-A.a.N-plateforme.zip</c> et un fichier <c>SHA256SUMS.txt</c> par version.</summary>
internal sealed class HttpToolchainSource : IToolchainSource
{
    /// <summary>Le dépôt des releases (à confirmer à la première publication).</summary>
    public const string Repository = "Rotomeca-Gear-Language/rgl";

    /// <summary>Taille maximale d'une archive, en octets.</summary>
    public const long MaxBytes = 500L * 1024 * 1024;

    private readonly HttpClient _client;

    /// <param name="handler">Remplace la connexion réelle, pour les tests.</param>
    public HttpToolchainSource(HttpMessageHandler? handler = null)
    {
        _client = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        _client.Timeout = TimeSpan.FromMinutes(10);
        _client.DefaultRequestHeaders.UserAgent.ParseAdd("rgl");
        _client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    /// <summary>La plateforme de cette machine, comme dans le nom des archives.</summary>
    public static string CurrentPlatform()
    {
        var system = OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "macos" : "linux";
        var architecture = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        return $"{system}-{architecture}";
    }

    /// <inheritdoc/>
    public ToolchainFind Find(RglVersion requirement, string platform)
    {
        try
        {
            using var response = _client.GetAsync($"https://api.github.com/repos/{Repository}/releases?per_page=100").GetAwaiter().GetResult();
            if (!response.IsSuccessStatusCode) return new ToolchainFind(null, $"GitHub a répondu {(int)response.StatusCode} ({response.ReasonPhrase})");

            using var document = JsonDocument.Parse(response.Content.ReadAsStream());
            ToolchainRelease? best = null;
            foreach (var release in document.RootElement.EnumerateArray())
            {
                var tag = release.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() : null;
                if (tag is null || !RglVersion.TryParse(tag.TrimStart('v'), out var version)) continue;
                if (version.Security || version.Beta is not null || version.Patch is null || version.Major != requirement.Major || version.Minor != requirement.Minor) continue;
                if (best is not null && best.Version.Patch >= version.Patch) continue;

                var archiveName = $"rgl-{version}-{platform}.zip";
                string? archive = null, fingerprints = null;
                if (release.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                    foreach (var asset in assets.EnumerateArray())
                    {
                        var name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
                        var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                        if (name == archiveName) archive = url;
                        else if (name == OldCompiler.FingerprintsName) fingerprints = url;
                    }
                if (archive is not null && fingerprints is not null) best = new ToolchainRelease(version, archiveName, archive, fingerprints);
            }
            return best is null
                ? new ToolchainFind(null, $"aucune release {requirement} pour {platform} dans {Repository}")
                : new ToolchainFind(best, null);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or InvalidOperationException or JsonException)
        {
            return new ToolchainFind(null, $"les releases de {Repository} n'ont pas pu être lues : {e.Message}");
        }
    }

    /// <inheritdoc/>
    public string? Download(string url, string destination)
    {
        if (!url.StartsWith("https://", StringComparison.Ordinal)) return $"adresse refusée (HTTPS seulement) : {url}";
        try
        {
            using var response = _client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
            if (!response.IsSuccessStatusCode) return $"téléchargement refusé : {(int)response.StatusCode} ({response.ReasonPhrase})";
            if (response.Content.Headers.ContentLength > MaxBytes) return "le fichier dépasse 500 Mo";

            using var input = response.Content.ReadAsStream();
            using var output = File.Create(destination);
            var buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > MaxBytes) return "le fichier dépasse 500 Mo";
                output.Write(buffer, 0, read);
            }
            return null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or InvalidOperationException)
        {
            return $"téléchargement impossible : {e.Message}";
        }
    }
}

/// <summary>
/// Les anciens compilateurs : récupérés sur les releases, vérifiés par leur empreinte SHA-256 et rangés dans <c>&lt;cache&gt;/toolchains/&lt;A.c&gt;/</c>
/// (donc comptés et vidés par <c>rgl cache</c>). Rien n'est téléchargé sans que l'appelant ait demandé la permission à l'utilisateur.
/// </summary>
internal static class OldCompiler
{
    /// <summary>Le nom du fichier d'empreintes d'une release : une ligne « empreinte  archive » par archive.</summary>
    public const string FingerprintsName = "SHA256SUMS.txt";

    /// <summary>Plafond de ce qui peut être extrait d'une archive, en octets.</summary>
    private const long MaxExtractedBytes = 1024L * 1024 * 1024;

    /// <summary>Le nom de l'exécutable du compilateur sur cette machine.</summary>
    public static string ExecutableName => OperatingSystem.IsWindows() ? "rgl.exe" : "rgl";

    /// <summary>Le dossier où le compilateur de <paramref name="requirement"/> est rangé.</summary>
    public static string DirectoryFor(string cacheRoot, RglVersion requirement) => Path.Combine(cacheRoot, "toolchains", requirement.ToString());

    /// <summary>L'exécutable du compilateur de <paramref name="requirement"/> s'il est déjà installé, sinon <see langword="null"/>.</summary>
    public static string? Installed(string cacheRoot, RglVersion requirement)
    {
        var executable = Path.Combine(DirectoryFor(cacheRoot, requirement), ExecutableName);
        return File.Exists(executable) ? executable : null;
    }

    /// <summary>
    /// Récupère, vérifie et installe le compilateur de <paramref name="requirement"/> s'il n'est pas déjà là.
    /// </summary>
    /// <returns>Son exécutable, ou <see langword="null"/> (et une erreur E167) s'il n'a pas pu être installé.</returns>
    public static string? Ensure(RglVersion requirement, string cacheRoot, IToolchainSource source, string platform, DiagnosticBag diagnostics)
    {
        if (Installed(cacheRoot, requirement) is { } installed) return installed;

        var find = source.Find(requirement, platform);
        if (find.Release is not { } release)
        {
            diagnostics.Error($"le compilateur {requirement} est introuvable : {find.Error}", code: DiagnosticCodes.OldCompiler);
            return null;
        }

        var work = Path.Combine(cacheRoot, "toolchains", $".telechargement-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(work);
            var archive = Path.Combine(work, "archive.zip");
            var fingerprints = Path.Combine(work, FingerprintsName);
            var downloadError = source.Download(release.FingerprintsUrl, fingerprints) ?? source.Download(release.ArchiveUrl, archive);
            if (downloadError is not null)
            {
                diagnostics.Error($"le compilateur {release.Version} n'a pas pu être téléchargé : {downloadError}", code: DiagnosticCodes.OldCompiler);
                return null;
            }

            var expected = ParseFingerprints(File.ReadAllText(fingerprints));
            if (!expected.TryGetValue(release.ArchiveName, out var wanted))
            {
                diagnostics.Error($"{FingerprintsName} ne donne pas l'empreinte de {release.ArchiveName} : l'archive n'est pas installée", code: DiagnosticCodes.OldCompiler);
                return null;
            }
            var actual = Hash(archive);
            if (!string.Equals(actual, wanted, StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Error($"l'empreinte SHA-256 de {release.ArchiveName} ne correspond pas à celle publiée (attendue {wanted}, reçue {actual}) : l'archive n'est pas installée", code: DiagnosticCodes.OldCompiler);
                return null;
            }

            var staging = Path.Combine(work, "contenu");
            if (_Extract(archive, staging) is { } extractError)
            {
                diagnostics.Error($"l'archive {release.ArchiveName} est refusée : {extractError}", code: DiagnosticCodes.OldCompiler);
                return null;
            }

            // Une archive peut tout ranger dans un dossier unique.
            var content = staging;
            if (!File.Exists(Path.Combine(content, ExecutableName)))
            {
                var folders = Directory.GetDirectories(staging);
                if (folders.Length == 1 && File.Exists(Path.Combine(folders[0], ExecutableName))) content = folders[0];
                else
                {
                    diagnostics.Error($"l'archive {release.ArchiveName} ne contient pas {ExecutableName}", code: DiagnosticCodes.OldCompiler);
                    return null;
                }
            }

            var destination = DirectoryFor(cacheRoot, requirement);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            if (Directory.Exists(destination)) Directory.Delete(destination, recursive: true);
            Directory.Move(content, destination);
            var executable = Path.Combine(destination, ExecutableName);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(executable, File.GetUnixFileMode(executable) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
            return executable;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            diagnostics.Error($"le compilateur {requirement} n'a pas pu être installé : {e.Message}", code: DiagnosticCodes.OldCompiler);
            return null;
        }
        finally
        {
            try { if (Directory.Exists(work)) Directory.Delete(work, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Lit un fichier d'empreintes : « empreinte  nom » ou « empreinte *nom » par ligne ; les lignes vides et les <c>#</c> sont ignorées.</summary>
    public static IReadOnlyDictionary<string, string> ParseFingerprints(string text)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var space = line.IndexOf(' ');
            if (space <= 0) continue;
            var name = line[(space + 1)..].Trim().TrimStart('*');
            if (name.Length > 0) result[name] = line[..space];
        }
        return result;
    }

    /// <summary>L'empreinte SHA-256 d'un fichier, en hexadécimal minuscule.</summary>
    public static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    /// <summary>Extrait une archive zip sans jamais écrire hors de son dossier ; renvoie la raison d'un refus.</summary>
    private static string? _Extract(string archive, string destination)
    {
        Directory.CreateDirectory(destination);
        var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        using var zip = ZipFile.OpenRead(archive);
        long total = 0;
        foreach (var entry in zip.Entries)
        {
            var path = Path.GetFullPath(Path.Combine(destination, entry.FullName));
            if (!path.StartsWith(root, StringComparison.Ordinal)) return $"le chemin « {entry.FullName} » sort de son dossier";
            if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\')) { Directory.CreateDirectory(path); continue; }
            total += entry.Length;
            if (total > MaxExtractedBytes) return "le contenu dépasse 1 Go";
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            entry.ExtractToFile(path, overwrite: false);
        }
        return null;
    }
}
