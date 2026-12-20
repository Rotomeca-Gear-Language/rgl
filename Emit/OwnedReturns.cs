using Rgl.IR;
using Rgl.IR.Expressions;
using Rgl.IR.Gears;
using Rgl.IR.Statements;
using Rgl.IR.Symbols;
using Rgl.IR.Train;

namespace Rgl.Emit;

/// <summary>
/// Les guards qui rendent leur premier paramètre <c>mut</c> sans le copier. Un paramètre <c>mut</c> est une référence en C++ :
/// <c>return p;</c> la copierait (le déplacement implicite d'un <c>return</c> ne vaut que pour une variable locale ou un paramètre
/// par valeur), et une boucle de guard (<c>step*</c>) recopierait donc tout son état à chaque tour.
/// </summary>
/// <remarks>
/// <para>
/// Déplacer la valeur à la sortie n'est correct que si personne ne la relit ensuite. Dans une étape de train, la valeur
/// appartient au train : c'est le résultat de l'étape précédente, la valeur de départ copiée ou le paramètre par valeur de la lambda
/// d'une boucle. Mais un appel ordinaire <c>step(x)</c> laisse <c>x</c> à l'appelant, qui doit la retrouver modifiée.
/// </para>
/// <para>
/// L'analyse est donc prudente : un guard n'est retenu que si <b>tous</b> ses appels du programme sont des étapes de train dont
/// la valeur d'entrée est celle du train, sans point de reprise (<c>^N</c> la relirait). Un appel d'un autre genre (expression,
/// étape d'un parcours <c>||&gt;</c>, référence de gear comme valeur, récursion) le refuse, et le retour reste une copie.
/// </para>
/// </remarks>
internal static class OwnedReturns
{
    /// <summary>Les guards dont le retour du premier paramètre déplace, et pour les autres candidats la raison du refus.</summary>
    /// <param name="Gears">Les guards qui déplacent.</param>
    /// <param name="Returns">
    /// Les <c>return</c> et <c>done</c> de ces guards qui rendent leur premier paramètre, dans leur propre corps : un <c>return</c> écrit dans
    /// une lambda du guard rend la valeur de la lambda, pas celle du guard, et n'en fait pas partie.
    /// </param>
    /// <param name="Refused">Pourquoi un guard qui rend son premier paramètre <c>mut</c> le copie quand même.</param>
    public sealed record Result(HashSet<GearSymbol> Gears, HashSet<IrReturn> Returns, Dictionary<GearSymbol, string> Refused);

    /// <summary>Les guards du programme dont le retour du premier paramètre déplace.</summary>
    public static Result Of(IrProgram program)
    {
        var gears = new HashSet<GearSymbol>();
        var returns = new HashSet<IrReturn>(ReferenceEqualityComparer.Instance);
        var refused = new Dictionary<GearSymbol, string>();
        var candidates = new HashSet<GearSymbol>();
        foreach (var gear in program.Gears)
        {
            if (Reason(gear) is { } reason)
            {
                // Seul un guard qui rend son premier paramètre mut mérite d'être expliqué.
                if (_ReturnsMutParameter(gear)) refused[gear.Symbol] = reason;
            }
            else candidates.Add(gear.Symbol);
        }
        if (candidates.Count == 0) return new Result(gears, returns, refused);

        // Les appels qui sont des étapes de train sur la valeur du train, et tous les autres usages des candidats.
        var owned = new HashSet<IrCall>(ReferenceEqualityComparer.Instance);
        var uses = new List<(GearSymbol Gear, IrExpression Site, bool IsCall)>();
        var scan = new Scan(owned, uses);
        foreach (var statement in program.Statements) scan.Statement(statement);
        foreach (var gear in program.Gears)
        {
            scan.Statement(gear.Body);
            foreach (var tap in gear.Taps ?? []) scan.Statement(tap.Statement);
            foreach (var parameterDefault in gear.Defaults ?? []) scan.Expression(parameterDefault.Value);
        }

        foreach (var (gear, site, isCall) in uses)
        {
            if (!candidates.Contains(gear) || refused.ContainsKey(gear)) continue;
            if (isCall && site is IrCall call && owned.Contains(call)) continue;
            var position = site.Span.StartPosition;
            refused[gear] = isCall
                ? $"il est aussi appelé hors d'une étape de train sur la valeur du train (ligne {site.Span.Source.OriginalLine(position.Line)}), où l'appelant garde sa variable"
                : $"il est utilisé comme valeur (ligne {site.Span.Source.OriginalLine(position.Line)})";
        }

        foreach (var gear in program.Gears.Where(g => candidates.Contains(g.Symbol) && !refused.ContainsKey(g.Symbol)))
        {
            gears.Add(gear.Symbol);
            var first = gear.Symbol.Parameters[0];
            foreach (var statement in IrWalk.Statements(gear.Body).OfType<IrReturn>().Where(r => r.Value is IrParameterReference reference && reference.Parameter == first))
                returns.Add(statement);
        }
        return new Result(gears, returns, refused);
    }

    /// <summary>
    /// Pourquoi ce guard ne peut pas déplacer son premier paramètre en le rendant ; <see langword="null"/> s'il le peut, sous réserve de
    /// ses appels.
    /// </summary>
    public static string? Reason(IrGear gear)
    {
        var symbol = gear.Symbol;
        if (symbol.Kind != GearKind.Guard || symbol.IsTrain || symbol.IsNative || symbol.Async != AsyncMode.None) return "ce n'est pas un guard ordinaire";
        if (symbol.Parameters is not [{ IsMutable: true } first, ..]) return "son premier paramètre n'est pas « mut »";
        if (!LastUses.IsWorthMoving(first.Type)) return "son premier paramètre ne possède pas de mémoire à déplacer";
        if (symbol.ReturnType != first.Type) return "il ne rend pas le type de son premier paramètre";
        if (gear.Taps is { Count: > 0 }) return "il porte des @tap, qui relisent ses paramètres après son corps";
        if (symbol.IsRecursive) return "il est récursif";
        return _ReturnsMutParameter(gear) ? null : "il ne rend pas son premier paramètre";
    }

    /// <summary>Vrai si le guard rend son premier paramètre : un <c>return</c> ou un <c>done</c> qui le nomme, ou la fin de corps qui est un <c>done</c> implicite.</summary>
    private static bool _ReturnsMutParameter(IrGear gear)
    {
        var symbol = gear.Symbol;
        if (symbol.Kind != GearKind.Guard || symbol.Parameters is not [{ IsMutable: true } first, ..]) return false;
        return gear.ImplicitDone || IrWalk.Statements(gear.Body).OfType<IrReturn>().Any(r => r.Value is IrParameterReference reference && reference.Parameter == first);
    }

    /// <summary>Le parcours du programme : les appels qui sont des étapes de train sur la valeur du train, et tous les usages de gear.</summary>
    private sealed class Scan(HashSet<IrCall> owned, List<(GearSymbol Gear, IrExpression Site, bool IsCall)> uses)
    {
        // Ce parcours repose sur le fait que IrWalk n'entre pas dans le corps d'une lambda : _Visit y entre lui-même.
        // Un appel de guard qui échapperait à ces deux parcours ne serait pas compté, et son retour serait déplacé à tort.
        public void Statement(IrStatement root)
        {
            if (root is IrEntryTrain entry)
            {
                if (entry.StartValue is { } start) Expression(start);
                _Path(entry.Main);
                foreach (var expression in IrWalk.PathRoots(entry.Main)) Expression(expression);
                return;
            }

            foreach (var statement in IrWalk.Statements(root))
                if (statement is IrTrainBody body) _Path(body.Main);
            foreach (var expression in IrWalk.AllExpressions(root)) _Visit(expression);
        }

        public void Expression(IrExpression expression)
        {
            foreach (var inner in IrWalk.Expressions(expression)) _Visit(inner);
        }

        private void _Visit(IrExpression expression)
        {
            switch (expression)
            {
                case IrCall call:
                    uses.Add((call.Gear, call, true));
                    break;
                case IrGearReference reference:
                    uses.Add((reference.Gear, reference, false));
                    break;
                // Le corps d'une lambda n'est pas une sous-expression : on y entre.
                case IrLambda lambda:
                    Statement(lambda.Body);
                    break;
                // Les rails d'un parcours sont des chemins de train : leurs étapes en font partie.
                case IrEach each:
                    foreach (var rail in each.Stages.Select(s => s.Rail).Append(each.Fold?.Rail).OfType<IrPath>()) _Path(rail);
                    break;
            }
        }

        /// <summary>Les étapes du chemin, de ses rails et de la suite de ses reprises limitées.</summary>
        private void _Path(IrPath path)
        {
            foreach (var step in path.Steps)
            {
                if (step is { Call: { AsResult: false, Arguments: [IrPipelineValue or IrStepInput, ..] } call, Entry: null or { Checkpoint: null } })
                    owned.Add(call);
                if (step.Rail is { } rail) _Path(rail);
            }
            if (path.End is IrResume { Fallback: { } fallback }) _Path(fallback);
        }
    }
}
