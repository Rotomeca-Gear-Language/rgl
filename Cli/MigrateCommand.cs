using System.Text.Json;
using Rgl.Diagnostics;
using Rgl.Project;
using Rgl.Project.Packages;

namespace Rgl.Cli;

/// <summary>Ce qu'une migration a fait et ce qu'elle n'a pas pu faire seule.</summary>
internal sealed class MigrationReport
{
    /// <summary>Ce qui a été réécrit, une ligne par changement.</summary>
    public List<string> Changed { get; } = [];

    /// <summary>Ce qui reste à faire à la main.</summary>
    public List<string> Manual { get; } = [];
}

/// <summary>Le passage d'une majeure à la suivante : réécrit ce qui peut l'être automatiquement dans un projet.</summary>
/// <param name="FromMajor">La majeure que la migration quitte (la majeure suivante est son résultat).</param>
/// <param name="Apply">Réécrit le projet dont le dossier est donné ; renvoie faux si elle ne peut pas continuer (elle a alors dit pourquoi dans <see cref="MigrationReport.Manual"/>).</param>
internal sealed record MigrationStep(uint FromMajor, Func<string, MigrationReport, bool> Apply);

/// <summary>Les migrations connues entre majeures. Vide tant qu'aucune majeure n'a cassé quoi que ce soit.</summary>
internal static class Migrations
{
    /// <summary>Une migration par majeure quittée.</summary>
    public static readonly IReadOnlyList<MigrationStep> All = [];
}

/// <summary>
/// <c>rgl migrate [-d dossier]</c> : met un projet écrit pour une majeure plus ancienne au niveau de ce compilateur. Les migrations de chaque majeure
/// traversée s'appliquent dans l'ordre, la clé <c>rgl</c> du manifeste n'est réécrite qu'à la fin et ce qui ne peut pas l'être automatiquement est listé.
/// </summary>
internal static class MigrateCommand
{
    public static int Run(CommandLine commandLine, CliContext context, DiagnosticBag diagnostics, IReadOnlyList<MigrationStep>? steps = null)
    {
        steps ??= Migrations.All;
        var compiler = context.Compiler ?? RglVersion.Current;
        var root = Path.GetFullPath(commandLine.Directory ?? ".", context.WorkingDirectory);
        var manifest = Path.Combine(root, ProjectManifest.FileName);
        if (!File.Exists(manifest))
        {
            diagnostics.Error($"{ProjectManifest.FileName} est introuvable dans {root}", root, DiagnosticCodes.LanguageVersion);
            return CliRunner.Failure;
        }

        var required = ReadRequirement(manifest);
        if (!RglVersion.TryParse(required, out var wanted) || wanted.Security || wanted.Beta is not null || wanted.Patch is not null)
        {
            diagnostics.Error($"la clé « rgl » de {ProjectManifest.FileName} est absente ou illisible : écris la majeure et la mineure du compilateur, par exemple « {compiler.Requirement} »", manifest, DiagnosticCodes.LanguageVersion);
            return CliRunner.Failure;
        }
        if (wanted.Major > compiler.Major)
        {
            diagnostics.Error($"ce projet est écrit pour rgl {wanted}, plus récent que ce compilateur ({compiler}) : installe une version plus récente", manifest, DiagnosticCodes.LanguageVersion);
            return CliRunner.Failure;
        }
        if (wanted.Major == compiler.Major)
        {
            context.Out.WriteLine($"Rien à migrer : ce projet (rgl {wanted}) est de la même majeure que ce compilateur ({compiler}).");
            return CliRunner.Success;
        }

        var chosen = new List<MigrationStep>();
        for (var major = wanted.Major; major < compiler.Major; major++)
        {
            var step = steps.FirstOrDefault(s => s.FromMajor == major);
            if (step is null)
            {
                diagnostics.Error(
                    $"aucune migration automatique n'existe de la majeure {_Letters(major)} à la majeure {_Letters(major + 1)} : compile avec le compilateur {wanted.Requirement} (« rgl compile --old-compiler »)",
                    manifest, DiagnosticCodes.LanguageVersion);
                return CliRunner.Failure;
            }
            chosen.Add(step);
        }

        var report = new MigrationReport();
        foreach (var step in chosen)
            if (!step.Apply(root, report))
            {
                _Print(report, context);
                diagnostics.Error($"la migration de la majeure {_Letters(step.FromMajor)} s'est arrêtée : {ProjectManifest.FileName} garde son ancienne version", manifest, DiagnosticCodes.LanguageVersion);
                return CliRunner.Failure;
            }

        if (!ManifestEditor.SetLanguage(manifest, compiler.Requirement.ToString(), diagnostics)) return CliRunner.Failure;
        report.Changed.Add($"{ProjectManifest.FileName} : « rgl » passe de {wanted} à {compiler.Requirement}");
        _Print(report, context);
        context.Out.WriteLine(report.Manual.Count == 0 ? "Migration terminée." : $"Migration terminée, {report.Manual.Count} point(s) à reprendre à la main.");
        return CliRunner.Success;
    }

    /// <summary>La valeur de la clé <c>rgl</c> d'un manifeste, ou <see langword="null"/> si elle manque ou si le fichier ne se lit pas.</summary>
    public static string? ReadRequirement(string manifestPath)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifestPath), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("rgl", out var element) && element.ValueKind == JsonValueKind.String
                ? element.GetString()
                : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void _Print(MigrationReport report, CliContext context)
    {
        foreach (var line in report.Changed) context.Out.WriteLine($"  fait : {line}");
        foreach (var line in report.Manual) context.Out.WriteLine($"  à faire : {line}");
    }

    private static string _Letters(uint major)
    {
        RglVersion.TryParse($"{_Column(major)}.a", out var version);
        return version.ToString().Split('.')[0];
    }

    private static string _Column(uint rank)
    {
        var text = "";
        while (rank > 0)
        {
            --rank;
            text = (char)('A' + (int)(rank % 26)) + text;
            rank /= 26;
        }
        return text;
    }
}
