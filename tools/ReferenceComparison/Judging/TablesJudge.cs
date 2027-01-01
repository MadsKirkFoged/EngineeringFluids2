using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>Compares the answers from tables. Each kind of table has its own judge for the differences.</summary>
/// <remarks>
/// The rules are ordered lists of <see cref="TableExcuse"/>. Those here concern the inputs and the equations, and come first.
/// </remarks>
internal static class TablesJudge
{
    private const string OnBorder = "the state is on a border, or it is very sensitive to the inputs";
    private const string SameWithoutTables = "equations: the same difference without tables";

    private static readonly KnownDefect s_noTables = new(
        "09-T9", "Without tables, for some cubic fluids, the original does not even know the constants");

    /// <summary>
    /// A liquid or vapour that just boils has the density, enthalpy or entropy of the border, and the last digits decide on
    /// which side it is. These are not used for constants and for states with a given quality.
    /// </summary>
    private static readonly TableExcuse[] s_onBorder =
    [
        new("border: both agree if one of them gets an input that differs by 1e-7", DoesAgreeBeside) { Note = OnBorder },
        new("border: such a change of an input changes the original just as much", IsSteep) { Note = OnBorder },
        new("border: boiling temperature, and we give the liquid or the vapour", IsAtBoilingTemperature) { Note = OnBorder },
        new("border: a trace of vapour from rounding", HasNoVapourExceptForRounding) { Note = OnBorder },
        new("border: refused on the curve itself, but right beside it", IsRefusedOnlyOnCurve) { Note = OnBorder },
    ];

    private static readonly TableExcuse[] s_impossibleEquations =
    [
        new("equations: a gas at more than twice its vapour pressure", DoEquationsContradictThemselves)
        {
            Note = "the equations have a gas at more than their own vapour pressure",
            IsUnchecked = (_, _) => true,
        },
        new("equations: a negative viscosity or conductivity", (_, evidence) => IsViscosityImpossible(evidence))
        {
            Note = "the equation has a negative viscosity here, so nobody can tell what the table should contain",
            IsUnchecked = (_, _) => true,
        },
    ];

    private static readonly TableExcuse[] s_missingTables =
    [
        new("constant: the original knows none without tables", IsWithoutTables)
        {
            Defect = _ => s_noTables, Note = "our value is right",
        },
    ];

    /// <summary>The names of all excuses, in the order in which they are tried.</summary>
    public static IEnumerable<string> AllExcuses =>
    [
        .. s_onBorder.Concat(s_impossibleEquations).Select(excuse => excuse.Name),
        SameWithoutTables,
        .. s_missingTables.Concat(GridTablesJudge.AllExcuses).Concat(SurfaceTablesJudge.AllExcuses).Concat(AddedModelsInTables.All)
            .Select(excuse => excuse.Name),
    ];

    public static Finding Examine(Case @case, ILibrary original, ILibrary ours)
    {
        TableFluid table = TableFluid.Parse(@case.Question.Fluid);
        var evidence = new TableEvidence(table, @case.Question, original, ours);
        Finding finding = Finding.Compare(
            @case, original.Ask(@case.Question), ours.Ask(@case.Question), _ => TableTolerance.For(evidence));
        if (!finding.MayHaveExcuse)
        {
            return finding;
        }

        bool isSearched = evidence.Inputs != Inputs.None && !evidence.Inputs.HasQuality;
        return (isSearched ? TableExcuse.Explain(s_onBorder, finding, evidence) : null)
            ?? TableExcuse.Explain(s_impossibleEquations, finding, evidence)
            ?? ExplainByEquations(finding, evidence)
            ?? TableExcuse.Explain(s_missingTables, finding, evidence)
            ?? (table.IsGrid ? GridTablesJudge.Explain(finding, evidence) : SurfaceTablesJudge.Explain(finding, evidence))
            ?? TableExcuse.Explain(AddedModelsInTables.All, finding, evidence)
            ?? finding;
    }

    private static bool IsWithoutTables(Finding finding, TableEvidence evidence) =>
        !finding.Original.IsValue
        && evidence.Inputs == Inputs.None
        && evidence.ErrorOf(finding.Ours) == 0
        && evidence.At(new Inputs("T", evidence.Right("T_min") ?? double.NaN, "Q", 0)).Right("P") is null;

    /// <summary>
    /// The vapour pressure of propylene glycol is wrong by a factor of thousands below 1e-4 Pa. The equations give a gas far above
    /// it, but our tables compare with the vapour pressure and give the liquid, or refuse.
    /// </summary>
    private static bool DoEquationsContradictThemselves(Finding finding, TableEvidence evidence)
    {
        const double NearlyVacuum = 1e-4;
        const double FarAbove = 2;
        const double SameValue = 0.01;
        if (!evidence.Inputs.Has("T") || !(evidence.Right("P") < NearlyVacuum))
        {
            return false;
        }

        TableEvidence boiling = evidence.At(new Inputs("T", evidence.Inputs.ValueOf("T"), "Q", 0));
        return evidence.Right("Dmolar") < evidence.At(Inputs.None).Right("rhomolar_critical")
            && evidence.Right("P") > FarAbove * boiling.Right("P")
            && (!finding.Ours.IsValue || boiling.ErrorOf(finding.Ours) <= SameValue
                || TableEvidence.IsClose(evidence.Ours("Dmolar"), boiling.Right("Dmolar"), SameValue));
    }

    /// <summary>The viscosity of some cold gases, for example R1234yf at 123 K, is negative in both libraries.</summary>
    private static bool IsViscosityImpossible(TableEvidence evidence) =>
        evidence.Question.Output is "viscosity" or "conductivity" or "Prandtl"
        && (evidence.Right("viscosity") < 0 || evidence.Right("conductivity") < 0);

    /// <summary>
    /// The tables repeat the errors of the equations that they are calculated with, for example a wrong conductivity next to the
    /// critical point, or a negative viscosity. Looks for the reason there, if our table agrees with our equations. Next to the
    /// critical point the surfaces return the values of the equations. If the original has none for a state on the saturation
    /// curve, this is not an error of either library. For a model that only we have, the tables can only be compared with it.
    /// </summary>
    private static Finding? ExplainByEquations(Finding finding, TableEvidence evidence)
    {
        const double ErrorOfTable = AddedModelsInTables.ErrorOfTable;
        const double SameValue = 1e-6;
        const string Note = "also without tables";
        TableFluid table = evidence.Table;
        if (table.Source != "HEOS")
        {
            return null;
        }

        FluidUnderTest fluid = FluidCatalog.Load(table.Name);
        var judge = new Judge(fluid, evidence.OriginalLibrary, evidence.OurLibrary, new Tolerances(fluid));
        Finding equations = judge.Examine(new Case("equations", evidence.Question with { Fluid = table.Name }));
        double difference = finding.Ours.IsValue
            ? evidence.Difference(evidence.Question.Output, equations.Ours.ValueOrNull, finding.Ours.Value)
            : equations.Ours.IsValue ? double.PositiveInfinity : 0;
        bool isOnCurve = equations.Verdict == Verdict.LastDigitDecides && !equations.Original.IsValue && !finding.Original.IsValue;
        return equations.Defect is { } defect && difference <= ErrorOfTable ? finding.ExplainedBy(defect, Note) with { Excuse = SameWithoutTables }
            : isOnCurve && difference <= SameValue ? finding with { Verdict = Verdict.LastDigitDecides, Note = Note, Excuse = SameWithoutTables }
            : equations.Verdict == Verdict.Addition && difference <= ErrorOfTable ? finding with { Verdict = Verdict.Addition }
            : AddedModelsInTables.IsAddition(evidence) && AddedModelsInTables.DifferenceAtOurState(finding, evidence) <= ErrorOfTable
                ? finding with { Verdict = Verdict.Addition }
            : null;
    }

    private static bool DoesAgreeBeside(Finding finding, TableEvidence evidence)
    {
        return Neighbours(evidence).Any(near =>
            Agree(finding.Original, near.OurLibrary.Ask(near.Question))
            || Agree(near.OriginalLibrary.Ask(near.Question), finding.Ours));

        bool Agree(Answer original, Answer ours) => !Finding
            .Compare(finding.Case, original, ours, _ => TableTolerance.For(evidence)).IsFailure;
    }

    /// <summary>The same question, with one of the inputs a hair's breadth away.</summary>
    private static IEnumerable<TableEvidence> Neighbours(TableEvidence evidence)
    {
        const double SmallStep = 1e-7;
        return
            from step in new[] { -SmallStep, SmallStep }
            from inputNumber in new[] { 1, 2 }
            select evidence.Beside(inputNumber, step);
    }

    /// <summary>
    /// On the saturation curve itself we refuse derivatives, since they jump there. Whether we give nearly the right one a
    /// hair's breadth beside it.
    /// </summary>
    private static bool IsRefusedOnlyOnCurve(Finding finding, TableEvidence evidence)
    {
        const double SmallError = 0.02;
        return !finding.Ours.IsValue
            && Neighbours(evidence).Any(near => near.ErrorOf(near.OurLibrary.Ask(near.Question)) <= SmallError);
    }

    /// <summary>
    /// Whether pressure and temperature are those of the boiling fluid. The saturation curve of the tables is interpolated, so it
    /// cannot tell on which side of the exact curve the state is. But we must refuse, or answer for the liquid or the vapour.
    /// </summary>
    private static bool IsAtBoilingTemperature(Finding finding, TableEvidence evidence)
    {
        const double ErrorOfCurve = 1e-5;
        const double ErrorOfTable = 0.02;
        const double ErrorAtCriticalPoint = 0.4; // In a cell whose points have 1000 to 6000 mol/m³.
        if (!evidence.Inputs.Are("P", "T"))
        {
            return false;
        }

        double pressure = evidence.Inputs.ValueOf("P");
        TableEvidence liquid = evidence.At(new Inputs("P", pressure, "Q", 0));
        TableEvidence vapour = evidence.At(new Inputs("P", pressure, "Q", 1));
        return Math.Abs(evidence.Inputs.ValueOf("T") / liquid.Right("T") - 1 ?? 1) <= ErrorOfCurve
            && (!finding.Ours.IsValue
                || (evidence.Question.Output == "Phase" && finding.Ours.Value is Phases.Liquid or Phases.Gas)
                || liquid.ErrorOf(finding.Ours) <= ErrorOfTable
                || vapour.ErrorOf(finding.Ours) <= ErrorOfTable
                || (GridErrors.IsNearCriticalPoint(liquid)
                    && (IsDensityOf(liquid, ErrorAtCriticalPoint) || IsDensityOf(vapour, ErrorAtCriticalPoint))));

        // Next to the critical point the other properties of a small table say even less.
        bool IsDensityOf(TableEvidence phase, double error) =>
            evidence.Difference("Dmolar", phase.Right("Dmolar"), evidence.Ours("Dmolar")) <= error;
    }

    /// <summary>
    /// The vapour of a cold liquid is so thin that a quality of 1e-14 changes the density by a percent, and rounding alone changes
    /// the quality that much. Everything else must be that of the boiling liquid.
    /// </summary>
    private static bool HasNoVapourExceptForRounding(Finding finding, TableEvidence evidence)
    {
        const double NearlyNone = 1e-12;
        const double ErrorOfTable = 0.05;
        string output = evidence.Question.Output;
        bool canBeRight = !finding.Ours.IsValue
            || (output == "Phase" ? finding.Ours.Value is Phases.Liquid or Phases.TwoPhase
                : output == "Q" || output.StartsWith("d(", StringComparison.Ordinal)
                    || evidence.At(new Inputs("T", evidence.Ours("T") ?? double.NaN, "Q", 0)).ErrorOf(finding.Ours) <= ErrorOfTable);
        return canBeRight && !evidence.Inputs.HasQuality
            && (evidence.Original("Q") is > 0 and < NearlyNone
                || (evidence.Original("Q") is null && evidence.Right("Phase") == Phases.Liquid))
            && evidence.Ours("Q") is >= 0 and < NearlyNone;
    }

    /// <summary>
    /// The pressure of a cold liquid changes enormously with its density or entropy. The original changes its answer evenly in
    /// both directions when one of the inputs changes a little, and the difference between the libraries is not larger.
    /// </summary>
    private static bool IsSteep(Finding finding, TableEvidence evidence)
    {
        const double SmallStep = 1e-7;
        const double LargestRatio = 1.5;
        if (!finding.Original.IsValue || !finding.Ours.IsValue)
        {
            return false;
        }

        string output = evidence.Question.Output;
        return new[] { 1, 2 }.Any(inputNumber =>
        {
            double up = (evidence.Beside(inputNumber, SmallStep).Original(output) ?? double.NaN) - finding.Original.Value;
            double down = finding.Original.Value - (evidence.Beside(inputNumber, -SmallStep).Original(output) ?? double.NaN);
            return up / down is > 1 / LargestRatio and < LargestRatio
                && Math.Abs(finding.Ours.Value - finding.Original.Value) <= Math.Abs(up);
        });
    }
}
