using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>Errors of the original in single properties of the tables BICUBIC and TTSE. The state itself is right.</summary>
internal static class GridPropertyDefects
{
    private static readonly KnownDefect s_oldState = new(
        "09-T4", "Tables: ideal heat capacity and surface tension belong to another state");

    private static readonly KnownDefect s_transportCell = new(
        "09-T6", "TTSE tables: viscosity and conductivity come from the cell next to the right one");

    private static readonly KnownDefect s_noConductivity = new(
        "09-T8", "Tables of a fluid without conductivity: the Prandtl number is 0, and there is no viscosity at saturation");

    private static readonly KnownDefect s_impossible = new(
        "09-T10", "Tables: impossible or useless derivatives next to the critical point, for example negative heat capacities");

    private static readonly KnownDefect s_lostTransport = new(
        "09-T11", "Tables: viscosity and conductivity are lost where the equation failed at a neighbouring point");

    private static readonly KnownDefect s_startOfCurve = new(
        "09-T12", "Tables: no derivatives along the saturation curve between its first two points");

    private static readonly KnownDefect s_rememberedPoints = new(
        "09-T13", "Tables of a blend: the derivative of a boiling state depends on whether it was given with the temperature");

    private static readonly KnownDefect s_uniformHeatCapacity = new(
        "05-B10", "Properties of a uniform fluid are given for a mixture of liquid and vapour");

    /// <summary>Returns the error that explains the difference, or null.</summary>
    public static KnownDefect? Find(Finding finding, TableEvidence evidence) =>
        IsOfOldState(finding, evidence) ? s_oldState
        : IsUniformAlthoughBoiling(finding, evidence) ? s_uniformHeatCapacity
        : IsImpossible(finding, evidence) || IsUselessDerivative(finding, evidence) ? s_impossible
        : IsWithoutConductivity(finding, evidence) ? s_noConductivity
        : IsLostTransportProperty(finding, evidence) ? s_lostTransport
        : IsAtStartOfCurve(finding, evidence) ? s_startOfCurve
        : IsWithRememberedPoints(finding, evidence) ? s_rememberedPoints
        : IsTransportCell(finding, evidence) ? s_transportCell
        : null;

    /// <summary>
    /// Next to the critical point the interpolated values are too rough for derivatives. No stable fluid has a negative heat
    /// capacity, viscosity or conductivity, so we refuse these and everything that is calculated with them.
    /// </summary>
    private static bool IsImpossible(Finding finding, TableEvidence evidence)
    {
        string[] neededFor = evidence.Question.Output switch
        {
            "Cpmolar" or "Cpmass" or "isobaric_expansion_coefficient" => ["Cpmolar"],
            "Cvmolar" or "Cvmass" => ["Cvmolar"],
            "speed_of_sound" => ["Cpmolar", "Cvmolar"],
            "Prandtl" => ["Cpmolar", "viscosity", "conductivity"],
            "viscosity" or "conductivity" or "isothermal_compressibility" or "isentropic_expansion_coefficient" =>
                [evidence.Question.Output],
            _ => [],
        };
        if (!finding.Ours.IsValue && evidence.Original("Cpmolar") < 0 && GridStates.DoWeRefuseState(evidence))
        {
            return true; // No such state exists, even if some of its properties happen to be right.
        }

        if (!finding.Ours.IsValue && GridStates.DirectInputs(evidence, evidence.Ours) is { } ourState
            && neededFor.Any(output => evidence.At(ourState).Original(output) < 0))
        {
            return true; // The original has the impossible value at our state, too. It was found in another cell, by luck.
        }

        const double NearlyRight = 0.1;
        double largestError = finding.Original.IsValue ? evidence.ErrorOf(finding.Original) : NearlyRight;
        return neededFor.Any(output => evidence.Original(output) < 0)
            && (!finding.Ours.IsValue || evidence.ErrorOf(finding.Ours) < largestError);
    }

    /// <summary>
    /// Whether we refuse a derivative next to the critical point, where the original has a heat capacity that is wrong as well.
    /// </summary>
    private static bool IsUselessDerivative(Finding finding, TableEvidence evidence)
    {
        const double LargeError = 0.1;
        bool needsDerivatives = evidence.Question.Output is "Cpmolar" or "Cpmass" or "Cvmolar" or "Cvmass" or "speed_of_sound"
            or "Prandtl" or "isothermal_compressibility" or "isentropic_expansion_coefficient";
        return !finding.Ours.IsValue
            && needsDerivatives
            && GridErrors.IsNearCriticalPoint(evidence)
            && evidence.Difference("Cpmolar", evidence.Right("Cpmolar"), evidence.Original("Cpmolar")) >= LargeError;
    }

    /// <summary>
    /// Where an equation fails at a single point of the grid or of the saturation curve, the tables of the original contain
    /// infinity and everything interpolated from it is lost, or taken from another cell. Its own equations must give our value.
    /// </summary>
    private static bool IsLostTransportProperty(Finding finding, TableEvidence evidence)
    {
        const double SameValue = 5e-3;
        bool isLost = !finding.Original.IsValue
            || (evidence.Question.Output == "Prandtl" && finding.Original.Value == 0) // Divided by infinity.
            || HasLostCorner(evidence);
        return isLost
            && evidence.Question.Output is "viscosity" or "conductivity" or "Prandtl"
            && evidence.ErrorOf(finding.Ours) <= SameValue;
    }

    /// <summary>Whether only our equations know the viscosity at one of the points around the state.</summary>
    private static bool HasLostCorner(TableEvidence evidence) =>
        GridStates.DirectInputs(evidence, evidence.Right) is { } state
        && new TableCell(evidence.At(state)).Points.Select(evidence.At).Any(corner =>
            corner.Right("viscosity") is null && corner.RightFromUs("viscosity") is not null);

    /// <summary>
    /// The original refuses the slope of the saturation curve between its first two points, with a message about the index 0 or 1.
    /// </summary>
    private static bool IsAtStartOfCurve(Finding finding, TableEvidence evidence)
    {
        const double SameValue = 1e-4;
        return !finding.Original.IsValue
            && finding.Original.Message.Contains("to calc_first_saturation_deriv", StringComparison.Ordinal)
            && evidence.ErrorOf(finding.Ours) <= SameValue;
    }

    /// <summary>
    /// Whether the original has our derivative if it gets the pressure and the quality of the same boiling state.
    /// </summary>
    private static bool IsWithRememberedPoints(Finding finding, TableEvidence evidence)
    {
        const double SameState = 1e-9;
        const double SameValue = 1e-6;
        return evidence.Question.Output is "d(Dmolar)/d(P)|Hmolar" or "d(Dmolar)/d(Hmolar)|P"
            && evidence.Inputs.Has("T")
            && evidence.Ours("Phase") == Phases.TwoPhase
            && evidence.Ours("P") is { } pressure && evidence.Ours("Q") is { } quality
            && TableEvidence.IsClose(evidence.Original("P"), pressure, SameState)
            && TableEvidence.IsClose(
                finding.Ours.ValueOrNull,
                evidence.At(new Inputs("P", pressure, "Q", quality)).Original(evidence.Question.Output),
                SameValue);
    }

    /// <summary>
    /// If there is no equation for the conductivity, the Prandtl number is not known, but the viscosity is. The equations must
    /// agree with that.
    /// </summary>
    private static bool IsWithoutConductivity(Finding finding, TableEvidence evidence)
    {
        const double SameValue = 1e-3;
        if (evidence.At(new Inputs("T", evidence.Right("T") ?? double.NaN, "Q", 1)).Right("conductivity") is not null)
        {
            return false;
        }

        return evidence.Question.Output switch
        {
            "Prandtl" => finding.Original.ValueOrNull == 0 && !finding.Ours.IsValue,
            "viscosity" => !finding.Original.IsValue && evidence.Ours("Q") is not null
                && TableEvidence.IsClose(finding.Ours.ValueOrNull, evidence.Right("viscosity"), SameValue),
            _ => false,
        };
    }

    /// <summary>These depend on the temperature alone, so the equations must give our value at our temperature.</summary>
    private static bool IsOfOldState(Finding finding, TableEvidence evidence)
    {
        const double SameValue = 1e-9;
        if (evidence.Question.Output is not ("Cp0molar" or "surface_tension"))
        {
            return false;
        }

        bool isSurface = evidence.Question.Output == "surface_tension";
        if (isSurface && evidence.Ours("Q") is not (>= 0 and <= 1))
        {
            return !finding.Ours.IsValue; // There is no surface in a single phase.
        }

        const double NearlyZeroDensity = 1e-10;
        double temperature = evidence.Ours("T") ?? double.NaN;
        Inputs atTemperature = isSurface
            ? new Inputs("T", temperature, "Q", 0)
            : new Inputs("T", temperature, "Dmolar", NearlyZeroDensity);
        return TableEvidence.IsClose(finding.Ours.ValueOrNull, evidence.At(atTemperature).Right(evidence.Question.Output), SameValue);
    }

    private static bool IsUniformAlthoughBoiling(Finding finding, TableEvidence evidence) =>
        !finding.Ours.IsValue
        && evidence.Question.Output is "Cpmolar" or "Cpmass" or "Cvmolar" or "Cvmass" or "speed_of_sound" or "Prandtl"
            or "viscosity" or "conductivity"
        && evidence.Original("Q") is > 0 and < 1;

    /// <summary>
    /// Both methods interpolate these two linearly in a cell of the same table. So BICUBIC, for which the original chooses the
    /// right cell, must give the value of our TTSE at our state.
    /// </summary>
    private static bool IsTransportCell(Finding finding, TableEvidence evidence)
    {
        const double SameValue = 1e-5; // The peak of the conductivity at the critical point is not known better.
        if (evidence.Table.Method != TableFluid.TaylorSeries || GridStates.DirectInputs(evidence, evidence.Ours) is not { } direct)
        {
            return false;
        }

        TableFluid table = evidence.Table with { Method = TableFluid.Bicubic };
        var bicubic = new TableEvidence(
            table, evidence.Question.At(direct) with { Fluid = table.ToString() }, evidence.OriginalLibrary, evidence.OurLibrary);
        double? expected = evidence.Question.Output switch
        {
            "viscosity" or "conductivity" => bicubic.Original(evidence.Question.Output),
            "Prandtl" => bicubic.Original("viscosity") * evidence.At(direct).Ours("Cpmass") / bicubic.Original("conductivity"),
            _ => null,
        };
        return TableEvidence.IsClose(finding.Ours.ValueOrNull, expected, SameValue)
            || (bicubic.Original(evidence.Question.Output) is null && IsBetterThanNextCell(finding, evidence))
            || (!finding.Ours.IsValue && expected is null && evidence.Right(evidence.Question.Output) is null
                && evidence.Question.Output is "viscosity" or "conductivity");
    }

    /// <summary>Where even BICUBIC has no value because of 09-T11, the equations must decide.</summary>
    private static bool IsBetterThanNextCell(Finding finding, TableEvidence evidence)
    {
        const double UsualError = 5e-3;
        const double NotNoticeablyWorse = 1.1;
        double ourError = evidence.ErrorOf(finding.Ours);
        return ourError <= UsualError && ourError <= NotNoticeablyWorse * evidence.ErrorOf(finding.Original);
    }
}
