using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using Rgl.Build;
using Rgl.Build.Toolchain;
using Rgl.Diagnostics;
using Rgl.Lsp;
using Rgl.Project;
using Rgl.Project.Packages;
using Rgl.Project.Toolchains;

namespace Rgl.Cli;

/// <summary>Environnement d'une exécution de <c>rgl</c>, injecté pour les tests.</summary>
/// <param name="Out">Sortie standard : aide, version, comptes rendus.</param>
/// <param name="Error">Sortie d'erreur : diagnostics.</param>
/// <param name="WorkingDirectory">Dossier courant, base des chemins relatifs.</param>
/// <param name="CacheRoot">Racine du cache de RGL (voir <see cref="Cache"/>).</param>
/// <param name="Color">Vrai pour colorer les diagnostics (voir <see cref="TerminalColors"/>).</param>
/// <param name="Toolchain">Chaîne de compilation C++ ; <see langword="null"/> si elle est introuvable.</param>
/// <param name="Input">Entrée standard brute, lue par le serveur de langage ; <see langword="null"/> sans entrée.</param>
/// <param name="Output">Sortie standard brute, où écrit le serveur de langage ; <see langword="null"/> sans sortie.</param>
/// <param name="Packages">D'où viennent les archives des paquets ; <see langword="null"/> pour Internet (GitHub, GitLab, Codeberg). Les tests y mettent une source figée.</param>
/// <param name="Git">Le <c>git</c> de <c>rgl publish</c> ; <see langword="null"/> pour celui du système. Les tests y mettent un faux.</param>
/// <param name="Index">D'où vient l'index de découverte ; <see langword="null"/> pour celui publié sur Internet.</param>
/// <param name="Gists">D'où viennent les gists de <c>rgl run</c> ; <see langword="null"/> pour GitHub.</param>
/// <param name="Compiler">La version de ce compilateur ; <see langword="null"/> pour la vraie (<see cref="RglVersion.Current"/>). Les tests y mettent une autre majeure.</param>
/// <param name="OldCompilers">D'où viennent les anciens compilateurs ; <see langword="null"/> pour les releases GitHub.</param>
/// <param name="Launcher">Lance un ancien compilateur ; <see langword="null"/> pour un vrai processus.</param>
/// <param name="Ask">Pose une question à l'utilisateur et rend sa réponse ; <see langword="null"/> sans terminal interactif.</param>
/// <param name="Security">Les versions de sécurité connues ; <see langword="null"/> pour <see cref="SecurityReleases.Known"/>. Les tests y mettent les leurs.</param>
/// <param name="Doxygen">Le Doxygen de <c>rgl doc --cpp</c> ; <see langword="null"/> pour celui du système (ou de <c>RGL_DOXYGEN</c>). Les tests y mettent un faux.</param>
/// <param name="DiskSize">La taille du disque du cache, en octets, qui remplace celle que le système donne ; sert aux tests de l'avertissement du cache.</param>
internal sealed record CliContext(TextWriter Out, TextWriter Error, string WorkingDirectory, string CacheRoot, bool Color = false, ICompilerToolchain? Toolchain = null,
    Stream? Input = null, Stream? Output = null, long? DiskSize = null, IPackageSource? Packages = null, IGitRunner? Git = null, IIndexSource? Index = null, IGistSource? Gists = null,
    RglVersion? Compiler = null, IToolchainSource? OldCompilers = null, ICompilerLauncher? Launcher = null, Func<string, string?>? Ask = null, IReadOnlyList<SecurityReleases.Release>? Security = null, IDoxygenRunner? Doxygen = null);

/// <summary>Exécute une commande <c>rgl</c> et renvoie le code de sortie du processus.</summary>
internal static class CliRunner
{
    /// <summary>Code de sortie : la commande a abouti.</summary>
    public const int Success = 0;

    /// <summary>Code de sortie : la commande a échoué (projet invalide, erreur de compilation…).</summary>
    public const int Failure = 1;

    /// <summary>Code de sortie : la ligne de commande est invalide.</summary>
    public const int UsageError = 2;

    /// <summary>Texte de <c>rgl --help</c>.</summary>
    private const string Usage =
        """
        Usage : rgl <commande> [options]

        Commandes :
          init [--web|--package]    Crée un projet ; --web ajoute un serveur HTTP et une page Paper, --package crée un paquet
          setup                     Installe Zig (et OpenSSL) à côté de rgl, puis propose d'ajouter rgl au PATH
          compile <fichier.rgl>     Compile le fichier .rgl indiqué
          exec<fichier.rgl>        Compile puis lance le fichier .rgl indiqué
          add <adresse>[@version]   Ajoute un paquet aux dépendances (la dernière version sans @), le récupère et écrit rgl.lock
          remove <adresse>          Retire un paquet des dépendances
          restore                   Récupère les paquets selon rgl.lock
          tree                      Le graphe des dépendances
          outdated                  Les paquets dont une version plus récente existe
          update [adresse]          Monte les dépendances à leur dernière version
          publish [--dry-run]       Vérifie le paquet, puis crée et pousse le tag de sa version
          search [terme]            Cherche un paquet ou un script dans l'index de découverte
          run <script> [-- args]    Compile puis exécute un script de l'index (un gist figé à une révision)
          index build [dossier]     Construit index.json depuis packages/*.json et scripts/*.json (pour le dépôt d'index)
          migrate [-d dossier]      Met un projet écrit pour une majeure plus ancienne au niveau de ce compilateur
          check [fichier.rgl]       Bilan de l'intégration C++ du projet : ce que les liaisons des
                                    bibliothèques C n'ont pas converti, et que le code utilise (E019)
          descriptor <en-tête> --class <Classe>
                                    Écrit le squelette d'un fichier forge: descriptor pour une classe C++
          cache --size              Taille du cache de RGL (Ko, Mo ou Go)
          cache clear               Vide le cache de RGL (tout se recalcule au build suivant)
          test [fichier | -d dossier] Lance les gears @test des fichiers *.test.rgl (--filter texte)
          doc [-d dossier]          Écrit le site de documentation (out/docs : index.html, api/, api.json, api.xml)
          doc build <fichier.rgl>   Écrit la référence de l'API (out/docs/api.json et api.xml)
          doc check <fichier.rgl>   Vérifie les commentaires de documentation (///)
          lsp                       Serveur de langage pour les éditeurs (entrée et sortie standard)

        Options de compile et exec :
          -d <dossier>              Prend le fichier .rgl du dossier (sans ses sous-dossiers)
          --emit-cpp                S'arrête après la transpilation : le C++ est écrit dans le cache
          --emit-asm                S'arrête après l'assembleur du C++ généré, écrit dans le cache
                                    (avec les optimisations du profil : voir --release)
          --explain-optimizations   S'arrête après la transpilation et dit quelles optimisations ont été faites, ou refusées et pourquoi
          --timings                 Écrit le temps de chaque phase du build (lecture, liaison, C++, runtime, programme, liens)
          --count-allocations       Le programme écrit, en s'arrêtant, ses allocations et ses copies profondes (dossier out/<profil>-compteurs)
          --old-compiler            Si le projet est écrit pour une majeure plus ancienne, le compile avec le compilateur de cette majeure
                                    (récupéré sur les releases, empreinte SHA-256 vérifiée) sans poser la question
          --locked                  rgl.lock doit déjà être à jour avec les dépendances : il n'est jamais modifié (pour la CI)
          --explain-vectorization   Compile en release et dit quelles boucles Clang vectorise, et pourquoi pas les autres
          --debug                   Build de debug (le profil par défaut)
          --release=size            Build de release le plus petit possible (-Oz), au prix de la vitesse
          --profile <nom>           Un profil écrit dans la clé « profiles » de rgl.json
          --release                 Build de release : le plus rapide, puis le plus léger
                                    (par défaut : build de debug, avec le plus d'informations pour déboguer)
          -- <arguments>            Avec exec : arguments transmis au programme

        Options de setup :
          --force                   Réinstalle même si la bonne version est déjà là
          --add-to-path             Ajoute rgl au PATH sans poser la question
          --no-path                 Ne propose pas d'ajouter rgl au PATH

        Options de doc (avec -d <dossier> comme compile) :
          --private                 Avec doc : le site décrit aussi ce qui n'est pas visible des autres fichiers
          --cpp                     Avec doc : documente aussi le runtime C++ par Doxygen (out/docs/cpp) et relie les deux
          --strict                  Avec doc check : un avertissement de documentation fait échouer

        Options de descriptor :
          --name <Nom>              Le nom du type côté RGL (par défaut, le dernier mot de la classe)
          -o <fichier>              Écrit le squelette dans ce fichier (jamais écrasé) au lieu de la sortie standard
          -I <dossier>              Un dossier où chercher ce que l'en-tête inclut (peut se répéter)

        Options de check (avec -d <dossier> comme compile) :
          --all                     Liste aussi les symboles non convertis que rien n'utilise
          --strict                  Un symbole utilisé et non converti fait échouer

        Autres :
          -h, --help                Affiche cette aide
          --version                 Affiche la version du compilateur
        """;

    /// <summary>
    /// Analyse les arguments, exécute la commande, puis affiche les diagnostics sur la sortie d'erreur.
    /// </summary>
    /// <param name="args">Arguments de la ligne de commande, sans le nom du programme.</param>
    /// <param name="context">Sorties, dossier courant et racine du cache.</param>
    /// <returns>Code de sortie du processus ; avec <c>exec</c>, celui du programme lancé.</returns>
    public static int Run(IReadOnlyList<string> args, CliContext context)
    {
        var diagnostics = new DiagnosticBag();
        var commandLine = CommandLineParser.Parse(args, diagnostics);
        if (commandLine is null)
        {
            Report(diagnostics, context);
            context.Error.WriteLine("« rgl --help » pour l'aide.");
            return UsageError;
        }

        if (commandLine.Command is CommandKind.Compile or CommandKind.Exec)
            foreach (var release in SecurityReleases.For(context.Compiler ?? RglVersion.Current, context.Security ?? SecurityReleases.Known))
                diagnostics.Warning(
                    $"une version de sécurité {release.Version} existe pour rgl {release.Version.Requirement} : {release.Summary}. Elle n'est pas installée d'office : récupère-la sur les releases de {HttpToolchainSource.Repository}",
                    code: DiagnosticCodes.SecurityVersionAvailable);

        if (commandLine.Command is CommandKind.Compile or CommandKind.Exec && VersionGate.Check(args, commandLine, context, diagnostics) is { } gated)
        {
            Report(diagnostics, context);
            return gated;
        }

        var exitCode = commandLine.Command switch
        {
            CommandKind.Help => PrintUsage(context),
            CommandKind.Version => PrintVersion(context),
            CommandKind.Init => Init(commandLine, context, diagnostics),
            CommandKind.Check => CheckCommand.Run(commandLine, context, diagnostics),
            CommandKind.Migrate => MigrateCommand.Run(commandLine, context, diagnostics),
            CommandKind.Cache => CacheCommand.Run(commandLine, context, diagnostics),
            CommandKind.Descriptor => DescriptorCommand.Run(commandLine, context, diagnostics),
            CommandKind.Doc => DocCommand.Run(commandLine, context, diagnostics),
            CommandKind.Test => TestCommand.Run(commandLine, context),
            CommandKind.Format => FormatCommand.Run(commandLine, context, diagnostics),
            CommandKind.Precast => PrecastCommand.Run(commandLine, context, diagnostics),
            CommandKind.Setup => SetupCommand.Run(commandLine, context, diagnostics),
            CommandKind.Package => PackageCommands.Run(commandLine, context, diagnostics),
            CommandKind.Search => IndexCommands.Search(commandLine, context, diagnostics),
            CommandKind.Index => IndexCommands.Build(commandLine, context, diagnostics),
            CommandKind.Run => IndexCommands.RunScript(commandLine, context, diagnostics),
            CommandKind.LanguageServer => LanguageServer.Run(context.Input ?? Stream.Null, context.Output ?? Stream.Null),
            CommandKind.Compile or CommandKind.Exec => Build(commandLine, context, diagnostics),
            _ => throw new UnreachableException(),
        };

        Report(diagnostics, context);
        return exitCode;
    }

    /// <summary><c>rgl --help</c> : affiche l'aide.</summary>
    private static int PrintUsage(CliContext context)
    {
        context.Out.WriteLine(Usage);
        return Success;
    }

    /// <summary><c>rgl --version</c> : affiche la version du compilateur et celle du langage visé.</summary>
    private static int PrintVersion(CliContext context)
    {
        context.Out.WriteLine($"rgl {RglVersion.Current}");
        return Success;
    }

    /// <summary><c>rgl init</c> : crée le projet dans le dossier courant et liste les fichiers créés.</summary>
    private static int Init(CommandLine commandLine, CliContext context, DiagnosticBag diagnostics)
    {
        var created = commandLine.AsPackage
            ? ProjectInitializer.InitPackage(context.WorkingDirectory, diagnostics)
            : ProjectInitializer.Init(context.WorkingDirectory, diagnostics, commandLine.Web);
        if (created is null)
            return Failure;

        context.Out.WriteLine(commandLine.AsPackage ? "Paquet créé :" : "Projet créé :");
        foreach (var path in created)
            context.Out.WriteLine($"  {path}");
        return Success;
    }

    /// <summary>
    /// <c>rgl compile</c> et <c>rgl exec</c> : charge le projet, lance le build, puis avec <c>exec</c>
    /// exécute le binaire. Avec <c>--emit-cpp</c>, s'arrête après l'écriture du C++. Les diagnostics
    /// du build (erreurs, avertissements, notices) s'affichent dès sa fin : avant le message final,
    /// et avant ce qu'écrit le programme lancé par <c>exec</c>.
    /// </summary>
    internal static int Build(CommandLine commandLine, CliContext context, DiagnosticBag diagnostics)
    {
        var build = new DiagnosticBag();
        var project = RglProject.Load(commandLine.File, commandLine.Directory, context.WorkingDirectory, build);
        var profile = _ResolveProfile(commandLine, project?.Manifest, build);
        if (commandLine.CountAllocations) profile = profile.WithCounters();
        var output = commandLine.ExplainOptimizations ? BuildOutput.Optimizations : commandLine.ExplainVectorization ? BuildOutput.Vectorization : commandLine.EmitAsm ? BuildOutput.Assembly : commandLine.EmitCpp ? BuildOutput.Cpp : BuildOutput.Executable;
        var timings = new PhaseTimings();
        var result = project is null ? null : BuildPipeline.Run(project, context.CacheRoot, output, profile, context.Toolchain, build, context.Packages, commandLine.Locked, timings);

        // Un build écrit dans le cache : s'il prend 2 % du disque ou plus, l'utilisateur en est prévenu (W067).
        CacheCommand.Warn(context.CacheRoot, context.DiskSize, build);
        Report(build, context);
        if (commandLine.Timings)
        {
            context.Out.WriteLine("Temps par phase :");
            timings.Write(context.Out);
        }
        if (result is null)
            return Failure;

        if (output == BuildOutput.Optimizations)
        {
            context.Out.WriteLine("Analyse des optimisations terminée");
            return Success;
        }

        if (output == BuildOutput.Vectorization)
        {
            context.Out.WriteLine("Analyse de la vectorisation terminée");
            return Success;
        }

        if (result.Assembly is not null)
        {
            context.Out.WriteLine($"Assembleur écrit dans {result.Assembly}");
            return Success;
        }

        if (result.Executable is null)
        {
            context.Out.WriteLine($"C++ écrit dans {result.CppDirectory}");
            return Success;
        }

        if (commandLine.Command == CommandKind.Exec)
            return Execute(result.Executable, commandLine.ProgramArgs, context, diagnostics);

        context.Out.WriteLine($"Exécutable écrit dans {Path.GetRelativePath(context.WorkingDirectory, result.Executable)}");
        return Success;
    }

    /// <summary>
    /// Le profil demandé : celui d'<c>--debug</c>, <c>--release</c>, <c>--release=size</c> ou <c>--profile nom</c> (un profil fourni, sinon un profil du
    /// manifeste ; un nom inconnu est une erreur, le build est alors annulé avec le profil par défaut). Sans option : <c>debug</c>, et <c>release</c>
    /// pour <c>--explain-vectorization</c>, qui n'a de sens qu'optimisé.
    /// </summary>
    internal static BuildProfile _ResolveProfile(CommandLine commandLine, ProjectManifest? manifest, DiagnosticBag diagnostics)
    {
        if (commandLine.Profile is not { } name) return commandLine.ExplainVectorization ? BuildProfile.Release : BuildProfile.Debug;
        if (BuildProfile.BuiltIn(name) is { } builtIn) return builtIn;
        if (manifest?.Profiles is { } profiles && profiles.TryGetValue(name, out var custom)) return custom;

        var known = manifest?.Profiles is { Count: > 0 } declared ? string.Join(", ", declared.Keys.Prepend("size").Prepend("release").Prepend("debug")) : "debug, release, size";
        diagnostics.Error($"profil « {name} » inconnu (profils : {known})");
        return BuildProfile.Debug;
    }

    /// <summary>Lance le programme compilé sur la console courante et propage son code de sortie.</summary>
    private static int Execute(string executable, IReadOnlyList<string> args, CliContext context, DiagnosticBag diagnostics)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            WorkingDirectory = context.WorkingDirectory,
        };
        foreach (var arg in args)
            startInfo.ArgumentList.Add(arg);

        try
        {
            using var process = Process.Start(startInfo)!;
            process.WaitForExit();
            return process.ExitCode;
        }
        catch (Win32Exception e)
        {
            diagnostics.Error($"impossible de lancer le programme : {e.Message}", executable);
            return Failure;
        }
    }

    /// <summary>Écrit les diagnostics accumulés sur la sortie d'erreur, avec extrait du source et couleurs.</summary>
    internal static void Report(DiagnosticBag diagnostics, CliContext context) =>
        new DiagnosticRenderer(context.WorkingDirectory, context.Color).Write(context.Error, diagnostics.Items);
}
