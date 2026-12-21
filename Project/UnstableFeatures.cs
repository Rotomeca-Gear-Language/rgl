using System.Collections;
using Rgl.AST.Interfaces;
using Rgl.AST.Expressions;
using Rgl.AST.Files;
using Rgl.AST.Gears;
using Rgl.AST.Molds;
using Rgl.Binding;
using Rgl.Syntax;

namespace Rgl.Project;

/// <summary>
/// Ce qui est étiqueté « instable » : hors de la promesse de compatibilité, donc libre de changer en mineure. L'étiquette se voit dans la
/// documentation, au survol et dans un avertissement (W072) que la clé <c>unstable</c> du manifeste fait taire.
/// </summary>
internal static class UnstableFeatures
{
    /// <summary>Les fichiers de la std instables, avec la fonctionnalité qu'ils portent.</summary>
    private static readonly Dictionary<string, string> _stdModules = new(StringComparer.Ordinal)
    {
        ["Http"] = "HTTP",
        ["HttpClient"] = "HTTP",
        ["HttpAuth"] = "HTTP",
        ["HttpForm"] = "HTTP",
        ["Web"] = "HTTP",
        ["Paper"] = "Paper",
        ["Xml"] = "XML",
        ["Crypto"] = "Crypto",
        ["Ed25519"] = "Crypto",
    };

    /// <summary>La phrase d'étiquette d'une fonctionnalité instable (survol).</summary>
    public const string Label = "⚠ **Instable** : hors de la promesse de compatibilité, cela peut changer dans une version mineure.";

    /// <summary>La fonctionnalité instable que porte le fichier de la std de ce nom, ou <see langword="null"/>.</summary>
    public static string? FeatureOfStdModule(string name) => _stdModules.GetValueOrDefault(name);

    /// <summary>Les fonctionnalités instables que le code du projet emploie (hors std et paquets), triées et sans doublon.</summary>
    public static IReadOnlyList<string> Find(IReadOnlyList<SourceModule> modules)
    {
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var module in modules)
        {
            if (module.Package is not null || module.Name.StartsWith("std.", StringComparison.Ordinal) || module.Name == "std") continue;

            if (module.Unit.Header?.Kind?.Name is "native" or "descriptor") found.Add("natif/descriptors");
            _Visit(module.Unit, node =>
            {
                switch (node)
                {
                    case ImportDeclaration { Kind: ImportKind.Std } import when FeatureOfStdModule(import.Module.Name) is { } feature:
                        found.Add(feature);
                        break;
                    case ImportDeclaration { Kind: ImportKind.Xml }:
                        found.Add("XML");
                        break;
                    case GearDeclaration { Keyword: TokenKind.UnsafeKeyword }:
                        found.Add("unsafe");
                        break;
                    case MoldDeclaration { IsSoa: true }:
                        found.Add("soa mold");
                        break;
                    case SoaEachExpression:
                        found.Add("|S|>");
                        break;
                    case CppExpression:
                        found.Add("cpp {}");
                        break;
                }
            });
        }
        return [.. found];
    }

    /// <summary>Parcourt l'arbre : chaque nœud, puis ses enfants (propriétés de nœuds et listes de nœuds).</summary>
    private static void _Visit(object node, Action<object> visit)
    {
        visit(node);
        foreach (var property in node.GetType().GetProperties())
        {
            if (property.GetIndexParameters().Length > 0) continue;
            var value = property.GetValue(node);
            switch (value)
            {
                case null or string:
                    break;
                case IAstNode child:
                    _Visit(child, visit);
                    break;
                case IEnumerable list:
                    foreach (var item in list)
                        if (item is IAstNode element) _Visit(element, visit);
                    break;
            }
        }
    }
}

/// <summary>Les versions de sécurité (<c>s-A.a.N</c>) publiées pour chaque version du langage, connues de ce compilateur.</summary>
internal static class SecurityReleases
{
    /// <summary>Une version de sécurité et ce qu'elle corrige, en une phrase.</summary>
    public sealed record Release(RglVersion Version, string Summary);

    /// <summary>Les versions de sécurité connues. Vide tant qu'aucune faille n'a demandé de changer un comportement.</summary>
    public static readonly IReadOnlyList<Release> Known = [];

    /// <summary>Les versions de sécurité de la majeure et de la mineure de <paramref name="compiler"/>, quand il n'en est pas une lui-même.</summary>
    public static IEnumerable<Release> For(RglVersion compiler, IReadOnlyList<Release> known) =>
        compiler.Security ? [] : known.Where(r => r.Version.Major == compiler.Major && r.Version.Minor == compiler.Minor);
}
