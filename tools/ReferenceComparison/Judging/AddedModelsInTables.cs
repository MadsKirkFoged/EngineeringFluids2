namespace ReferenceComparison.Judging;

/// <summary>
/// Judges viscosity, conductivity and Prandtl number from tables of a fluid for which only our library has a model. They can only be
/// compared with our own equations.
/// </summary>
/// <remarks>
/// Close to the critical point small tables are far from the equations. Such values are marked as unchecked if the state is
/// not the reason: it must be that of the original, or as good as a small table can be there.
/// </remarks>
internal static class AddedModelsInTables
{
    /// <summary>The largest error that tables have in most places.</summary>
    public const double ErrorOfTable = 0.05;

    /// <summary>With such an error, a value is useless.</summary>
    private const double UselessError = 0.3;

    private const double SameState = 1e-6;

    private const string OnlyOurs = "only we have a model, and no small table is right so close to the critical point";

    /// <summary>They are tried last.</summary>
    public static readonly TableExcuse[] All =
    [
        new("addition, grid: beside the critical temperature, error up to 30 %",
            (finding, evidence) => IsRoughInGrid(finding, evidence) && DifferenceAtOurState(finding, evidence) <= UselessError)
        {
            Verdict = Verdict.Addition, Note = OnlyOurs, IsUnchecked = (_, _) => true,
        },
        new("addition, grid: such a state, but the value is useless, or the heat capacity of both libraries",
            (finding, evidence) => IsRoughInGrid(finding, evidence) && IsUseless(finding, evidence))
        {
            Verdict = Verdict.Addition, Note = OnlyOurs, IsUnchecked = (_, _) => true,
        },
        new("addition, surface: conductivity within 0.5 % of the critical temperature, error up to 30 %", IsFlattenedPeak)
        {
            Verdict = Verdict.Addition, Note = OnlyOurs, IsUnchecked = (_, _) => true,
        },
        new("addition, grid: same state beside the coldest column, and our equation refuses, too", IsColderThanEquation)
        {
            Verdict = Verdict.Addition, Note = "only we have a model, and it ends before the table", IsUnchecked = (_, _) => true,
        },
    ];

    /// <summary>
    /// Whether only we have a model for the property. For a boiling fluid the original gives another reason for its refusal, so it is
    /// asked for a thin gas at the critical temperature.
    /// </summary>
    public static bool IsAddition(TableEvidence evidence)
    {
        const double ThinGas = 1; // mol/m3
        return evidence.Question.Output is "viscosity" or "conductivity" or "Prandtl"
            && evidence.At(Inputs.None).Right("T_critical") is { } temperature
            && AddedModels.IsMissingIn(evidence.OriginalLibrary.Ask(new Question(
                evidence.Table.WithoutTables, evidence.Question.Output, new Inputs("T", temperature, "Dmolar", ThinGas))));
    }

    /// <summary>
    /// How far our answer is from that of our equations for the temperature and density that we have found. Next to the critical point
    /// this can be far from the right state, which the other properties show.
    /// </summary>
    public static double DifferenceAtOurState(Finding finding, TableEvidence evidence)
    {
        const string HeatCapacity = "Cpmolar";
        string output = evidence.Question.Output;
        TableEvidence? state = evidence.OurState();
        double? expected = state?.RightFromUs(output);

        // The Prandtl number has the error of the heat capacity, which is compared on its own.
        double? errorOfHeatCapacity = output == "Prandtl" ? evidence.Ours(HeatCapacity) / state?.Right(HeatCapacity) : 1;
        return evidence.Difference(output, expected * errorOfHeatCapacity, finding.Ours.ValueOrNull);
    }

    private static bool IsRoughInGrid(Finding finding, TableEvidence evidence) =>
        finding.Ours.IsValue
        && evidence.Table.IsGrid
        && IsAddition(evidence)
        && GridCriticalStates.IsBesideCriticalTemperature(evidence)
        && (HasOriginalOurState(evidence, SameState)
            || GridErrors.IsRoughCriticalState(evidence)
            || GridCriticalStates.IsAsGoodAsPossible(finding, evidence));

    /// <summary>
    /// The conductivity has a narrow peak at the critical point, and the viscosity changes as fast as the density. So they may be wrong
    /// by half. The Prandtl number contains the heat capacity, and is only useless if that is.
    /// </summary>
    private static bool IsUseless(Finding finding, TableEvidence evidence)
    {
        const double LargestError = 0.5;
        const string HeatCapacity = "Cpmolar";
        return evidence.Question.Output == "Prandtl"
            ? IsHeatCapacityUseless(evidence.Ours) && IsHeatCapacityUseless(evidence.Original)
            : DifferenceAtOurState(finding, evidence) <= LargestError;

        bool IsHeatCapacityUseless(Func<string, double?> found) =>
            !(evidence.Difference(HeatCapacity, evidence.Right(HeatCapacity), found(HeatCapacity)) < GridErrors.LargestError);
    }

    private static bool IsFlattenedPeak(Finding finding, TableEvidence evidence)
    {
        const double VeryNear = 5e-3;
        return !evidence.Table.IsGrid
            && evidence.Question.Output == "conductivity"
            && IsAddition(evidence)
            && Math.Abs(evidence.Right("T") / evidence.At(Inputs.None).Right("T_critical") - 1 ?? 1) < VeryNear
            && HasOriginalOurState(evidence, SurfaceTablesJudge.LargestError)
            && evidence.Difference("conductivity", evidence.RightFromUs("conductivity"), finding.Ours.ValueOrNull) <= UselessError;
    }

    /// <summary>
    /// Whether the table continues our model to a temperature where the equation has none. No value is known there, so this is only
    /// accepted less than a column from the coldest temperature of the table.
    /// </summary>
    private static bool IsColderThanEquation(Finding finding, TableEvidence evidence)
    {
        TableEvidence constants = evidence.At(Inputs.None);
        double? distance = (evidence.Ours("T") - constants.Right("T_min")) / constants.Right("T_critical");
        return finding.Ours is { IsValue: true, Value: > 0 }
            && evidence.Table.IsGrid
            && IsAddition(evidence)
            && evidence.RightFromUs(evidence.Question.Output) is null
            && distance < new TableCell(evidence).RelativeStepOfTemperature
            && HasOriginalOurState(evidence, SameState);
    }

    private static bool HasOriginalOurState(TableEvidence evidence, double largestDifference) =>
        new[] { "T", "P", "Dmolar", "Hmolar", "Smolar" }.All(output =>
            evidence.Difference(output, evidence.Original(output), evidence.Ours(output)) <= largestDifference);
}
