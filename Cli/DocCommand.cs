using Rgl.Diagnostics;
using Rgl.Docs;
using Rgl.Build.Toolchain;
using Rgl.Docs.Site;
using Rgl.Project;
using Rgl.Project.Packages;
using Rgl.Text;

namespace Rgl.Cli;

/// <summary>
/// <c>rgl doc</c> (le site), <c>rgl doc build</c> et <c>rgl doc check</c> : lisent les commentaires <c>///</c> du projet, de ses fichiers importés et de la std
/// (pour résoudre les références), puis vérifient ceux du projet ou écrivent la référence de son API. La documentation n'est
/// jamais lue par <c>compile</c> : elle ne fait pas échouer un build.
/// </summary>
internal static class DocCommand
{
    /// <summary>Dossier, dans <c>out</c>, où <c>rgl doc build</c> écrit.</summary>
    private const string OutputFolder = "docs";

    /// <summary>Variable d'environnement qui donne l'adresse du site web quand <c>--website</c> n'est pas écrit.</summary>
    private const string WebsiteVariable = "RGL_WEBSITE_URL";

    public static int Run(CommandLine commandLine, CliContext context, DiagnosticBag diagnostics)
    {
        var load = new DiagnosticBag();
        var documents = new DiagnosticBag();
        var code = Load(commandLine, context, load, documents, out var project, out var entries, out var own, out var descriptions);
        _Report(load, context);
        if (code != CliRunner.Success) return code;

        _Report(documents, context);
        var documented = entries.Where(e => own.Contains(e.Module) && e.Comment is not null).ToList();
        var ownEntries = entries.Where(e => own.Contains(e.Module)).ToList();

        if (commandLine.Doc == DocAction.Check)
        {
            var warnings = documents.Items.Count(d => d.Level == DiagnosticLevel.Warning);
            context.Out.WriteLine($"Documentation : {documented.Count} élément(s) documenté(s) sur {ownEntries.Count}, {warnings} avertissement(s).");
            return commandLine.Strict && warnings > 0 ? CliRunner.Failure : CliRunner.Success;
        }

        var folder = Path.Combine(project!.RootDirectory, "out", OutputFolder);
        if (commandLine.Doc == DocAction.Site)
        {
            var doxygen = context.Doxygen ?? new ProcessDoxygenRunner(context.CacheRoot);
            string? runtime = null;
            if (commandLine.CppRuntime)
            {
                if (!doxygen.IsAvailable)
                {
                    context.Error.WriteLine("erreur : « rgl doc --cpp » a besoin de Doxygen, introuvable. Lance « rgl setup » pour l'installer (ou mets-le dans le PATH, ou donne son chemin par la variable RGL_DOXYGEN).");
                    return CliRunner.Failure;
                }
                runtime = EmbeddedRuntime.Extract(context.CacheRoot);
                if (runtime is null)
                {
                    context.Error.WriteLine("erreur : les sources du runtime C++ ne sont pas disponibles.");
                    return CliRunner.Failure;
                }
            }
            var website = commandLine.Website ?? (Environment.GetEnvironmentVariable(WebsiteVariable) is { Length: > 0 } fromEnvironment ? fromEnvironment : null);
            if (website is not null && !(Uri.TryCreate(website, UriKind.Absolute, out var site) && site.Scheme is "http" or "https"))
            {
                context.Error.WriteLine($"erreur : l'adresse du site web « {website} » (--website ou {WebsiteVariable}) doit être une adresse http:// ou https://.");
                return CliRunner.Failure;
            }
            var readmePath = Path.Combine(project.RootDirectory, "README.md");
            var input = new DocSiteInput(project.Name, project.Manifest?.Version, File.Exists(readmePath) ? File.ReadAllText(readmePath) : null, ownEntries, descriptions, project.RootDirectory,
                commandLine.IncludePrivate, CppRuntime: runtime is not null, Website: website);
            var pages = DocSiteBuilder.Build(input);
            DocSiteWriter.Write(folder, pages);
            File.WriteAllText(Path.Combine(folder, "api.json"), DocExporter.Json(project.Name, ownEntries));
            File.WriteAllText(Path.Combine(folder, "api.xml"), DocExporter.Xml(project.Name, ownEntries));
            if (runtime is not null)
            {
                var cppFolder = Path.Combine(folder, CppRuntimeDocs.Folder);
                Directory.CreateDirectory(cppFolder);
                var configuration = Path.Combine(folder, "Doxyfile");
                File.WriteAllText(configuration, CppRuntimeDocs.Doxyfile(runtime, cppFolder));
                var result = doxygen.Run(folder, configuration);
                File.Delete(configuration);
                if (result is not { Exit: 0 })
                {
                    context.Error.WriteLine("erreur : Doxygen a échoué" + (result is { } failed ? " :\n" + failed.Output : "."));
                    return CliRunner.Failure;
                }
                CppRuntimeDocs.LinkBack(cppFolder, website is null ? "index.html" : "accueil.html");
            }
            context.Out.WriteLine($"Site de documentation écrit dans {Path.GetRelativePath(context.WorkingDirectory, folder)} (index.html, {pages.Count(p => p.Path.StartsWith("api/", StringComparison.Ordinal))} page(s) d'API, api.json, api.xml) : {documented.Count} élément(s) documenté(s) sur {ownEntries.Count}.");
            return CliRunner.Success;
        }

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "api.json"), DocExporter.Json(project.Name, ownEntries));
        File.WriteAllText(Path.Combine(folder, "api.xml"), DocExporter.Xml(project.Name, ownEntries));
        context.Out.WriteLine($"Documentation écrite dans {Path.GetRelativePath(context.WorkingDirectory, folder)} (api.json, api.xml) : {documented.Count} élément(s) documenté(s) sur {ownEntries.Count}.");
        return CliRunner.Success;
    }

    /// <summary>
    /// Charge le projet et lit la documentation de tous ses fichiers. Les erreurs du projet vont à <paramref name="load"/>, les
    /// problèmes de documentation à <paramref name="documents"/>.
    /// </summary>
    private static int Load(CommandLine commandLine, CliContext context, DiagnosticBag load, DiagnosticBag documents,
        out RglProject? project, out IReadOnlyList<DocEntry> entries, out HashSet<string> own, out Dictionary<string, string> descriptions)
    {
        entries = [];
        own = [];
        descriptions = [];
        project = RglProject.Load(commandLine.File, commandLine.Directory, context.WorkingDirectory, load);
        if (project is null) return CliRunner.Failure;

        var source = SourceText.FromPath(project.EntryFile, load);
        if (source is null) return CliRunner.Failure;

        var graph = PackageResolver.ForProject(project, context.CacheRoot, context.Packages, locked: false, load);
        if (graph is null) return CliRunner.Failure;
        var modules = SourceGraph.Load(source, project.RootDirectory, load, project.Manifest?.Exclude, toolchain: context.Toolchain, nativeCache: Path.Combine(context.CacheRoot, "native"), nativePolicy: new NativePolicy(project.Manifest, project.RootDirectory, graph), packages: PackageContext.For(project, graph));
        if (modules is null) return CliRunner.Failure;

        var all = new List<DocEntry>();
        foreach (var module in modules)
        {
            // Les commentaires de la std ne se vérifient pas ici : ils ne servent qu'à résoudre les références.
            var isOwn = !StdLibrary.Contains(module.Unit.Span.Source.Path);
            all.AddRange(DocCollector.Collect(module.Name, module.Unit, isOwn ? documents : null));
            if (isOwn)
            {
                own.Add(module.Name);
                if (module.Unit.Header?.Description is { } description) descriptions[module.Name] = description.Text.Trim().Trim('\'', '"');
            }
        }

        DocValidator.Validate(all, documents, own);
        entries = all;
        return CliRunner.Success;
    }

    private static void _Report(DiagnosticBag diagnostics, CliContext context) =>
        new DiagnosticRenderer(context.WorkingDirectory, context.Color).Write(context.Error, diagnostics.Items);
}
