using Rgl.Diagnostics;
using Rgl.Project;
using Rgl.Project.Toolchains;

namespace Rgl.Cli;

/// <summary>
/// Le passage d'un projet écrit pour une majeure plus ancienne que ce compilateur : il n'est pas compilé en silence, l'utilisateur choisit entre migrer
/// le projet (<c>rgl migrate</c>) et le compiler avec le compilateur de sa majeure, récupéré sur les releases (jamais sans sa permission).
/// </summary>
internal static class VersionGate
{
    /// <summary>Le drapeau qui vaut permission de récupérer et lancer l'ancien compilateur, sans question.</summary>
    public const string Flag = "--old-compiler";

    /// <summary>
    /// Regarde la clé <c>rgl</c> du projet de la commande. Un projet de la majeure de ce compilateur (ou plus récente : les erreurs ordinaires s'en chargent)
    /// laisse la commande se dérouler.
    /// </summary>
    /// <returns>Le code de sortie quand le portail a tout réglé (migration, relance avec l'ancien compilateur, refus), sinon <see langword="null"/>.</returns>
    public static int? Check(IReadOnlyList<string> args, CommandLine commandLine, CliContext context, DiagnosticBag diagnostics)
    {
        var compiler = context.Compiler ?? RglVersion.Current;
        var root = commandLine.File is not null
            ? Path.GetDirectoryName(Path.GetFullPath(commandLine.File, context.WorkingDirectory))!
            : Path.GetFullPath(commandLine.Directory ?? ".", context.WorkingDirectory);
        var manifest = Path.Combine(root, ProjectManifest.FileName);
        if (!File.Exists(manifest)) return null;

        if (!RglVersion.TryParse(MigrateCommand.ReadRequirement(manifest), out var wanted)
            || wanted.Security || wanted.Beta is not null || wanted.Patch is not null
            || wanted.Major >= compiler.Major)
            return null;

        var requirement = wanted.Requirement;
        context.Error.WriteLine($"avertissement : {ProjectManifest.FileName} est écrit pour rgl {requirement} (une autre majeure) et ce compilateur est {compiler} : une majeure peut casser des programmes.");

        var useOld = args.Contains(Flag);
        if (!useOld)
        {
            if (context.Ask is null)
            {
                diagnostics.Error(
                    $"ce projet demande rgl {requirement} et ce compilateur est {compiler} : lance « rgl migrate » pour le mettre à jour, ou relance la commande avec {Flag} pour le compiler avec rgl {requirement}",
                    manifest, DiagnosticCodes.LanguageVersion);
                return CliRunner.Failure;
            }

            var answer = (context.Ask($"  1) migrer le projet (rgl migrate)\n  2) le compiler avec rgl {requirement}\n  3) annuler\nChoix [1/2/3] ") ?? "").Trim();
            if (answer == "1") return MigrateCommand.Run(new CommandLine(CommandKind.Migrate, Directory: root), context, diagnostics);
            if (answer != "2")
            {
                context.Out.WriteLine("Annulé.");
                return CliRunner.Failure;
            }
        }

        return _CompileWithOld(requirement, args, root, useOld, context, diagnostics);
    }

    private static int _CompileWithOld(RglVersion requirement, IReadOnlyList<string> args, string root, bool permissionGiven, CliContext context, DiagnosticBag diagnostics)
    {
        var source = context.OldCompilers ?? new HttpToolchainSource();
        var platform = HttpToolchainSource.CurrentPlatform();
        var executable = OldCompiler.Installed(context.CacheRoot, requirement);
        if (executable is null)
        {
            if (!permissionGiven)
            {
                var confirm = (context.Ask?.Invoke($"Télécharger rgl {requirement} depuis les releases de {HttpToolchainSource.Repository} et le ranger dans {OldCompiler.DirectoryFor(context.CacheRoot, requirement)} ? [o/N] ") ?? "").Trim().ToLowerInvariant();
                if (confirm is not ("o" or "oui" or "y" or "yes"))
                {
                    context.Out.WriteLine("Rien n'a été téléchargé.");
                    return CliRunner.Failure;
                }
            }
            context.Out.WriteLine($"Récupération de rgl {requirement}…");
            executable = OldCompiler.Ensure(requirement, context.CacheRoot, source, platform, diagnostics);
            if (executable is null) return CliRunner.Failure;
            context.Out.WriteLine($"rgl {requirement} est installé dans {OldCompiler.DirectoryFor(context.CacheRoot, requirement)} (empreinte SHA-256 vérifiée).");
        }

        var forwarded = args.Where(a => a != Flag).ToList();
        context.Out.WriteLine($"Compilation avec rgl {requirement}…");
        return (context.Launcher ?? new ProcessCompilerLauncher()).Run(executable, forwarded, context.WorkingDirectory);
    }
}
