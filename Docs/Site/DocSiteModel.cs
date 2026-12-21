namespace Rgl.Docs.Site;

/// <summary>Ce que le site se construit de : le projet, son README et les déclarations déjà collectées.</summary>
/// <param name="ProjectName">Le nom du projet.</param>
/// <param name="Version">La version du manifeste, ou <see langword="null"/>.</param>
/// <param name="Readme">Le texte du <c>README.md</c>, ou <see langword="null"/> s'il n'y en a pas.</param>
/// <param name="Entries">Les déclarations du projet, tous fichiers confondus.</param>
/// <param name="ModuleDescriptions">La <c>description:</c> de l'en-tête de chaque fichier forge, par nom de module.</param>
/// <param name="Root">Le dossier du projet, pour écrire les chemins des sources relatifs.</param>
/// <param name="IncludePrivate">Vrai pour écrire aussi ce qu'un autre fichier ne peut pas voir (<c>--private</c>).</param>
/// <param name="Language">La langue de la page (<c>lang</c> de <c>html</c>).</param>
/// <param name="CppRuntime">Vrai si le site est accompagné de la documentation Doxygen du runtime C++ (<c>cpp/</c>) : le menu y mène.</param>
/// <param name="Website">L'adresse du site web de RGL : <c>index.html</c> y redirige (l'accueil du site de documentation devient <c>accueil.html</c>) et le menu a un bouton « Site web ». Rien si <c>null</c>.</param>
/// <param name="UseStd">Vrai pour la std : ses modules s'importent par <c>use &lt;Module&gt;</c> au lieu de <c>import Module</c>.</param>
internal sealed record DocSiteInput(
    string ProjectName,
    string? Version,
    string? Readme,
    IReadOnlyList<DocEntry> Entries,
    IReadOnlyDictionary<string, string> ModuleDescriptions,
    string Root,
    bool IncludePrivate = false,
    string Language = "fr",
    bool UseStd = false,
    bool CppRuntime = false,
    string? Website = null);

/// <summary>Un fichier du site, au chemin relatif à <c>out/docs</c> (séparateur <c>/</c>).</summary>
internal sealed record DocSiteFile(string Path, string Content);
