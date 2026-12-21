using System.Text;
using System.Text.RegularExpressions;

namespace Rgl.Docs.Site;

/// <summary>
/// Construit le site statique d'un projet à partir des déclarations déjà collectées (comme <see cref="DocExporter"/>, sans nouvelle lecture du source) :
/// <c>index.html</c> (le README) et une page par déclaration de premier niveau sous <c>api/&lt;Module&gt;/</c>. Les liens sont relatifs : le site
/// s'ouvre depuis le disque.
/// </summary>
internal sealed partial class DocSiteBuilder
{
    [GeneratedRegex(@"<[^>]*>|\([^)]*\)")]
    private static partial Regex _Decoration();

    [GeneratedRegex(@"[^A-Za-z0-9._-]+")]
    private static partial Regex _Unsafe();

    private readonly DocSiteInput _input;
    private readonly List<DocPage> _pages = [];
    private readonly Dictionary<string, DocPage> _typePages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (DocPage Page, string? Anchor)> _symbols = new(StringComparer.Ordinal);

    private DocSiteBuilder(DocSiteInput input) => _input = input;

    /// <summary>Construit tous les fichiers du site (sans les ressources du design system, que l'écrivain copie).</summary>
    public static IReadOnlyList<DocSiteFile> Build(DocSiteInput input)
    {
        var builder = new DocSiteBuilder(input);
        builder._Plan();
        return builder._Write();
    }

    // ----- La nature d'une page -----

    internal enum PageKind { Type, Gear, Train, Constant, Extension }

    /// <summary>Une page : sa place dans le site et ce qu'elle décrit.</summary>
    internal sealed class DocPage
    {
        public required PageKind Kind { get; init; }
        public required string Module { get; init; }
        public required string Name { get; init; }
        public required string Path { get; set; }

        /// <summary>Les déclarations de la page : une seule pour un type, un train ou une constante ; une par surcharge pour un gear.</summary>
        public List<DocEntry> Entries { get; } = [];

        /// <summary>Pour un type : ses champs ou ses variantes.</summary>
        public List<DocEntry> Members { get; } = [];

        /// <summary>Les blocs <c>extend</c> dont les membres s'affichent sur cette page.</summary>
        public List<ExtensionBlock> Extensions { get; } = [];

        /// <summary>Les gears dont le résultat est ce type.</summary>
        public List<DocEntry> Creation { get; } = [];

        public DocEntry Main => Entries[0];
        public string Title { get; set; } = "";
    }

    /// <summary>Un bloc <c>extend</c> et ses membres.</summary>
    internal sealed record ExtensionBlock(DocEntry Entry, List<DocEntry> Members);

    // ----- Le plan : quelles pages, où -----

    private bool _Visible(DocEntry entry)
    {
        if (_input.IncludePrivate) return true;
        return entry.IsPublic && !entry.Name.StartsWith('_');
    }

    private void _Plan()
    {
        var entries = _input.Entries.Where(_Visible).ToList();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string PathFor(string module, string file)
        {
            var directory = _Unsafe().Replace(module, "_");
            var candidate = $"api/{directory}/{file}.html";
            for (var suffix = 2; !used.Add(candidate); suffix++) candidate = $"api/{directory}/{file}-{suffix}.html";
            return candidate;
        }

        // Les types d'abord : les autres pages s'y rattachent.
        foreach (var entry in entries.Where(e => e.Container is null && e.Kind is DocKind.Mold or DocKind.Enum or DocKind.Error or DocKind.Ingot))
        {
            var page = new DocPage { Kind = PageKind.Type, Module = entry.Module, Name = entry.Name, Path = PathFor(entry.Module, _FileName(entry.Name)), Title = _TitleOf(entry) };
            page.Entries.Add(entry);
            page.Members.AddRange(entries.Where(e => e.Container == entry.Name && e.Module == entry.Module && e.Kind is DocKind.Field or DocKind.Variant));
            _pages.Add(page);
            _typePages[entry.Module + "\0" + entry.Name] = page;
        }

        // Les gears de même nom d'un module partagent une page : une fiche par surcharge.
        foreach (var group in entries.Where(e => e.Container is null && e.Kind is DocKind.Gear or DocKind.Guard or DocKind.Emit).GroupBy(e => (e.Module, e.Name)))
        {
            var page = new DocPage { Kind = PageKind.Gear, Module = group.Key.Module, Name = group.Key.Name, Path = PathFor(group.Key.Module, _FileName(group.Key.Name)), Title = group.Key.Name };
            page.Entries.AddRange(group);
            _pages.Add(page);
        }

        foreach (var entry in entries.Where(e => e.Container is null && e.Kind is DocKind.Train or DocKind.Constant))
        {
            var page = new DocPage { Kind = entry.Kind == DocKind.Train ? PageKind.Train : PageKind.Constant, Module = entry.Module, Name = entry.Name, Path = PathFor(entry.Module, _FileName(entry.Name)), Title = entry.Name };
            page.Entries.Add(entry);
            _pages.Add(page);
        }

        // Les gears qui créent un type du même module : ils s'affichent aussi sur sa page.
        foreach (var page in _pages.Where(p => p.Kind == PageKind.Gear))
            foreach (var overload in page.Entries)
                if (_ReturnedType(overload) is { } returned && _typePages.TryGetValue(page.Module + "\0" + returned, out var type) && overload.Kind == DocKind.Gear | overload.Kind == DocKind.Guard)
                    type.Creation.Add(overload);

        // Les blocs « extend » : sur la page de leur type quand il est dans le projet, sinon sur la leur.
        var blocks = entries.Where(e => e.Kind == DocKind.Extension).OrderBy(e => e.NameSpan.Start.Value).ToList();
        var members = entries.Where(e => e.Container is not null && e.Kind is DocKind.Gear or DocKind.Guard or DocKind.Emit or DocKind.Constant).ToList();
        foreach (var block in blocks)
        {
            var extension = new ExtensionBlock(block, []);
            var next = blocks.Where(b => b.Module == block.Module && b.Name == block.Name && b.NameSpan.Start.Value > block.NameSpan.Start.Value).Select(b => (uint?)b.NameSpan.Start.Value).FirstOrDefault();
            extension.Members.AddRange(members.Where(m => m.Module == block.Module && m.Container == block.Name && m.NameSpan.Start.Value > block.NameSpan.Start.Value && (next is null || m.NameSpan.Start.Value < next)));

            var typeName = _BaseName(block.Name);
            var target = _typePages.TryGetValue(block.Module + "\0" + typeName, out var sameModule)
                ? sameModule
                : _pages.Where(p => p.Kind == PageKind.Type && p.Name == typeName).Select(p => p).DefaultIfEmpty().Single();
            if (target is not null)
            {
                target.Extensions.Add(extension);
                continue;
            }
            var own = new DocPage { Kind = PageKind.Extension, Module = block.Module, Name = block.Name, Path = PathFor(block.Module, "extend-" + _FileName(_BaseName(block.Name))), Title = block.Signature };
            own.Entries.Add(block);
            own.Extensions.Add(extension);
            _pages.Add(own);
        }

        // Ce que les références peuvent viser : « nom », « Type.membre », « Module.nom ».
        foreach (var page in _pages)
        {
            if (page.Kind == PageKind.Extension) continue;
            _symbols.TryAdd(page.Name, (page, null));
            _symbols.TryAdd(page.Module + "." + page.Name, (page, null));
            foreach (var member in page.Members)
            {
                _symbols.TryAdd(page.Name + "." + member.Name, (page, null));
                _symbols.TryAdd(page.Module + "." + page.Name + "." + member.Name, (page, null));
            }
            foreach (var extension in page.Extensions)
                foreach (var member in extension.Members)
                {
                    _symbols.TryAdd(page.Name + "." + member.Name, (page, _Anchor(member.Name)));
                    _symbols.TryAdd(member.Name, (page, _Anchor(member.Name)));
                }
        }
        foreach (var page in _pages.Where(p => p.Kind == PageKind.Extension))
            foreach (var member in page.Extensions[0].Members)
                _symbols.TryAdd(member.Name, (page, _Anchor(member.Name)));
    }

    private static string _FileName(string name) => _Unsafe().Replace(name, "_").Trim('_').Length == 0 ? "_" : _Unsafe().Replace(name, "_").Trim('_');

    /// <summary>Le nom sans ses paramètres génériques : <c>PriorityQueue&lt;T&gt;</c> → <c>PriorityQueue</c>.</summary>
    private static string _BaseName(string typeText)
    {
        var generic = typeText.IndexOf('<');
        return (generic < 0 ? typeText : typeText[..generic]).Trim();
    }

    /// <summary>Le nom avec ses paramètres génériques : <c>PriorityQueue&lt;T&gt;</c>.</summary>
    private static string _TitleOf(DocEntry entry) =>
        entry.Target.TypeParameters.Count == 0 ? entry.Name : $"{entry.Name}<{string.Join(", ", entry.Target.TypeParameters)}>";

    /// <summary>Le type qu'un gear renvoie, sans ses génériques ni son <c>?</c> ; <see langword="null"/> s'il n'en renvoie pas.</summary>
    private static string? _ReturnedType(DocEntry entry)
    {
        var at = entry.Signature.LastIndexOf("):", StringComparison.Ordinal);
        if (at < 0) return null;
        var text = entry.Signature[(at + 2)..].Trim().TrimEnd('?');
        var name = _BaseName(text);
        return name.Length > 0 && name.All(c => char.IsLetterOrDigit(c) || c == '_') ? name : null;
    }

    /// <summary>L'ancre d'un membre dans sa page.</summary>
    private static string _Anchor(string name) => _FileName(name);

    /// <summary>La page d'un symbole écrit dans un commentaire, avec son ancre ; <see langword="null"/> s'il n'en a pas.</summary>
    private (DocPage Page, string? Anchor)? _Resolve(string written)
    {
        var name = _Decoration().Replace(written, "").Trim();
        if (name.StartsWith("std.", StringComparison.Ordinal)) name = name[4..];
        return name.Length > 0 && _symbols.TryGetValue(name, out var found) ? found : null;
    }
}
