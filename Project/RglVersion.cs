using System.Reflection;
using System.Text;
using Rgl.Diagnostics;

namespace Rgl.Project;

/// <summary>
/// Une version du compilateur, en lettres : <c>A.a.N</c>, la <b>majeure</b> en majuscules, la <b>mineure</b> en minuscules, le <b>patch</b> en
/// chiffres. Après <c>Z</c> et <c>z</c> les lettres continuent comme les colonnes d'un tableur (<c>AA</c>, <c>aa</c>, <c>ab</c>…). Seules la majeure et
/// la mineure comptent pour la compatibilité. La bêta fermée qui précède la première version publique s'écrit <c>A.a-beta.N</c> et ne promet
/// rien ; <c>s-A.a.N</c> est la version de sécurité de la majeure A et de la mineure a.
/// </summary>
/// <param name="Major">Rang de la majeure (<c>A</c> = 1).</param>
/// <param name="Minor">Rang de la mineure (<c>a</c> = 1).</param>
/// <param name="Patch">Le patch, absent d'une exigence (<c>A.c</c>) et d'une bêta.</param>
/// <param name="Beta">Le numéro de la bêta fermée, ou <see langword="null"/> pour une version publique.</param>
/// <param name="Security">Vrai pour une version <c>s-</c>.</param>
internal readonly record struct RglVersion(uint Major, uint Minor, uint? Patch = null, uint? Beta = null, bool Security = false)
{
    /// <summary>
    /// La version de ce compilateur, lue dans la version informative de l'assembly : elle vient de <c>RglVersion</c> dans <c>rgl.csproj</c>, la seule
    /// source. Le SDK y ajoute « +commit », retiré ici.
    /// </summary>
    public static readonly RglVersion Current = _ReadCurrent();

    private static RglVersion _ReadCurrent()
    {
        var text = typeof(RglVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?.Split('+')[0];
        if (TryParse(text, out var version)) return version;
        throw new InvalidOperationException($"la version du compilateur « {text} » (RglVersion dans rgl.csproj) n'est pas écrite en lettres : par exemple A.a-beta.1");
    }

    /// <summary>
    /// Ce que <c>rgl init</c> écrit dans la clé <c>rgl</c> : la majeure et la mineure de ce compilateur, sans patch ni bêta.
    /// </summary>
    public static string CurrentRequirement => Current.Requirement.ToString();

    /// <summary>L'exigence qui correspond à cette version : sa majeure et sa mineure seulement.</summary>
    public RglVersion Requirement => new(Major, Minor);

    /// <summary>Lit <c>A.c</c>, <c>A.c.3</c>, <c>A.a-beta.2</c> ou <c>s-A.a.0</c> ; rien d'autre (pas d'espace, pas de <c>v</c> devant).</summary>
    public static bool TryParse(string? text, out RglVersion version)
    {
        version = default;
        if (string.IsNullOrEmpty(text)) return false;

        var security = text.StartsWith("s-", StringComparison.Ordinal);
        var rest = security ? text[2..] : text;
        var beta = (uint?)null;
        var dash = rest.IndexOf("-beta.", StringComparison.Ordinal);
        if (dash >= 0)
        {
            if (security || !_TryNumber(rest[(dash + 6)..], out var number)) return false;
            beta = number;
            rest = rest[..dash];
        }

        var parts = rest.Split('.');
        if (parts.Length is < 2 or > 3) return false;
        if (!_TryLetters(parts[0], 'A', out var major) || !_TryLetters(parts[1], 'a', out var minor)) return false;

        var patch = (uint?)null;
        if (parts.Length == 3)
        {
            if (!_TryNumber(parts[2], out var number)) return false;
            patch = number;
        }
        // Une bêta n'a pas de patch ; une version de sécurité en a toujours un (son compteur repart de 0).
        if (beta is not null && patch is not null) return false;
        if (security && patch is null) return false;

        version = new RglVersion(major, minor, patch, beta, security);
        return true;
    }

    /// <summary>La version écrite en lettres : <c>A.c</c>, <c>A.c.3</c>, <c>A.a-beta.1</c>, <c>s-A.a.0</c>.</summary>
    public override string ToString()
    {
        var text = new StringBuilder();
        if (Security) text.Append("s-");
        text.Append(_Letters(Major, 'A')).Append('.').Append(_Letters(Minor, 'a'));
        if (Patch is { } patch) text.Append('.').Append(patch);
        if (Beta is { } beta) text.Append("-beta.").Append(beta);
        return text.ToString();
    }

    /// <summary>Compare la majeure puis la mineure, rien d'autre : c'est tout ce que la compatibilité regarde.</summary>
    public int CompareLanguage(RglVersion other) => Major != other.Major ? Major.CompareTo(other.Major) : Minor.CompareTo(other.Minor);

    /// <summary>
    /// Vérifie qu'un projet ou un paquet qui demande <paramref name="required"/> (clé <c>rgl</c>) se compile avec ce compilateur : même majeure,
    /// mineure au moins égale. Une exigence qu'on ne lit pas, plus récente, ou d'une autre majeure est une erreur E166 qui dit quoi faire.
    /// </summary>
    /// <param name="required">Le texte de la clé <c>rgl</c>.</param>
    /// <param name="path">Le fichier qui l'écrit.</param>
    /// <param name="diagnostics">Reçoit l'erreur.</param>
    /// <param name="subject">Ce qui l'écrit, pour le message : « ce projet », « le paquet github.com/alice/json 1.2.0 ».</param>
    /// <returns>Vrai si ce compilateur convient.</returns>
    public bool Accepts(string required, string path, DiagnosticBag diagnostics, string subject = "ce projet")
    {
        if (!TryParse(required, out var wanted) || wanted.Security || wanted.Beta is not null || wanted.Patch is not null)
        {
            diagnostics.Error(
                $"la clé « rgl » de {subject} vaut « {required} » : écris la majeure et la mineure du compilateur, par exemple « {CurrentRequirement} »",
                path, DiagnosticCodes.LanguageVersion);
            return false;
        }

        var order = wanted.CompareLanguage(this);
        if (order <= 0 && wanted.Major == Major) return true;

        if (wanted.Major < Major)
            diagnostics.Error(
                $"{subject} est écrit pour la majeure {_Letters(wanted.Major, 'A')} (« rgl » : {wanted}) et ce compilateur est {this} : une majeure peut casser des programmes. " +
                "« rgl migrate » et le lancement du compilateur de la majeure demandée ne sont pas encore pris en charge",
                path, DiagnosticCodes.LanguageVersion);
        else
            diagnostics.Error($"{subject} demande rgl {wanted} (clé « rgl ») et ce compilateur est {this} : installe une version plus récente", path, DiagnosticCodes.LanguageVersion);
        return false;
    }

    /// <summary>Lettres d'un rang (<c>1</c> → <c>A</c>, <c>27</c> → <c>AA</c>), comme les colonnes d'un tableur.</summary>
    private static string _Letters(uint rank, char first)
    {
        var letters = new StringBuilder();
        while (rank > 0)
        {
            --rank;
            letters.Insert(0, (char)(first + (int)(rank % 26)));
            rank /= 26;
        }
        return letters.ToString();
    }

    /// <summary>Le rang d'un mot en lettres : toutes de la même casse, au moins une.</summary>
    private static bool _TryLetters(string text, char first, out uint rank)
    {
        rank = 0;
        if (text.Length == 0) return false;
        foreach (var letter in text)
        {
            if (letter < first || letter >= first + 26) return false;
            rank = checked(rank * 26 + (uint)(letter - first) + 1);
        }
        return true;
    }

    private static bool _TryNumber(string text, out uint number) =>
        uint.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out number) && (text.Length == 1 || text[0] != '0');
}
