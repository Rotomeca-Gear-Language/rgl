using Rgl.Binding;
using Rgl.Build.Icons;
using Rgl.Build.Toolchain;
using Rgl.Diagnostics;
using Rgl.Emit;
using Rgl.IR;
using Rgl.Native;
using Rgl.Parsing;
using Rgl.Paper;
using Rgl.Project;
using Rgl.Project.Packages;
using Rgl.Syntax;
using Rgl.Text;

namespace Rgl.Build;

/// <summary>Ce que produit un build : où il s'arrête.</summary>
internal enum BuildOutput
{
    /// <summary>Jusqu'à l'exécutable.</summary>
    Executable,

    /// <summary>Seulement le C++ généré (<c>--emit-cpp</c>), sans appel à Clang.</summary>
    Cpp,

    /// <summary>Le C++ généré et son assembleur (<c>--emit-asm</c>), sans édition de liens.</summary>
    Assembly,

    /// <summary>Le C++ compilé avec optimisations, et les remarques de Clang sur la vectorisation des boucles (<c>--explain-vectorization</c>) rendues en diagnostics.</summary>
    Vectorization,

    /// <summary>Seulement la transpilation, et ce que le compilateur a optimisé ou refusé d'optimiser (<c>--explain-optimizations</c>), rendu en diagnostics.</summary>
    Optimizations,
}

/// <summary>Résultat d'un build réussi.</summary>
/// <param name="CppDirectory">Dossier du cache où le C++ généré est écrit.</param>
/// <param name="Executable">Binaire produit ; absent avec <c>--emit-cpp</c> et <c>--emit-asm</c>.</param>
/// <param name="Assembly">Assembleur produit avec <c>--emit-asm</c> ; absent sinon.</param>
internal sealed record BuildResult(string CppDirectory, string? Executable, string? Assembly = null);

/// <summary>Chaîne complète d'un build : source RGL → C++ dans le cache → binaire.</summary>
internal static class BuildPipeline
{
    /// <summary>Lance le build ; renvoie <c>null</c> si une erreur a été signalée.</summary>
    /// <param name="project">Projet à compiler.</param>
    /// <param name="cacheRoot">Racine du cache, où le C++ est écrit.</param>
    /// <param name="output">Où le build s'arrête : exécutable, C++ seul, ou assembleur.</param>
    /// <param name="profile">Debug (informations pour déboguer) ou release (vitesse, puis taille).</param>
    /// <param name="toolchain">Chaîne de compilation C++ ; <see langword="null"/> si elle est introuvable.</param>
    /// <param name="diagnostics">Reçoit les diagnostics du build.</param>
    /// <param name="packages">D'où viennent les archives des paquets ; Internet sans valeur.</param>
    /// <param name="lockedPackages">Vrai (<c>--locked</c>) : <c>rgl.lock</c> n'est pas modifié, et doit être à jour.</param>
    /// <param name="timings">Reçoit le temps de chaque phase (<c>--timings</c>) ; <see langword="null"/> pour ne rien mesurer.</param>
    /// <param name="entrySource">Le texte du fichier d'entrée à la place de celui du disque (<c>rgl test</c> y ajoute son train) ; <see langword="null"/> pour le lire.</param>
    public static BuildResult? Run(RglProject project, string cacheRoot, BuildOutput output, BuildProfile profile, ICompilerToolchain? toolchain, DiagnosticBag diagnostics, IPackageSource? packages = null, bool lockedPackages = false, PhaseTimings? timings = null, SourceText? entrySource = null)
    {
        timings ??= new PhaseTimings();
        var assets = ProjectAssets.Resolve(project, diagnostics);
        if (assets is null) return null;

        // Les paquets du projet : récupérés, vérifiés contre rgl.lock (écrit s'il change) avant de lire le moindre fichier.
        var packageGraph = timings.Measure("paquets", () => PackageResolver.ForProject(project, cacheRoot, packages, lockedPackages, diagnostics));
        if (packageGraph is null) return null;
        var projectDirectory = Cache.ProjectDirectory(cacheRoot, project);
        var cppDirectory = Path.Combine(projectDirectory, "cpp");
        Directory.CreateDirectory(cppDirectory);

        var source = entrySource ?? SourceText.FromPath(project.EntryFile, diagnostics);
        if (source is null) return null;

        // Le fichier d'entrée et les fichiers qu'il importe, lus et analysés : le binder ne reçoit que des arbres complets.
        var policy = new NativePolicy(project.Manifest, project.RootDirectory, packageGraph);
        var modules = timings.Measure("lecture et analyse des fichiers (projet et std)", () => SourceGraph.Load(source, project.RootDirectory, diagnostics, project.Manifest?.Exclude, toolchain: toolchain, nativeCache: Path.Combine(cacheRoot, "native"), nativePolicy: policy, packages: PackageContext.For(project, packageGraph)));
        if (modules is null) return null;

        var manifest = project.Manifest;
        if (!(manifest?.AcceptsUnstable ?? false) && UnstableFeatures.Find(modules) is { Count: > 0 } unstable)
            diagnostics.Warning(
                $"ce programme emploie des fonctionnalités instables ({string.Join(", ", unstable)}) : elles peuvent changer dans une version mineure ; écris \"unstable\": true dans {ProjectManifest.FileName} pour assumer ce risque",
                project.EntryFile, DiagnosticCodes.UnstableFeature);
        var program = timings.Measure("liaison (binder)", () => new Binder(diagnostics, manifest?.OverflowFor(profile) ?? OverflowMode.Checked,
            manifest is null ? ProjectManifest.DefaultRecursionLimit : manifest.RecursionLimit, manifest?.Safe ?? false, manifest?.BoundedLoops ?? false, policy).Bind(modules));
        if (program is null) return null;

        var mainCpp = Path.Combine(cppDirectory, "main.cpp");
        var cpp = timings.Measure("émission du C++", () => CppEmitter.Emit(program, project.EntryFile));
        File.WriteAllText(mainCpp, cpp.Code);
        foreach (var unit in cpp.NativeUnits ?? []) File.WriteAllText(Path.Combine(cppDirectory, unit.Name + ".rgl.gen.cpp"), unit.Code);
        if (output == BuildOutput.Optimizations)
        {
            foreach (var note in cpp.Notes ?? [])
            {
                if (note.Refused) diagnostics.Warning(note.Span, DiagnosticCodes.OptimizationRefused, note.Message, "non optimisé", note.Reasons?.ToArray());
                else diagnostics.Info(note.Span, DiagnosticCodes.OptimizationApplied, note.Message, "optimisé");
            }
            return new BuildResult(cppDirectory, null);
        }
        if (output == BuildOutput.Cpp) return new BuildResult(cppDirectory, null);

        if (toolchain is null)
        {
            diagnostics.Add(new Diagnostic(DiagnosticLevel.Error, "chaîne de compilation introuvable : Zig n'est pas installé",
                Help: ["lance : rgl setup",
                       "« --emit-cpp » produit le C++ sans avoir besoin de Zig"]));
            return null;
        }

        var profileName = profile.ToString().ToLowerInvariant();
        var log = Path.Combine(projectDirectory, "build.log");
        ToolchainResult result;

        if (output == BuildOutput.Vectorization)
        {
            result = toolchain.ExplainVectorization(mainCpp, profile, _WithProjectSettings(cpp.Natives, manifest));
            File.WriteAllText(log, result.Log);
            if (result.Success)
            {
                VectorizationReport.Report(result.Log, File.ReadAllText(mainCpp), diagnostics);
                return new BuildResult(cppDirectory, null);
            }
        }
        else if (output == BuildOutput.Assembly)
        {
            // L'assembleur reste dans le cache, rangé par profil : ses optimisations sont celles du profil.
            var assembly = Path.Combine(projectDirectory, "asm", profileName, "main.s");
            result = toolchain.EmitAssembly(mainCpp, assembly, profile, _WithProjectSettings(cpp.Natives, manifest));
            File.WriteAllText(log, result.Log);
            if (result.Success) return new BuildResult(cppDirectory, null, assembly);
        }
        else
        {
            // L'exécutable va dans le projet (out/debug, out/release) ; le cache ne garde que les fichiers intermédiaires.
            var executable = Path.Combine(project.RootDirectory, "out", profileName, OperatingSystem.IsWindows() ? project.Name + ".exe" : project.Name);
            // L'icône du programme : celle du manifeste, ou celle de RGL par défaut.
            var icon = ProgramIcon.Prepare(project, Path.Combine(projectDirectory, "icon"), diagnostics);

            // Le C++ des composants écrits en C++ se compile d'abord, avec les exceptions : s'il ne compile pas, c'est l'erreur du fichier de l'utilisateur.
            List<CLibrary> natives = [.. _WithProjectSettings(cpp.Natives, manifest)];

            // Les inclusions et définitions de tous les réglages natifs valent pour chaque unité C++ et chaque source : une bibliothèque se compile comme le programme qui l'utilise.
            var shared = natives.SelectMany(n => n.IncludeDirectories).Distinct().ToArray();

            // Les fichiers C et C++ des réglages (clé « sources ») : un objet chacun, rangé avec le C++ engendré, lié au programme.
            var sourceObjects = new List<NativeLibrary>();
            foreach (var sourceFile in natives.Select(n => n.Settings).OfType<NativeSettings>().SelectMany(s => s.Sources).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var sourceName = Path.GetFileNameWithoutExtension(sourceFile) + "-" + Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(sourceFile)))[..8];
                var sourceObject = Path.Combine(cppDirectory, "sources", sourceName + ".o");
                var compiledSource = toolchain.CompileNativeUnit(sourceFile, sourceObject, profile, [Path.GetDirectoryName(sourceFile)!, .. shared]);
                File.WriteAllText(log, compiledSource.Log);
                if (!compiledSource.Success)
                {
                    var lines = compiledSource.Log.Split(new[] { (char)10 }, StringSplitOptions.RemoveEmptyEntries).Where(l => !l.StartsWith("$ ", StringComparison.Ordinal)).Take(8).Select(l => l.TrimEnd()).ToArray();
                    diagnostics.Add(new Diagnostic(DiagnosticLevel.Error, $"{Path.GetFileName(sourceFile)} ne compile pas", sourceFile, Code: DiagnosticCodes.NativeCodeFailed, Help: lines));
                    return null;
                }
                sourceObjects.Add(new NativeLibrary(sourceObject, false));
            }
            if (sourceObjects.Count > 0)
                natives.Add(new CLibrary([], [], null, Settings: new NativeSettings([], [], [], sourceObjects, [], [])));

            foreach (var unit in cpp.NativeUnits ?? [])
            {
                var generated = Path.Combine(cppDirectory, unit.Name + ".rgl.gen.cpp");
                var objectFile = Path.Combine(cppDirectory, unit.Name + ".rgl.o");
                var compiled = toolchain.CompileNativeUnit(generated, objectFile, profile, [Path.GetDirectoryName(unit.SourcePath)!, .. unit.IncludeDirectories ?? [], .. shared]);
                File.WriteAllText(log, compiled.Log);
                if (!compiled.Success)
                {
                    var lines = compiled.Log.Split(new[] { (char)10 }, StringSplitOptions.RemoveEmptyEntries).Where(l => !l.StartsWith("$ ", StringComparison.Ordinal)).Take(8).Select(l => l.TrimEnd()).ToArray();
                    diagnostics.Add(new Diagnostic(DiagnosticLevel.Error, $"le C++ de {Path.GetFileName(unit.SourcePath)} ne compile pas", unit.SourcePath, Code: DiagnosticCodes.NativeCodeFailed, Help: lines));
                    return null;
                }
                natives.Add(new CLibrary([], [], objectFile));
            }

            result = toolchain.BuildExecutable(mainCpp, executable, profile, cpp.Components, icon, natives);
            foreach (var (phase, time) in result.Phases ?? []) timings.Add(phase, time);
            File.WriteAllText(log, result.Log);
            if (result.Success)
            {
                if (!ProjectAssets.Copy(assets, executable, diagnostics)) return null;
                if (PaperCompiler.ProjectUsesPaper(project.RootDirectory))
                {
                    var outputDirectory = Path.GetDirectoryName(executable)!;
                    if (!PaperBrowserRuntime.CopyTo(outputDirectory, diagnostics)
                        || !PaperWebAssembly.Build(toolchain, cppDirectory, outputDirectory, profile, diagnostics)) return null;
                }
                return new BuildResult(cppDirectory, executable);
            }
        }

        // Le binder a tout vérifié : si le C++ ne compile pas, c'est un bug du transpileur, jamais
        // une erreur de l'utilisateur. La sortie brute de Clang n'est pas montrée, elle est dans le journal.
        diagnostics.Add(new Diagnostic(DiagnosticLevel.Error,
            $"erreur interne du compilateur : le C++ généré ne compile pas avec {toolchain.Name}", project.EntryFile,
            Help: ["c'est un bug du transpileur, pas une erreur dans ton programme",
                   $"le détail est dans {log}, et le C++ dans {mainCpp}"]));
        return null;
    }

    /// <summary>
    /// Les bibliothèques natives du programme, avec en tête les réglages du manifeste (clé <c>native</c>) : une bibliothèque sans en-tête, qui ne porte que ses inclusions,
    /// définitions, sources et bibliothèques à lier.
    /// </summary>
    private static IReadOnlyList<CLibrary> _WithProjectSettings(IReadOnlyList<CLibrary>? natives, ProjectManifest? manifest)
    {
        if (manifest is null || manifest.Native.IsEmpty) return natives ?? [];
        return [new CLibrary([], [.. manifest.Native.PreprocessorOptions], null, Settings: manifest.Native), .. natives ?? []];
    }
}
