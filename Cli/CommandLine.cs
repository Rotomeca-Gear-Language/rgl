using Rgl.Diagnostics;

namespace Rgl.Cli;

/// <summary>Commande demandée à <c>rgl</c>.</summary>
internal enum CommandKind
{
    /// <summary><c>rgl</c>, <c>rgl help</c>, <c>-h</c> ou <c>--help</c> : affiche l'aide.</summary>
    Help,

    /// <summary><c>rgl --version</c> : affiche la version du compilateur.</summary>
    Version,

    /// <summary><c>rgl init</c> : crée le squelette d'un projet.</summary>
    Init,

    /// <summary><c>rgl compile</c> : compile le fichier <c>.rgl</c> d'entrée.</summary>
    Compile,

    /// <summary><c>rgl exec</c> : compile puis lance le programme.</summary>
    Exec,

    /// <summary><c>rgl check</c> : bilan de l'intégration C++.</summary>
    Check,

    /// <summary><c>rgl doc build</c> ou <c>rgl doc check</c> : la documentation <c>///</c> du projet.</summary>
    Doc,

    /// <summary><c>rgl lsp</c> : serveur de langage pour les éditeurs, sur l'entrée et la sortie standard.</summary>
    LanguageServer,

    /// <summary><c>rgl cache --size</c> ou <c>rgl cache clear</c> : la taille du cache de RGL, ou son vidage.</summary>
    Cache,

    /// <summary><c>rgl descriptor en-tête.hpp --class ns::Classe</c> : écrit le squelette d'un fichier forge: descriptor.</summary>
    Descriptor,

    /// <summary><c>rgl format [chemin…] [--check]</c> : met en forme les fichiers <c>.rgl</c> et <c>.forge</c>.</summary>
    Format,

    /// <summary><c>rgl precast export [fichier|-d dossier] [-o fichier]</c> : écrit les precasts en JSON pour les outils.</summary>
    Precast,

    /// <summary><c>rgl add</c>, <c>remove</c>, <c>restore</c>, <c>tree</c>, <c>outdated</c>, <c>update</c> et <c>publish</c> : les paquets du projet.</summary>
    Package,

    /// <summary><c>rgl search [terme]</c> : cherche dans l'index de découverte.</summary>
    Search,

    /// <summary><c>rgl index build [dossier] [-o fichier]</c> : construit l'index de découverte depuis un dépôt d'index.</summary>
    Index,

    /// <summary><c>rgl run script [-- arguments]</c> : compile puis exécute un script de l'index.</summary>
    Run,

    /// <summary><c>rgl migrate [-d dossier]</c> : met un projet écrit pour une majeure plus ancienne au niveau de ce compilateur.</summary>
    Migrate,

    /// <summary><c>rgl test [fichier | -d dossier] [--filter texte]</c> : compile et lance les gears <c>@test</c> des fichiers <c>*.test.rgl</c>.</summary>
    Test,

    /// <summary><c>rgl setup</c> : installe Zig (et OpenSSL) à côté de l'exécutable et propose de l'ajouter au PATH.</summary>
    Setup,
}

/// <summary>Ce que demande une commande de paquets.</summary>
internal enum PackageAction
{
    /// <summary><c>rgl add adresse[@version]</c> : ajoute une dépendance, la récupère et écrit <c>rgl.lock</c>.</summary>
    Add,

    /// <summary><c>rgl remove adresse</c> : retire une dépendance.</summary>
    Remove,

    /// <summary><c>rgl restore</c> : récupère les paquets selon <c>rgl.lock</c>.</summary>
    Restore,

    /// <summary><c>rgl tree</c> : le graphe des dépendances.</summary>
    Tree,

    /// <summary><c>rgl outdated</c> : les paquets dont une version plus récente existe.</summary>
    Outdated,

    /// <summary><c>rgl update [adresse]</c> : monte les dépendances à leur dernière version.</summary>
    Update,

    /// <summary><c>rgl publish</c> : vérifie le paquet puis crée et pousse le tag de sa version.</summary>
    Publish,
}

/// <summary>Ce que demande <c>rgl cache</c>.</summary>
internal enum CacheAction
{
    /// <summary><c>rgl cache --size</c> : la taille du cache.</summary>
    Size,

    /// <summary><c>rgl cache clear</c> : vide le cache.</summary>
    Clear,
}

/// <summary>Ce que demande <c>rgl doc</c>.</summary>
internal enum DocAction
{
    /// <summary><c>rgl doc build</c> : écrit la référence de l'API (<c>api.json</c>, <c>api.xml</c>).</summary>
    Build,

    /// <summary><c>rgl doc check</c> : vérifie les commentaires de documentation.</summary>
    Check,

    /// <summary><c>rgl doc</c> : écrit la référence de l'API et le site statique (<c>index.html</c>, <c>api/</c>).</summary>
    Site,
}

/// <summary>Ligne de commande analysée.</summary>
/// <param name="Command">Commande demandée.</param>
/// <param name="File">Fichier <c>.rgl</c> donné en argument (<c>compile</c> / <c>exec</c>).</param>
/// <param name="Directory">Dossier donné par <c>-d</c>, dont on prend le fichier <c>.rgl</c>.</param>
/// <param name="EmitCpp">Arrêt après la transpilation (anciennement <c>--debug</c>).</param>
/// <param name="ProgramArgs">Arguments transmis au programme par <c>exec</c>, après <c>--</c>.</param>
/// <param name="Release">Build de release (<c>--release</c>) : le plus rapide, puis le plus léger. Sinon, build de debug.</param>
/// <param name="EmitAsm">Arrêt après la production de l'assembleur du C++ généré (<c>--emit-asm</c>).</param>
/// <param name="Doc">L'action de <c>rgl doc</c>.</param>
/// <param name="IncludePrivate">Avec <c>rgl doc --private</c> : le site décrit aussi ce qu'un autre fichier ne peut pas voir.</param>
/// <param name="Filter">Avec <c>rgl test --filter texte</c> : ne lance que les tests dont le nom contient ce texte.</param>
/// <param name="Website">Avec <c>rgl doc --website &lt;url&gt;</c> : l'adresse du site web de RGL, vers laquelle <c>index.html</c> redirige.</param>
/// <param name="CppRuntime">Avec <c>rgl doc --cpp</c> : documente aussi le runtime C++ par Doxygen et relie les deux sites.</param>
/// <param name="Strict">Avec <c>rgl doc check --strict</c> : un avertissement de documentation fait échouer la commande ; avec <c>rgl check --strict</c> : un symbole natif utilisé et non converti.</param>
/// <param name="Cache">L'action de <c>rgl cache</c>.</param>
/// <param name="All">Avec <c>rgl check --all</c> : liste aussi les symboles non convertis que rien n'utilise.</param>
/// <param name="Class">Avec <c>rgl descriptor</c> : la classe C++ à décrire, avec ses espaces de noms.</param>
/// <param name="Name">Avec <c>rgl descriptor</c> : le nom du type côté RGL ; le dernier mot de la classe par défaut.</param>
/// <param name="Output">Avec <c>rgl descriptor</c> : le fichier à écrire ; la sortie standard par défaut.</param>
/// <param name="Includes">Avec <c>rgl descriptor</c> : des dossiers où chercher ce que l'en-tête inclut (<c>-I</c>).</param>
/// <param name="ExplainOptimizations">Avec <c>--explain-optimizations</c> : s'arrête après la transpilation et dit quelles optimisations ont été faites (parcours fondus, accumulateur déplacé, récursion terminale en boucle…) et lesquelles ont été refusées, avec la raison.</param>
/// <param name="Timings">Avec <c>--timings</c> : le temps de chaque phase du build est écrit à la fin (lecture, liaison, C++, runtime, programme, édition de liens).</param>
/// <param name="CountAllocations">Avec <c>--count-allocations</c> : le programme compté écrit sur la sortie d'erreur, en s'arrêtant, le nombre de ses blocs de mémoire et de ses copies profondes (profil <c>&lt;nom&gt;-compteurs</c>).</param>
/// <param name="ExplainVectorization">Avec <c>compile --explain-vectorization</c> : s'arrête après avoir compilé avec les optimisations de release et dit quelles boucles Clang vectorise, et pourquoi pas les autres.</param>
/// <param name="Profile">Le profil demandé par <c>--debug</c>, <c>--release</c>, <c>--release=size</c> ou <c>--profile nom</c> ; <see langword="null"/> pour le profil par défaut (<c>debug</c>).</param>
/// <param name="Locked">Avec <c>compile</c> et <c>exec</c> (<c>--locked</c>) : <c>rgl.lock</c> doit déjà être complet et à jour, il n'est pas modifié.</param>
/// <param name="Web">Avec <c>rgl init --web</c> : crée un serveur HTTP et une page Paper.</param>
/// <param name="PackageCommand">L'action d'une commande de paquets.</param>
/// <param name="PackageArguments">Les arguments d'une commande de paquets : une adresse, éventuellement suivie de <c>@version</c>.</param>
/// <param name="DryRun">Avec <c>rgl publish --dry-run</c> : fait toutes les vérifications, ne crée ni ne pousse rien.</param>
/// <param name="AsPackage">Avec <c>rgl init --package</c> : crée un paquet (un <c>rgl.json</c> de paquet et un <c>index.forge</c>) au lieu d'un programme.</param>
internal sealed record CommandLine(
    CommandKind Command,
    string? File = null,
    string? Directory = null,
    bool EmitCpp = false,
    IReadOnlyList<string>? ProgramArgs = null,
    bool Release = false,
    bool EmitAsm = false,
    DocAction Doc = DocAction.Check,
    bool Strict = false,
    bool IncludePrivate = false,
    string? Filter = null,
    bool CppRuntime = false,
    string? Website = null,
    CacheAction Cache = CacheAction.Size,
    bool All = false,
    string? Class = null,
    string? Name = null,
    string? Output = null,
    IReadOnlyList<string>? Includes = null,
    bool Web = false,
    bool ExplainVectorization = false,
    bool CountAllocations = false,
    bool Timings = false,
    bool ExplainOptimizations = false,
    string? Profile = null,
    IReadOnlyList<string>? Paths = null,
    bool CheckOnly = false,
    bool Force = false,
    bool AddToPath = false,
    bool NoPath = false,
    bool Locked = false,
    PackageAction PackageCommand = PackageAction.Restore,
    IReadOnlyList<string>? PackageArguments = null,
    bool DryRun = false,
    bool AsPackage = false,
    bool OldCompiler = false)
{
    /// <summary>Les arguments d'une commande de paquets ; vide s'il n'y en a pas.</summary>
    public IReadOnlyList<string> PackageArguments { get; init; } = PackageArguments ?? [];

    /// <summary>Avec <c>rgl format</c> : les fichiers et dossiers à mettre en forme ; vide pour le dossier courant.</summary>
    public IReadOnlyList<string> Paths { get; init; } = Paths ?? [];

    /// <summary>Les dossiers d'<c>-I</c> de <c>rgl descriptor</c> ; vide s'il n'y en a pas.</summary>
    public IReadOnlyList<string> Includes { get; init; } = Includes ?? [];

    /// <summary>Arguments transmis au programme par <c>exec</c> ; vide s'il n'y en a pas.</summary>
    public IReadOnlyList<string> ProgramArgs { get; init; } = ProgramArgs ?? [];
}

/// <summary>Analyse les arguments de <c>rgl</c> en une <see cref="CommandLine"/>.</summary>
internal static class CommandLineParser
{
    /// <summary>Analyse les arguments ; renvoie <c>null</c> si une erreur a été signalée.</summary>
    /// <param name="args">Arguments de la ligne de commande, sans le nom du programme.</param>
    /// <param name="diagnostics">Reçoit les erreurs de syntaxe de la ligne de commande.</param>
    public static CommandLine? Parse(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        if (args.Count == 0)
            return new CommandLine(CommandKind.Help);

        switch (args[0])
        {
            case "-h" or "--help" or "help":
                return new CommandLine(CommandKind.Help);
            case "--version":
                return new CommandLine(CommandKind.Version);
            case "init":
                return ParseInit(args, diagnostics);
            case "check":
                return ParseCheck(args, diagnostics);
            case "cache":
                return ParseCache(args, diagnostics);
            case "migrate":
                return ParseMigrate(args, diagnostics);
            case "descriptor":
                return ParseDescriptor(args, diagnostics);
            case "compile":
                return ParseBuild(CommandKind.Compile, args, diagnostics);
            case "exec":
                return ParseBuild(CommandKind.Exec, args, diagnostics);
            case "doc":
                return ParseDoc(args, diagnostics);
            case "test":
                return ParseTest(args, diagnostics);
            case "format":
                return ParseFormat(args, diagnostics);
            case "precast":
                return ParsePrecast(args, diagnostics);
            case "setup":
                return ParseSetup(args, diagnostics);
            case "search":
                return ParseSearch(args, diagnostics);
            case "index":
                return ParseIndex(args, diagnostics);
            case "run":
                return ParseRun(args, diagnostics);
            case "add":
                return ParsePackage(PackageAction.Add, args, diagnostics);
            case "remove":
                return ParsePackage(PackageAction.Remove, args, diagnostics);
            case "restore":
                return ParsePackage(PackageAction.Restore, args, diagnostics);
            case "tree":
                return ParsePackage(PackageAction.Tree, args, diagnostics);
            case "outdated":
                return ParsePackage(PackageAction.Outdated, args, diagnostics);
            case "update":
                return ParsePackage(PackageAction.Update, args, diagnostics);
            case "publish":
                return ParsePackage(PackageAction.Publish, args, diagnostics);
            case "lsp":
                return ParseNoArguments(CommandKind.LanguageServer, args, diagnostics);
            default:
                diagnostics.Error($"commande inconnue « {args[0]} » (commandes : init, setup, compile, exec, migrate, run, add, remove, restore, tree, outdated, update, publish, search, index, check, cache, descriptor, doc, format, precast, lsp)");
                return null;
        }
    }

    /// <summary>Analyse <c>rgl migrate [-d dossier]</c>.</summary>
    private static CommandLine? ParseMigrate(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        if (args.Count == 1) return new CommandLine(CommandKind.Migrate);
        if (args.Count == 3 && args[1] == "-d") return new CommandLine(CommandKind.Migrate, Directory: args[2]);
        diagnostics.Error("usage : rgl migrate [-d dossier]");
        return null;
    }

    /// <summary>Analyse <c>rgl search [terme]</c>.</summary>
    private static CommandLine? ParseSearch(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        if (args.Count > 2 || args.Count == 2 && args[1].StartsWith('-'))
        {
            diagnostics.Error("usage : rgl search [terme]");
            return null;
        }
        return new CommandLine(CommandKind.Search, PackageArguments: args.Skip(1).ToList());
    }

    /// <summary>Analyse <c>rgl index build [dossier] [-o fichier]</c>.</summary>
    private static CommandLine? ParseIndex(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        if (args.Count < 2 || args[1] != "build")
        {
            diagnostics.Error("usage : rgl index build [dossier] [-o fichier]");
            return null;
        }
        string? folder = null;
        string? output = null;
        for (var i = 2; i < args.Count; i++)
        {
            if (args[i] == "-o" && i + 1 < args.Count) output = args[++i];
            else if (!args[i].StartsWith('-') && folder is null) folder = args[i];
            else
            {
                diagnostics.Error($"argument inattendu « {args[i]} » pour « rgl index build » (usage : rgl index build [dossier] [-o fichier])");
                return null;
            }
        }
        return new CommandLine(CommandKind.Index, Directory: folder, Output: output);
    }

    /// <summary>Analyse <c>rgl run script [-- arguments]</c>.</summary>
    private static CommandLine? ParseRun(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        var separator = args.ToList().IndexOf("--");
        var before = separator < 0 ? args.Skip(1).ToList() : args.Skip(1).Take(separator - 1).ToList();
        var program = separator < 0 ? new List<string>() : args.Skip(separator + 1).ToList();
        if (before.Count != 1 || before[0].StartsWith('-'))
        {
            diagnostics.Error("usage : rgl run <script> [-- arguments]");
            return null;
        }
        return new CommandLine(CommandKind.Run, PackageArguments: before, ProgramArgs: program);
    }

    /// <summary>
    /// Analyse <c>rgl add|remove|restore|tree|outdated|update|publish [adresse] [-d dossier] [--dry-run]</c> : <c>add</c> et <c>remove</c> veulent une adresse,
    /// <c>update</c> en accepte une, les autres aucune ; <c>--dry-run</c> n'existe que pour <c>publish</c>.
    /// </summary>
    private static CommandLine? ParsePackage(PackageAction action, IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        string? directory = null;
        var dryRun = false;
        var positional = new List<string>();
        var name = args[0];
        for (var i = 1; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "-d":
                    if (i + 1 >= args.Count)
                    {
                        diagnostics.Error($"« -d » attend un dossier : rgl {name} -d <dossier>");
                        return null;
                    }
                    directory = args[++i];
                    break;
                case "--dry-run" when action == PackageAction.Publish:
                    dryRun = true;
                    break;
                default:
                    if (args[i].StartsWith('-'))
                    {
                        diagnostics.Error($"option inconnue « {args[i]} » pour « rgl {name} »" + (action == PackageAction.Publish ? " (options : -d, --dry-run)" : " (option : -d)"));
                        return null;
                    }
                    positional.Add(args[i]);
                    break;
            }
        }

        var (min, max, usage) = action switch
        {
            PackageAction.Add => (1, 1, "rgl add <hôte/compte/dépôt>[@version]"),
            PackageAction.Remove => (1, 1, "rgl remove <hôte/compte/dépôt>"),
            PackageAction.Update => (0, 1, "rgl update [<hôte/compte/dépôt>]"),
            _ => (0, 0, $"rgl {name}"),
        };
        if (positional.Count < min || positional.Count > max)
        {
            diagnostics.Error($"usage : {usage}");
            return null;
        }
        return new CommandLine(CommandKind.Package, Directory: directory, PackageCommand: action, PackageArguments: positional, DryRun: dryRun);
    }

    /// <summary>Analyse <c>rgl setup [--force] [--add-to-path | --no-path]</c>.</summary>
    private static CommandLine? ParseSetup(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        bool force = false, addToPath = false, noPath = false;
        for (var i = 1; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--force": force = true; break;
                case "--add-to-path": addToPath = true; break;
                case "--no-path": noPath = true; break;
                default:
                    diagnostics.Error($"option inconnue « {args[i]} » pour « rgl setup » (options : --force, --add-to-path, --no-path)");
                    return null;
            }
        }
        if (addToPath && noPath)
        {
            diagnostics.Error("« --add-to-path » et « --no-path » s'excluent");
            return null;
        }
        return new CommandLine(CommandKind.Setup, Force: force, AddToPath: addToPath, NoPath: noPath);
    }

    /// <summary>Analyse <c>rgl precast export [fichier.rgl | -d dossier] [-o fichier]</c>.</summary>
    private static CommandLine? ParsePrecast(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        if (args.Count < 2 || args[1] != "export")
        {
            diagnostics.Error("« rgl precast » attend « export »");
            return null;
        }
        string? file = null, directory = null, output = null;
        for (var i = 2; i < args.Count; i++)
        {
            if (args[i] is "-d" or "-o")
            {
                if (i + 1 >= args.Count)
                {
                    diagnostics.Error($"l'option « {args[i]} » attend une valeur");
                    return null;
                }
                if (args[i] == "-d") directory = args[++i];
                else output = args[++i];
            }
            else if (args[i].StartsWith('-'))
            {
                diagnostics.Error($"option inconnue « {args[i]} » pour « rgl precast export »");
                return null;
            }
            else if (file is not null)
            {
                diagnostics.Error($"un seul fichier d'entrée est attendu (reçu « {file} » puis « {args[i]} »)");
                return null;
            }
            else file = args[i];
        }
        if (file is not null && directory is not null)
        {
            diagnostics.Error("donner un fichier ou « -d <dossier> », pas les deux");
            return null;
        }
        return new CommandLine(CommandKind.Precast, file, directory ?? (file is null ? "." : null), Output: output);
    }

    /// <summary>Analyse <c>rgl format [chemin…] [--check]</c>.</summary>
    private static CommandLine? ParseFormat(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        List<string> paths = [];
        var check = false;
        for (var i = 1; i < args.Count; i++)
        {
            if (args[i] == "--check") check = true;
            else if (args[i].StartsWith('-'))
            {
                diagnostics.Error($"option inconnue « {args[i]} » pour « rgl format »");
                return null;
            }
            else paths.Add(args[i]);
        }
        return new CommandLine(CommandKind.Format, Paths: paths, CheckOnly: check);
    }

    /// <summary>
    /// Analyse <c>rgl doc [build|check] [fichier | -d dossier]</c> : sans action, le site ; <c>build</c> et <c>check</c> attendent un fichier ou <c>-d &lt;dossier&gt;</c>
    /// (exactement l'un des deux), le site accepte aussi le dossier courant ; <c>--strict</c> pour <c>check</c>, <c>--private</c> pour le site.
    /// </summary>
    private static CommandLine? ParseDoc(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        var action = args.Count >= 2 && args[1] == "build" ? DocAction.Build : args.Count >= 2 && args[1] == "check" ? DocAction.Check : DocAction.Site;
        var first = action == DocAction.Site ? 1 : 2;
        var label = action switch { DocAction.Build => "rgl doc build", DocAction.Check => "rgl doc check", _ => "rgl doc" };
        string? file = null, directory = null;
        bool strict = false, includePrivate = false, cpp = false;
        string? website = null;
        for (var i = first; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "-d":
                    if (i + 1 >= args.Count)
                    {
                        diagnostics.Error("l'option « -d » attend un dossier");
                        return null;
                    }
                    directory = args[++i];
                    break;
                case "--strict" when action == DocAction.Check:
                    strict = true;
                    break;
                case "--private" when action == DocAction.Site:
                    includePrivate = true;
                    break;
                case "--cpp" when action == DocAction.Site:
                    cpp = true;
                    break;
                case "--website" when action == DocAction.Site:
                    if (i + 1 >= args.Count || !Uri.TryCreate(args[i + 1], UriKind.Absolute, out var site) || site.Scheme is not ("http" or "https"))
                    {
                        diagnostics.Error("l'option « --website » attend une adresse http:// ou https://");
                        return null;
                    }
                    website = args[++i];
                    break;
                case var option when option.StartsWith('-'):
                    diagnostics.Error($"option inconnue « {option} » pour « {label} »");
                    return null;
                default:
                    if (file is not null)
                    {
                        diagnostics.Error($"un seul fichier d'entrée est attendu (reçu « {file} » puis « {args[i]} »)");
                        return null;
                    }
                    file = args[i];
                    break;
            }
        }

        if (file is not null && directory is not null)
        {
            diagnostics.Error("donner un fichier ou « -d <dossier> », pas les deux");
            return null;
        }
        if (action != DocAction.Site && file is null && directory is null)
        {
            diagnostics.Error($"« {label} » attend un fichier .rgl ou « -d <dossier> »");
            return null;
        }

        return new CommandLine(CommandKind.Doc, file, directory, Doc: action, Strict: strict, IncludePrivate: includePrivate, CppRuntime: cpp, Website: website);
    }

    /// <summary>Analyse <c>rgl check [fichier.rgl | -d dossier] [--all] [--strict]</c> : sans fichier ni dossier, le projet du dossier courant.</summary>
    private static CommandLine? ParseCheck(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        string? file = null, directory = null;
        bool all = false, strict = false;
        for (var i = 1; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "-d":
                    if (i + 1 >= args.Count)
                    {
                        diagnostics.Error("l'option « -d » attend un dossier");
                        return null;
                    }
                    directory = args[++i];
                    break;
                case "--all":
                    all = true;
                    break;
                case "--strict":
                    strict = true;
                    break;
                case var option when option.StartsWith('-'):
                    diagnostics.Error($"option inconnue « {option} » pour « rgl check »");
                    return null;
                default:
                    if (file is not null)
                    {
                        diagnostics.Error($"un seul fichier d'entrée est attendu (reçu « {file} » puis « {args[i]} »)");
                        return null;
                    }
                    file = args[i];
                    break;
            }
        }

        if (file is not null && directory is not null)
        {
            diagnostics.Error("donner un fichier ou « -d <dossier> », pas les deux");
            return null;
        }
        return new CommandLine(CommandKind.Check, file, directory, Strict: strict, All: all);
    }

    /// <summary>
    /// Analyse <c>rgl descriptor en-tête --class Classe [--name Nom] [-o fichier] [-I dossier]…</c> : un en-tête et une classe, le reste est facultatif.
    /// </summary>
    private static CommandLine? ParseDescriptor(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        string? header = null, cppClass = null, name = null, output = null;
        List<string> includes = [];
        for (var i = 1; i < args.Count; i++)
        {
            string? Value(string option)
            {
                if (i + 1 < args.Count) return args[++i];
                diagnostics.Error($"l'option « {option} » attend une valeur");
                return null;
            }

            switch (args[i])
            {
                case "--class":
                    if ((cppClass = Value("--class")) is null) return null;
                    break;
                case "--name":
                    if ((name = Value("--name")) is null) return null;
                    break;
                case "-o":
                    if ((output = Value("-o")) is null) return null;
                    break;
                case "-I":
                    if (Value("-I") is not { } include) return null;
                    includes.Add(include);
                    break;
                case var option when option.StartsWith('-'):
                    diagnostics.Error($"option inconnue « {option} » pour « rgl descriptor »");
                    return null;
                default:
                    if (header is not null)
                    {
                        diagnostics.Error($"un seul en-tête est attendu (reçu « {header} » puis « {args[i]} »)");
                        return null;
                    }
                    header = args[i];
                    break;
            }
        }

        if (header is null || cppClass is null)
        {
            diagnostics.Error("« rgl descriptor » attend un en-tête et « --class Classe » : rgl descriptor lib/counter.hpp --class demo::Counter");
            return null;
        }
        return new CommandLine(CommandKind.Descriptor, header, Class: cppClass, Name: name, Output: output, Includes: includes);
    }

    /// <summary>Analyse <c>rgl cache --size</c> ou <c>rgl cache clear</c> : exactement l'une des deux.</summary>
    private static CommandLine? ParseCache(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        if (args.Count != 2 || args[1] is not ("--size" or "clear"))
        {
            diagnostics.Error("« rgl cache » attend « --size » (la taille du cache) ou « clear » (le vide)");
            return null;
        }
        return new CommandLine(CommandKind.Cache, Cache: args[1] == "clear" ? CacheAction.Clear : CacheAction.Size);
    }

    /// <summary>Analyse une commande qui n'accepte aucun argument (<c>rgl init</c>).</summary>
    private static CommandLine? ParseNoArguments(CommandKind command, IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        if (args.Count > 1)
        {
            diagnostics.Error($"« rgl {args[0]} » ne prend pas d'argument (reçu « {args[1]} »)");
            return null;
        }
        return new CommandLine(command);
    }

    /// <summary>Analyse <c>rgl init</c> et son squelette web optionnel.</summary>
    private static CommandLine? ParseInit(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        if (args.Count == 1) return new CommandLine(CommandKind.Init);
        if (args.Count == 2 && args[1] == "--web") return new CommandLine(CommandKind.Init, Web: true);
        if (args.Count == 2 && args[1] == "--package") return new CommandLine(CommandKind.Init, AsPackage: true);
        diagnostics.Error($"option inconnue « {args[1]} » pour « rgl init » (options disponibles : --web, --package)");
        return null;
    }



    /// <summary>Retient le profil demandé ; un seul profil par commande.</summary>
    private static bool _ChooseProfile(ref string? chosen, string name, DiagnosticBag diagnostics)
    {
        if (chosen is null)
        {
            chosen = name;
            return true;
        }
        diagnostics.Error($"un seul profil par commande : « {chosen} » et « {name} » sont demandés");
        return false;
    }

    /// <summary>
    /// Analyse les arguments de <c>compile</c> et <c>exec</c> : un fichier ou <c>-d &lt;dossier&gt;</c>
    /// (exactement l'un des deux), <c>--emit-cpp</c>, et pour <c>exec</c> les arguments du programme
    /// après <c>--</c>. Toutes les erreurs sont signalées avant d'abandonner, sauf celles qui
    /// empêchent de lire la suite.
    /// </summary>
    private static CommandLine? ParseBuild(CommandKind command, IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        var name = args[0];
        string? file = null;
        string? directory = null;
        var emitCpp = false;
        var emitAsm = false;
        var explainVectorization = false;
        var countAllocations = false;
        var timings = false;
        var explainOptimizations = false;
        var release = false;
        var locked = false;
        var oldCompiler = false;
        string? profileName = null;
        IReadOnlyList<string> programArgs = [];
        var ok = true;

        for (var i = 1; i < args.Count; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--":
                    if (command != CommandKind.Exec)
                    {
                        diagnostics.Error("« -- » n'a de sens qu'avec « rgl exec » : il précède les arguments du programme");
                        return null;
                    }
                    programArgs = [.. args.Skip(i + 1)];
                    i = args.Count;
                    break;
                case "-d":
                    if (i + 1 >= args.Count)
                    {
                        diagnostics.Error("l'option « -d » attend un dossier");
                        return null;
                    }
                    if (directory is not null)
                    {
                        diagnostics.Error("l'option « -d » est donnée plusieurs fois");
                        ok = false;
                    }
                    directory = args[++i];
                    break;
                case "--emit-cpp":
                    emitCpp = true;
                    break;
                case "--emit-asm":
                    emitAsm = true;
                    break;
                case "--explain-optimizations":
                    explainOptimizations = true;
                    break;
                case "--count-allocations":
                    countAllocations = true;
                    break;
                case "--timings":
                    timings = true;
                    break;
                case "--locked":
                    locked = true;
                    break;
                case "--old-compiler":
                    oldCompiler = true;
                    break;
                case "--explain-vectorization":
                    explainVectorization = true;
                    break;
                case "--release":
                    release = true;
                    if (!_ChooseProfile(ref profileName, "release", diagnostics)) ok = false;
                    break;
                case "--release=size":
                    if (!_ChooseProfile(ref profileName, "size", diagnostics)) ok = false;
                    break;
                case "--debug":
                    if (!_ChooseProfile(ref profileName, "debug", diagnostics)) ok = false;
                    break;
                case "--profile":
                    if (i + 1 >= args.Count)
                    {
                        diagnostics.Error("l'option « --profile » attend le nom d'un profil");
                        return null;
                    }
                    if (!_ChooseProfile(ref profileName, args[++i], diagnostics)) ok = false;
                    break;
                default:
                    if (arg.StartsWith('-'))
                    {
                        diagnostics.Error($"option inconnue « {arg} » pour « rgl {name} »");
                        ok = false;
                    }
                    else if (file is not null)
                    {
                        diagnostics.Error($"un seul fichier d'entrée est attendu (reçu « {file} » puis « {arg} »)");
                        ok = false;
                    }
                    else
                    {
                        file = arg;
                    }
                    break;
            }
        }

        if (!ok)
            return null;

        if (file is not null && directory is not null)
        {
            diagnostics.Error("donner un fichier ou « -d <dossier> », pas les deux");
            return null;
        }
        if (file is null && directory is null)
        {
            diagnostics.Error($"« rgl {name} » attend un fichier .rgl ou « -d <dossier> »");
            return null;
        }

        return new CommandLine(command, file, directory, emitCpp, programArgs, release, emitAsm, ExplainVectorization: explainVectorization, Profile: profileName, CountAllocations: countAllocations, Timings: timings, ExplainOptimizations: explainOptimizations, Locked: locked, OldCompiler: oldCompiler);
    }

    /// <summary>
    /// Analyse <c>rgl test [fichier.test.rgl | -d dossier] [--filter texte] [--release | --debug | --profile nom]</c> : sans fichier ni dossier, le dossier courant.
    /// </summary>
    private static CommandLine? ParseTest(IReadOnlyList<string> args, DiagnosticBag diagnostics)
    {
        string? file = null, directory = null, filter = null, profile = null;
        var release = false;
        var ok = true;
        for (var i = 1; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "-d" or "--filter" or "--profile":
                    if (i + 1 >= args.Count)
                    {
                        diagnostics.Error($"l'option « {args[i]} » attend une valeur");
                        return null;
                    }
                    var value = args[i + 1];
                    switch (args[i])
                    {
                        case "-d": directory = value; break;
                        case "--filter": filter = value; break;
                        default: if (!_ChooseProfile(ref profile, value, diagnostics)) ok = false; break;
                    }
                    i++;
                    break;
                case "--release":
                    release = true;
                    if (!_ChooseProfile(ref profile, "release", diagnostics)) ok = false;
                    break;
                case "--release=size":
                    if (!_ChooseProfile(ref profile, "size", diagnostics)) ok = false;
                    break;
                case "--debug":
                    if (!_ChooseProfile(ref profile, "debug", diagnostics)) ok = false;
                    break;
                case var option when option.StartsWith('-'):
                    diagnostics.Error($"option inconnue « {option} » pour « rgl test »");
                    ok = false;
                    break;
                default:
                    if (file is not null)
                    {
                        diagnostics.Error($"un seul fichier de test est attendu (reçu « {file} » puis « {args[i]} »)");
                        ok = false;
                    }
                    else file = args[i];
                    break;
            }
        }
        if (!ok) return null;
        if (file is not null && directory is not null)
        {
            diagnostics.Error("donner un fichier ou « -d <dossier> », pas les deux");
            return null;
        }
        return new CommandLine(CommandKind.Test, file, file is null ? directory ?? "." : null, Release: release, Profile: profile, Filter: filter);
    }
}
