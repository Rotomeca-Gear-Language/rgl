using System.Diagnostics;

namespace Rgl.Build;

/// <summary>
/// Le temps de chaque phase d'un build (<c>--timings</c>) : lecture des fichiers, liaison, émission du C++, compilation du programme,
/// édition de liens. Sert à décider où optimiser : on ne touche à rien sans avoir vu où le temps passe.
/// </summary>
internal sealed class PhaseTimings
{
    private readonly List<(string Phase, TimeSpan Time)> _phases = [];

    /// <summary>Les phases mesurées, dans l'ordre où elles ont eu lieu.</summary>
    public IReadOnlyList<(string Phase, TimeSpan Time)> Phases => _phases;

    /// <summary>Ajoute une phase déjà mesurée (celles que rend la chaîne de compilation).</summary>
    public void Add(string phase, TimeSpan time) => _phases.Add((phase, time));

    /// <summary>Mesure ce qu'exécute <paramref name="work"/> et en range le temps sous <paramref name="phase"/>.</summary>
    public T Measure<T>(string phase, Func<T> work)
    {
        var clock = Stopwatch.StartNew();
        try
        {
            return work();
        }
        finally
        {
            Add(phase, clock.Elapsed);
        }
    }

    /// <summary>Écrit le tableau des phases, avec la part de chacune dans le total.</summary>
    public void Write(TextWriter output)
    {
        var total = _phases.Sum(p => p.Time.TotalMilliseconds);
        var width = _phases.Count == 0 ? 0 : _phases.Max(p => p.Phase.Length);
        foreach (var (phase, time) in _phases)
            output.WriteLine($"  {phase.PadRight(width)}  {time.TotalMilliseconds,7:0} ms  {(total > 0 ? time.TotalMilliseconds * 100 / total : 0),3:0} %");
        output.WriteLine($"  {"total".PadRight(width)}  {total,7:0} ms");
    }
}
