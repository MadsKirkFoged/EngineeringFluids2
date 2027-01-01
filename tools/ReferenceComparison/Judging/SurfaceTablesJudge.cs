using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>Explains differences between the tables SVDSBTL of both libraries with the known errors of the original.</summary>
/// <remarks>The equations decide who is right. Which error it is follows from the place of the state.</remarks>
internal static class SurfaceTablesJudge
{
    /// <summary>The largest error of our small tables relative to the equations.</summary>
    public const double LargestError = 1e-3;

    /// <summary>Tables have such errors at their borders, whatever their size is.</summary>
    private const double SmallError = 1e-4;

    /// <summary>So close to the boiling temperature, relative to it, a state lies on the border of two tables.</summary>
    private const double OnBorder = 1e-5;

    /// <summary>With such an error a value is useless.</summary>
    public const double UselessValue = 0.05;

    /// <summary>With such an error of its pressure a gas is not in the wanted state.</summary>
    private const double UselessPressure = 0.01;

    /// <summary>In Pa. Small tables are not made for such pressures.</summary>
    public const double NearlyVacuum = 1e-4;

    /// <summary>The curves of both libraries are interpolated from different points.</summary>
    private const double LargestErrorOfQuality = 1e-6;

    /// <summary>The largest error of a density in our small tables.</summary>
    private const double SameDensity = 1e-4;

    /// <summary>How many times smaller our error must be than that of the original.</summary>
    private const double ClearlySmaller = 3;

    private static readonly KnownDefect s_border = new(
        "05-S-1", "SVDSBTL: the regions of the tables do not end exactly at the saturation curve");

    private static readonly KnownDefect s_coldVapour = new(
        "05-S-2", "SVDSBTL: vapour near the pressure of the triple point is taken for a liquid");

    private static readonly KnownDefect s_thinGas = new(
        "05-S-3", "SVDSBTL: the lowest pressure of a table of density is above the vapour pressure");

    private static readonly KnownDefect s_blend = new(
        "05-S-4", "SVDSBTL: the vapour of a blend is taken from the curve of the boiling liquid");

    private static readonly KnownDefect s_aboveCritical = new(
        "05-S-5", "SVDSBTL: the saturation curve is continued above the critical point");

    private static readonly KnownDefect s_heatCapacity = new(
        "05-S-6", "SVDSBTL has no heat capacity; we give it next to the critical point, where no table is used");

    private static readonly KnownDefect s_noDensityTable = new(
        "05-S-7", "SVDSBTL finds no state at all from temperature and density for some fluids");

    private static readonly KnownDefect s_noTables = new(
        "05-S-8", "SVDSBTL knows nothing at all about a fluid if its own search for one density fails");

    private const string OurValueIsRight = "our value is right";

    /// <summary>Where the original has no value, and why.</summary>
    private static readonly TableExcuse[] s_missingValues =
    [
        new("surface: the original has no tables at all, our value is right", IsRightWithoutTables)
        {
            Defect = _ => s_noTables, Note = OurValueIsRight,
        },
        new("surface: the original has no table of density, our value is right", IsRightWithoutDensityTable)
        {
            Defect = _ => s_noDensityTable, Note = OurValueIsRight,
        },
        new("surface: only we have a value below 1e-4 Pa, error up to 5 %", IsNearVacuum)
        {
            Defect = _ => s_thinGas, Note = "our value is nearly right",
        },
    ];

    /// <summary>Where no small table can be right.</summary>
    private static readonly TableExcuse[] s_uselessTables =
    [
        new("surface: both useless for conductivity or near vacuum, error up to 1.5 times that of the original", AreBothUseless)
        {
            Verdict = Verdict.OriginalLessExact, Note = "both tables are useless here", IsUnchecked = (_, _) => true,
        },
        new("surface: conductivity within 0.5 % of the critical temperature, error up to 5 %", IsAtInfiniteConductivity)
        {
            Verdict = Verdict.OriginalLessExact, Note = "both tables are useless here", IsUnchecked = (_, _) => true,
        },
    ];

    private static readonly TableExcuse[] s_refusals =
    [
        new("surface: we refuse, and the original is wrong by 0.1 %, or its pressure by 1 %", IsWrongWhereWeRefuse)
        {
            Defect = DefectAt, Note = "we refuse, but the original is wrong",
        },
    ];

    private static readonly TableExcuse[] s_heatCapacities =
    [
        new("surface: only we have a heat capacity, and it is right", IsRightHeatCapacity)
        {
            Defect = _ => s_heatCapacity, Note = OurValueIsRight,
        },
    ];

    private static readonly TableExcuse[] s_qualities =
    [
        new("surface: our quality has the given density up to 1e-6, that of the original has not up to 1e-4", IsQualityOfOriginalWrong)
        {
            Defect = evidence => DefectAt(evidence) ?? s_border, Note = OurValueIsRight,
        },
        new("surface: our quality has the given density up to 1e-6, and both differ by less than 1e-6", IsSameQuality)
        {
            Verdict = Verdict.OriginalLessExact,
        },
    ];

    private static readonly TableExcuse[] s_values =
    [
        new("surface: boiling blend that the equations do not find, ours consists of their liquid and their vapour", IsRightBoilingBlend)
        {
            Defect = _ => s_blend, Note = OurValueIsRight,
        },
        new("surface: our error is up to 0.1 %, and a third of that of the original",
            (finding, evidence) => IsClearlyRight(finding, evidence) && DefectAt(evidence) is not null)
        {
            Defect = DefectAt, Note = OurValueIsRight,
        },
        new("surface: the temperature or density of the original is not positive, our viscosity or conductivity is right up to 1 %",
            IsNearlyRightInsteadOfImpossible)
        {
            Defect = DefectAt, Note = "our value is nearly right",
        },
        new("surface: our error is not above that of the original",
            (finding, evidence) => evidence.ErrorOf(finding.Ours) <= evidence.ErrorOf(finding.Original))
        {
            Verdict = Verdict.OriginalLessExact,
        },
        new("surface: both pressures of a liquid have the given density up to 1e-4", IsPressureOfSimilarDensity)
        {
            Note = "the density of the liquid hardly depends on the pressure",
        },
        new("surface: the main equation of IF97 has our value up to 1e-6", IsConfirmedByForwardEquation)
        {
            Verdict = Verdict.OriginalLessExact, Note = "IF97 finds the temperature with a less exact equation",
        },
        new("surface: on the saturation curve, error up to 1e-4",
            (finding, evidence) => evidence.ErrorOf(finding.Ours) <= SmallError && IsNearSaturation(evidence, OnBorder))
        {
            Note = "the state is on the border of a table",
        },
        new("surface: usual error of a small table, and halved by a finer one",
            (finding, evidence) => finding.Original.IsValue && SurfaceErrors.ShrinksWithFinerTable(evidence))
        {
            Note = "our error is usual for a small table, and disappears with a finer one",
        },
    ];

    /// <summary>All excuses in the order in which they are tried.</summary>
    public static IEnumerable<TableExcuse> AllExcuses =>
        [.. s_missingValues, .. s_uselessTables, .. s_refusals, .. s_heatCapacities, .. s_qualities, .. s_values];

    /// <summary>Returns the difference with its reason, or null if there is no excuse for it.</summary>
    public static Finding? Explain(Finding finding, TableEvidence evidence)
    {
        bool isKnownQuality = evidence.Question.Output == "Q"
            && ErrorOfDensityWith(finding.Ours, evidence) <= LargestErrorOfQuality;
        TableExcuse[] forOurAnswer = !finding.Ours.IsValue ? s_refusals
            : [.. s_heatCapacities, .. isKnownQuality ? s_qualities : s_values];
        return TableExcuse.Explain([.. s_missingValues, .. s_uselessTables, .. forOurAnswer], finding, evidence);
    }

    // ---- The original has no value. ----

    private static bool IsRightWithoutTables(Finding finding, TableEvidence evidence) =>
        !finding.Original.IsValue
        && SurfaceStates.IsWithoutTables(evidence)
        && (IsRight(finding, evidence) || SurfaceStates.IsSaturated(finding, evidence) || SurfaceStates.IsMixtureOfBothPhases(finding, evidence));

    private static bool IsRightWithoutDensityTable(Finding finding, TableEvidence evidence) =>
        !finding.Original.IsValue
        && finding.Ours.IsValue
        && SurfaceStates.IsWithoutDensityTable(evidence)
        && (IsRight(finding, evidence) || SurfaceStates.IsMixtureOfBothPhases(finding, evidence) || SurfaceErrors.ShrinksWithFinerTable(evidence));

    private static bool IsNearVacuum(Finding finding, TableEvidence evidence) =>
        !finding.Original.IsValue && evidence.Right("P") < NearlyVacuum && evidence.ErrorOf(finding.Ours) <= UselessValue;

    private static bool IsRightHeatCapacity(Finding finding, TableEvidence evidence) =>
        !finding.Original.IsValue && evidence.Question.Output is "Cpmass" or "Prandtl" && IsClearlyRight(finding, evidence);

    // ---- The original has a wrong value. ----

    private static bool IsWrongWhereWeRefuse(Finding finding, TableEvidence evidence) =>
        (evidence.ErrorOf(finding.Original) > LargestError
            || evidence.Difference("P", evidence.Right("P"), evidence.Original("P")) > UselessPressure)
        && DefectAt(evidence) is not null;

    private static bool IsQualityOfOriginalWrong(Finding finding, TableEvidence evidence) =>
        !(ErrorOfDensityWith(finding.Original, evidence) <= SameDensity);

    private static bool IsSameQuality(Finding finding, TableEvidence evidence) =>
        Math.Abs(finding.Original.Value - finding.Ours.Value) <= LargestErrorOfQuality;

    /// <summary>
    /// Whether our answer belongs to the liquid and the vapour that the equations have at the given pressure. Their own search from
    /// pressure and enthalpy fails for some boiling blends. The original takes the vapour from the curve of the liquid.
    /// </summary>
    private static bool IsRightBoilingBlend(Finding finding, TableEvidence evidence)
    {
        const double SameTemperature = 1e-6;
        if (!finding.Original.IsValue || !evidence.Inputs.Has("P") || evidence.Right("Dmolar") is not null)
        {
            return false;
        }

        double pressure = evidence.Inputs.ValueOf("P");
        double? boiling = evidence.At(new Inputs("P", pressure, "Q", 0)).Right("T");
        double? condensing = evidence.At(new Inputs("P", pressure, "Q", 1)).Right("T");
        return boiling / condensing < 1 - SameTemperature
            && evidence.At(new Inputs("P", pressure, "Q", evidence.Ours("Q") ?? double.NaN)).ErrorOf(finding.Ours) <= SameTemperature
            && SurfaceStates.IsMixtureOfBothPhases(finding, evidence);
    }

    /// <summary>Whether our value is right, and clearly better than that of the original, if it has one.</summary>
    private static bool IsClearlyRight(Finding finding, TableEvidence evidence) =>
        !(evidence.ErrorOf(finding.Ours) > evidence.ErrorOf(finding.Original) / ClearlySmaller)
        && (IsRight(finding, evidence)
            || (SurfaceErrors.IsBesideZero(evidence) && SurfaceErrors.ShrinksWithFinerTable(evidence)));

    /// <summary>
    /// Whether the original has an impossible state and we have the right one. Viscosity and conductivity are less exact in small
    /// tables than the rest, so a larger error is allowed for them.
    /// </summary>
    private static bool IsNearlyRightInsteadOfImpossible(Finding finding, TableEvidence evidence)
    {
        const double NearlyRight = 0.01;
        return evidence.Question.Output is "viscosity" or "conductivity"
            && (evidence.Original("T") <= 0 || evidence.Original("Dmolar") <= 0)
            && new[] { "T", "Dmolar" }.All(output =>
                evidence.Difference(output, evidence.Right(output), evidence.Ours(output)) <= SmallError)
            && evidence.ErrorOf(finding.Ours) <= NearlyRight
            && DefectAt(evidence) is not null;
    }

    /// <summary>
    /// Whether the equations have our value. The pressure of a liquid is not known better than its density: then they must have
    /// the given density at our pressure.
    /// </summary>
    private static bool IsRight(Finding finding, TableEvidence evidence) =>
        evidence.ErrorOf(finding.Ours) <= LargestError || ErrorOfDensityAt(finding.Ours, evidence) <= SameDensity;

    /// <summary>
    /// Whether both pressures of a liquid belong to nearly the given density, and ours not to a clearly worse one.
    /// </summary>
    private static bool IsPressureOfSimilarDensity(Finding finding, TableEvidence evidence)
    {
        const double NotMuchLarger = 1.5;
        double ourError = ErrorOfDensityAt(finding.Ours, evidence);
        return ourError <= SameDensity && ourError <= NotMuchLarger * ErrorOfDensityAt(finding.Original, evidence);
    }

    /// <summary>
    /// How far the density at a pressure is from the given one according to the equations, or NaN if the pressure was not asked for.
    /// </summary>
    private static double ErrorOfDensityAt(Answer pressure, TableEvidence evidence) =>
        evidence.Question.Output == "P" && evidence.Inputs.HasDensity && pressure.IsValue
            ? evidence.Difference(
                "Dmass",
                evidence.Inputs.ValueOf("Dmass"),
                evidence.At(new Inputs("T", evidence.Inputs.ValueOf("T"), "P", pressure.Value)).Right("Dmass"))
            : double.NaN;

    /// <summary>
    /// Small tables cannot reproduce the peak of the conductivity at the critical point, nor pressures of a millionth of a pascal.
    /// There both libraries have errors that make the value useless, and ours must not be much larger.
    /// </summary>
    private static bool AreBothUseless(Finding finding, TableEvidence evidence)
    {
        const double NotMuchLarger = 1.5;
        const double BadValue = 0.01;
        double originalError = evidence.ErrorOf(finding.Original);
        bool isAtPeak = SurfaceErrors.UsualErrorAt(evidence) == UselessValue;
        return (evidence.Question.Output == "conductivity" || evidence.Right("P") < NearlyVacuum)
            && originalError > (isAtPeak ? BadValue : UselessValue)
            && evidence.ErrorOf(finding.Ours) <= NotMuchLarger * originalError;
    }

    /// <summary>
    /// At the critical point the conductivity is infinite. So close to its temperature no table has it with less than a percent of
    /// error, not even a finer one.
    /// </summary>
    private static bool IsAtInfiniteConductivity(Finding finding, TableEvidence evidence)
    {
        const double VeryNear = 5e-3;
        return evidence.Question.Output is "conductivity" or "Prandtl"
            && Math.Abs(evidence.Right("T") / evidence.At(Inputs.None).Right("T_critical") - 1 ?? 1) < VeryNear
            && evidence.ErrorOf(finding.Ours) <= UselessValue;
    }

    /// <summary>
    /// How far the density of a mixture of liquid and vapour with this quality is from the given one, or NaN if there is none. The
    /// equations themselves have a quality of -1 if the density is that of the saturated fluid except for rounding.
    /// </summary>
    private static double ErrorOfDensityWith(Answer quality, TableEvidence evidence)
    {
        if (!evidence.Inputs.HasDensity || !quality.IsValue)
        {
            return double.NaN;
        }

        TableEvidence boiling = evidence.At(new Inputs("T", evidence.Inputs.ValueOf("T"), "Q", quality.Value));
        return evidence.Difference("Dmass", evidence.Inputs.ValueOf("Dmass"), boiling.Right("Dmass"));
    }

    private static KnownDefect? DefectAt(TableEvidence evidence)
    {
        double Constant(string name) => evidence.At(Inputs.None).Right(name) ?? double.NaN;
        double temperature = evidence.Right("T") ?? double.NaN;
        double pressure = evidence.Right("P") ?? double.NaN;
        double density = evidence.Right("Dmolar") ?? double.NaN;
        if (temperature >= Constant("T_critical") || pressure >= Constant("p_critical"))
        {
            return s_aboveCritical;
        }

        TableEvidence boiling = evidence.At(new Inputs("P", pressure, "Q", 0));
        TableEvidence condensing = evidence.At(new Inputs("P", pressure, "Q", 1));
        const double SameTemperature = 1e-6;
        bool isLiquid = density > Constant("rhomolar_critical");
        if (!isLiquid && boiling.Right("T") / condensing.Right("T") < 1 - SameTemperature)
        {
            return s_blend;
        }

        const double Near = 0.05;
        const double FewTimes = 3;
        double lowest = evidence.At(new Inputs("T", Constant("T_min"), "Q", 1)).Right("P") ?? 0;
        return !isLiquid && evidence.Inputs.Has("T") ? s_thinGas
            : !isLiquid && pressure < FewTimes * lowest ? s_coldVapour
            : IsNearSaturation(evidence, Near) ? s_border
            : null;
    }

    private static bool IsNearSaturation(TableEvidence evidence, double largestDistance)
    {
        double? boiling = evidence.At(new Inputs("P", evidence.Right("P") ?? double.NaN, "Q", 0)).Right("T");
        return Math.Abs(evidence.Right("T") / boiling - 1 ?? 1) < largestDistance;
    }

    /// <summary>
    /// The industrial formulation of water has separate equations for the temperature from pressure with enthalpy or entropy,
    /// with errors of some millikelvins. Whether its main equation has both the given property and our answer at our temperature.
    /// </summary>
    private static bool IsConfirmedByForwardEquation(Finding finding, TableEvidence evidence)
    {
        const double SameValue = 1e-6;
        Inputs inputs = evidence.Inputs;
        if (evidence.Table.Source != "IF97" || !inputs.Has("P") || inputs.Has("T") || inputs.HasQuality
            || evidence.Ours("T") is not { } temperature)
        {
            return false;
        }

        (string name, double wanted) = inputs.Name1 == "P" ? (inputs.Name2, inputs.Value2) : (inputs.Name1, inputs.Value1);
        string output = evidence.Question.Output;
        TableEvidence state = evidence.At(new Inputs("P", inputs.ValueOf("P"), "T", temperature));
        return evidence.Difference(name, wanted, state.Right(name)) <= SameValue
            && (output == "T" || evidence.Difference(output, finding.Ours.ValueOrNull, state.Right(output)) <= SameValue);
    }
}
