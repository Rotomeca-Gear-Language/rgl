using Rgl.Text;

namespace Rgl.Interp;

/// <summary>
/// Un nœud de l'IR que l'interpréteur ne sait pas encore exécuter. Le programme est valide : c'est une limite de
/// l'interpréteur, pas une erreur de l'utilisateur.
/// </summary>
/// <param name="span">Où le nœud est écrit dans le source.</param>
/// <param name="what">Ce qui n'est pas pris en charge.</param>
internal sealed class InterpreterUnsupportedException(SourceSpan span, string what) : Exception($"{what} n'est pas encore pris en charge par l'interpréteur")
{
    /// <summary>Où le nœud est écrit dans le source.</summary>
    public SourceSpan Span { get; } = span;
}

/// <summary>
/// L'arrêt d'un programme en cours d'exécution (débordement, division par zéro, récursion trop profonde…) : ce que le
/// programme compilé ferait en s'arrêtant.
/// </summary>
/// <param name="message">Ce qui s'est passé, écrit sur la sortie d'erreur.</param>
/// <param name="span">Où, dans le source ; <see langword="null"/> si inconnu.</param>
internal sealed class ProgramStopException(string message, SourceSpan? span = null) : Exception(message)
{
    /// <summary>Où, dans le source ; <see langword="null"/> si inconnu.</summary>
    public SourceSpan? Span { get; } = span;
}
