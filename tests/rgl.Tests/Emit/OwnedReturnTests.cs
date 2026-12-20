using Rgl.Tests.Runtime;

namespace Rgl.Tests.Emit;

/// <summary>
/// Un guard qui rend son premier paramètre <c>mut</c> le déplace quand tous ses appels sont des étapes de train sur la valeur du train : une boucle
/// de guard (<c>step*</c>) ne recopie plus son état à chaque tour. Un appel d'un autre genre garde la copie, pour que l'appelant retrouve sa variable.
/// </summary>
public class OwnedReturnTests
{
    /// <summary>Le guard n'est appelé que par la boucle d'un train : son retour déplace.</summary>
    private const string LoopOnly = """
        gear seed(): [int] => [1, 2, 3];

        guard grow(mut [int] values): [int] {
            values.push(values.length as int);
            return values;
        }

        emit report([int] values): uint {
            return values.length;
        }

        train |> seed |> grow*<4> |> report;
        """;

    /// <summary>Le même guard est aussi appelé directement par un autre guard, qui relit sa variable ensuite : le retour doit copier.</summary>
    private const string AlsoCalledDirectly = """
        gear seed(): [int] => [1, 2];

        guard grow(mut [int] values): [int] {
            values.push(9);
            return values;
        }

        guard direct([int] seed): [int] {
            mut [int] local: seed;
            [int] grown: grow(local);
            return [...grown, ...local];
        }

        emit report([int] values): uint {
            return values.length;
        }

        train |> seed |> grow |> direct |> report;
        """;

    /// <summary>Un <c>done</c> qui rend le paramètre : il arrête la boucle, et il déplace aussi.</summary>
    private const string DoneInLoop = """
        gear seed(): [int] => [1];

        guard grow(mut [int] values): [int] {
            if (values.length >= 5) {
                done;
            }

            values.push(7);
            return values;
        }

        emit report([int] values): uint {
            return values.length;
        }

        train |> seed |> grow* |> report;
        """;

    /// <summary>Le guard contient une lambda (l'accumulation) qui lit son paramètre : seul le <c>return</c> du guard déplace, et le résultat est inchangé.</summary>
    private const string ReturnInLambda = """
        gear seed(): [int] => [1, 2, 3];

        guard grow(mut [int] values): [int] {
            values.push(values.length as int);
            var total: values |+> 0 with (acc, v) => acc + v;
            values.push(total);
            return values;
        }

        emit report([int] values): uint {
            return values.length;
        }

        train |> seed |> grow*<2> |> report;
        """;

    /// <summary>Un point de reprise <c>^1</c> : le train relit la valeur entrant dans l'étape, le retour doit copier.</summary>
    private const string WithCheckpoint = """
        gear seed(): [int] => [1];

        guard grow(mut [int] values): [int] {
            values.push(values.length as int);
            return values;
        }

        emit report([int] values): uint {
            return values.length;
        }

        train |> seed |> ^1 grow |> ^1<3> |> report;
        """;

    /// <summary>Une boucle bornée avec rail : l'échec du guard au troisième tour passe par le rail, la valeur déplacée n'est plus relue.</summary>
    private const string LoopWithRail = """
        gear seed(): [int] => [1];

        guard grow(mut [int] values): [int] {
            if (values.length > 2) {
                fail "trop long";
            }

            values.push(7);
            return values;
        }

        train |> seed |> grow*<!5> !> [$ 99] |> done;
        """;

    /// <summary>Le même guard deux fois de suite : chaque étape reçoit le résultat de la précédente.</summary>
    private const string Twice = """
        gear seed(): [int] => [1];

        guard grow(mut [int] values): [int] {
            values.push(7);
            return values;
        }

        emit report([int] values): uint {
            return values.length;
        }

        train |> seed |> grow |> grow |> report;
        """;

    /// <summary>Un guard qui s'appelle lui-même : récursif, donc appelé hors d'une étape de train.</summary>
    private const string Recursive = """
        gear seed(): [int] => [1];

        guard grow(mut [int] values): [int] {
            if (values.length < 3) {
                values.push(1);
                return grow(values);
            }

            return values;
        }

        emit report([int] values): uint {
            return values.length;
        }

        train |> seed |> grow |> report;
        """;

    [Fact]
    public void Un_guard_de_boucle_qui_rend_son_parametre_mut_le_deplace()
    {
        var cpp = CppEmitterTests.Emit(LoopOnly);

        Assert.Contains("return std::move(rgl_p_values);", cpp);
    }

    [Fact]
    public void Un_done_qui_rend_le_parametre_le_deplace_aussi()
    {
        var cpp = CppEmitterTests.Emit(DoneInLoop);

        Assert.Contains("rgl::standard::done<rgl::standard::array<std::int32_t>>(std::move(rgl_p_values))", cpp);
        Assert.Contains("return std::move(rgl_p_values);", cpp);
    }

    [Fact]
    public void Un_guard_appele_aussi_directement_garde_la_copie()
    {
        var cpp = CppEmitterTests.Emit(AlsoCalledDirectly);

        Assert.DoesNotContain("std::move(rgl_p_values)", cpp);
        Assert.Contains("return rgl_p_values;", cpp);
    }

    [Fact]
    public void Un_guard_qui_ne_rend_pas_son_parametre_n_est_pas_concerne()
    {
        var cpp = CppEmitterTests.Emit("""
            gear seed(): [int] => [1, 2, 3];

            guard replace(mut [int] values): [int] {
                values.push(1);
                return [4, 5];
            }

            emit report([int] values): uint {
                return values.length;
            }

            train |> seed |> replace*<3> |> report;
            """);

        Assert.DoesNotContain("std::move(rgl_p_values)", cpp);
    }

    [Fact]
    public void Un_parametre_qui_ne_possede_pas_de_memoire_ne_change_rien()
    {
        var cpp = CppEmitterTests.Emit("""
            mold Counter { int n; }

            gear seed(): Counter => {n: 3};

            guard twice(mut Counter value): Counter {
                value.n *<- 2;
                return value;
            }

            emit report(Counter value): uint {
                return value.n as uint;
            }

            train |> seed |> twice*<3> |> report;
            """);

        Assert.DoesNotContain("std::move(rgl_p_value)", cpp);
    }

    [ZigFact]
    public void Le_resultat_d_une_boucle_est_le_meme_qu_avec_une_copie()
    {
        Assert.Equal(3 + 4, CppEmitterTests.CompileAndRun(LoopOnly).Code);
        Assert.Equal(5, CppEmitterTests.CompileAndRun(DoneInLoop).Code);
    }

    [ZigFact]
    public void L_appelant_d_un_appel_direct_retrouve_sa_variable_modifiee()
    {
        // seed [1, 2] -> grow en étape : [1, 2, 9] ; direct : grow(local) modifie local, qui reste lisible après l'appel : 4 + 4.
        Assert.Equal(8, CppEmitterTests.CompileAndRun(AlsoCalledDirectly).Code);
    }

    [ZigFact]
    public void Une_lambda_dans_le_guard_ne_change_pas_son_retour()
    {
        var cpp = CppEmitterTests.Emit(ReturnInLambda);
        Assert.Contains("return std::move(rgl_p_values);", cpp);   // le return du guard déplace
        Assert.Equal(3 + 2 * 2, CppEmitterTests.CompileAndRun(ReturnInLambda).Code);   // 2 tours, 2 ajouts chacun
    }

    [ZigFact]
    public void La_boucle_ne_copie_plus_son_tableau_a_chaque_tour()
    {
        using var output = new TempDirectory();
        var main = Path.Combine(output.Path, "main.cpp");
        File.WriteAllText(main, CppEmitterTests.Emit(LoopOnly));
        var executable = ZigBuild.CompileWith(output.Path, "owned_returns", warningsAsErrors: true, ["-DRGL_COUNT_ALLOCATIONS"],
            Path.Combine(ZigBuild.Runtime, "src", "arguments.cpp"), Path.Combine(ZigBuild.Runtime, "src", "console.cpp"),
            Path.Combine(ZigBuild.Runtime, "src", "memory.cpp"), main);

        var (code, text) = ZigBuild.Run(executable);

        Assert.Equal(7, code);
        var report = text.Split('\n').Last(line => line.StartsWith("rgl-compteurs :", StringComparison.Ordinal));
        Assert.Contains("copies_tableaux=0 ", report);
    }

    [ZigFact]
    public void Un_point_de_reprise_garde_la_copie_et_le_resultat()
    {
        Assert.DoesNotContain("std::move(rgl_p_values)", CppEmitterTests.Emit(WithCheckpoint));
        Assert.Equal(5, CppEmitterTests.CompileAndRun(WithCheckpoint).Code);   // [1] -> [1, 1] puis trois reprises : 2 + 3
    }

    [ZigFact]
    public void Une_boucle_a_rail_deplace_et_le_rail_prend_le_relais()
    {
        Assert.Contains("return std::move(rgl_p_values);", CppEmitterTests.Emit(LoopWithRail));
        Assert.Equal(99, CppEmitterTests.CompileAndRun(LoopWithRail).Code);
    }

    [ZigFact]
    public void Le_meme_guard_deux_fois_de_suite_deplace_a_chaque_etape()
    {
        Assert.Contains("return std::move(rgl_p_values);", CppEmitterTests.Emit(Twice));
        Assert.Equal(3, CppEmitterTests.CompileAndRun(Twice).Code);
    }

    [ZigFact]
    public void Un_guard_recursif_garde_la_copie()
    {
        Assert.DoesNotContain("std::move(rgl_p_values)", CppEmitterTests.Emit(Recursive));
        Assert.Equal(3, CppEmitterTests.CompileAndRun(Recursive).Code);
    }

    [Fact]
    public void Le_rapport_dit_pourquoi_un_guard_appele_directement_copie()
    {
        var notes = CppEmitterTests.EmitProgram(AlsoCalledDirectly).Notes;

        Assert.Contains(notes, n => n.Refused && n.Reasons is { Count: > 0 } && n.Reasons[0].Contains("hors d'une étape de train"));
    }
}
