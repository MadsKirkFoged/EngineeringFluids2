using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// How large our errors in small tables may be. This is needed where the original has the wrong state, so that only the equations
/// can tell what is right, and no table agrees with them exactly.
/// </summary>
internal static class GridErrors
{
    /// <summary>
    /// The largest error of ours, relative to the equations. Small tables have it next to the saturation curve and to the
    /// critical point.
    /// </summary>
    public const double LargestError = 0.1;

    /// <summary>Small tables have this error in many places. A smaller one of either library proves nothing.</summary>
    public const double UsualError = 2e-3;

    /// <summary>
    /// Next to the saturation curve the points of one phase end, and the formula of the last ones is continued. This is the largest
    /// error of properties that small tables contain, if the critical point is far.
    /// </summary>
    public const double LargestErrorBesideCurve = 5e-3;

    /// <summary>With such an error, the original cannot serve as a reference.</summary>
    public const double UselessValue = 0.01;

    /// <summary>
    /// Next to the critical point the step from liquid to gas is not larger than this. Tables whose points are on both sides of it
    /// have such errors, no matter how they are used.
    /// </summary>
    public const double LargestCriticalError = 0.3;

    /// <summary>
    /// Whether the state is less than one column of the table away from the critical temperature. There the cells have points of
    /// liquid and gas, and everything changes so fast that no small table has it. Then only our state as a whole can be checked.
    /// </summary>
    public static bool IsRoughCriticalState(TableEvidence evidence)
    {
        const double LargestDistance = 0.1;
        const double NotWorse = 1.5;
        double almostThere = Math.Min(LargestDistance, new TableCell(evidence).RelativeStepOfTemperature);
        bool isHot = evidence.Ours("T") >= evidence.At(Inputs.None).Right("T_critical"); // Then there is no liquid and no gas.
        bool isRightPhase = IsPhaseOfOurState(evidence) && (isHot || IsDensityOnRightSide(evidence));
        string asked = evidence.Question.Output;
        bool isKnown = evidence.Right(asked) is not null || evidence.RightFromUs(asked) is not null
            || evidence.Original(asked) is not null || HasUniformFluid(evidence, asked);
        return isKnown
            && (asked != "Phase" || isRightPhase)
            && Math.Abs(evidence.Right("T") / evidence.At(Inputs.None).Right("T_critical") - 1 ?? 1) < almostThere
            && new[] { "T", "P" }.All(output => IsWithin(output, LargestError))
            && new[] { "Dmolar", "Hmolar", "Smolar" }.All(output => IsWithin(output, LargestCriticalError));

        bool IsWithin(string output, double largestError)
        {
            double? right = evidence.Right(output);
            double ourError = evidence.Difference(output, right, evidence.Ours(output));
            return ourError <= largestError
                || ourError <= NotWorse * evidence.Difference(output, right, evidence.Original(output));
        }
    }

    /// <summary>
    /// Whether the equations have a property for the liquid or gas of our temperature and density. The error of a table can move a
    /// uniform fluid beyond the saturation curve. For a boiling fluid the equations have no viscosity and no speed of sound.
    /// </summary>
    private static bool HasUniformFluid(TableEvidence evidence, string output) =>
        evidence.OurState() is { } state && state.Reference(output) is not null;

    /// <summary>
    /// Whether our error comes from the size of the table alone. Then the answer, or the temperature or pressure of the whole
    /// state, must become much better if the table has three times as many rows and columns. An error of a formula or of the search
    /// would remain. At the critical point the density changes like a root, so errors shrink slowly there.
    /// </summary>
    /// <remarks>
    /// An error of the search can be proportional to the steps of the grid and shrink as well. So our own tables must have the given
    /// property at our state. If the original has our state, it knows the right answer, and there is no excuse.
    /// </remarks>
    public static bool ShrinksWithFinerGrid(Finding finding, TableEvidence evidence)
    {
        const int Finer = 3;
        const double Shrunk = 0.5;
        if (!finding.Ours.IsValue || GridStates.HasOriginalOurState(evidence) || !GridStates.DoOurTablesAgree(finding, evidence))
        {
            return false;
        }

        (int columns, int rows) = new TableCell(evidence).Size();
        FormattableString options = $$$"""?{"grid":{"Nx":{{{Finer * columns}}},"Ny":{{{Finer * rows}}}}}""";
        TableFluid finer = evidence.Table with { Options = FormattableString.Invariant(options) };
        TableEvidence better = evidence with
        {
            Table = finer,
            Question = evidence.Question with { Fluid = finer.ToString() },
        };
        string found = evidence.Inputs.Has("T") ? "P" : "T";
        bool isStateBetter = ErrorOf(evidence, found) >= UselessValue && Shrinks(found);
        return evidence.Question.Output == "Phase"
            ? isStateBetter && better.Ours("Phase") == better.Right("Phase")
            : isStateBetter || Shrinks(evidence.Question.Output);

        bool Shrinks(string output) => ErrorOf(better, output) <= Shrunk * ErrorOf(evidence, output);

        static double ErrorOf(TableEvidence table, string output) =>
            table.Difference(output, table.Reference(output), table.Ours(output));
    }

    /// <summary>
    /// Whether we refuse a whole state that is less than one column of the table away from the critical temperature. Errors of the
    /// pressure and density are so large there that a solution can contradict the saturation curve. No other refusal is excused.
    /// </summary>
    public static bool IsRefusedNextToCriticalPoint(Finding finding, TableEvidence evidence)
    {
        double distance = Math.Abs(evidence.Right("T") / evidence.At(Inputs.None).Right("T_critical") - 1 ?? 1);
        return !finding.Ours.IsValue
            && finding.Ours.Message.Contains("does not fit the saturation curve", StringComparison.Ordinal)
            && distance < Math.Min(LargestError, new TableCell(evidence).RelativeStepOfTemperature)
            && GridStates.DoWeRefuseState(evidence);
    }

    /// <summary>
    /// The isentropic exponent is a stiffness divided by the pressure, and the pressure of a cold liquid is not known from its
    /// density. Whether the stiffness is right, as far as the density changes with pressure at all.
    /// </summary>
    public static bool IsRightForOurPressure(Finding finding, TableEvidence evidence)
    {
        const double UsualErrorOfStiffness = 0.2;
        const string Exponent = "isentropic_expansion_coefficient";
        double errorOfStiffness = Math.Max(UsualErrorOfStiffness, TableTolerance.RoundingOfPressureDerivative(evidence));
        return evidence.Question.Output == Exponent
            && evidence.Ours("Phase") == Phases.Liquid
            && TableEvidence.IsClose(
                finding.Ours.ValueOrNull * evidence.Ours("P"), evidence.Right(Exponent) * evidence.Right("P"), errorOfStiffness);
    }

    /// <summary>
    /// Whether our answer is as rough as those of small tables are beside the saturation curve and close to the critical point, but
    /// better than a rough one of the original.
    /// </summary>
    public static bool IsBetterThanUseless(Finding finding, TableEvidence evidence) =>
        evidence.ErrorOf(finding.Original) is >= UselessValue and var originalError
        && evidence.ErrorOf(finding.Ours)
            <= Math.Min(IsPrecise(evidence.Question.Output) ? LargestError : LargestCriticalError, originalError);

    /// <summary>
    /// Whether a saturated state is just before the critical point, where the density changes so fast that even the original
    /// is far from the right value, and we are not much farther. The points there depend on how a library ends the curve. An error
    /// that tables usually have needs no comparison.
    /// </summary>
    public static bool IsAtEndOfCurve(Finding finding, TableEvidence evidence)
    {
        const double NotMuchLarger = 1.5;
        double largestDistance = finding.Original.IsValue ? 1e-3 : 2e-3; // The curve of the original sometimes ends that early.
        double? critical = evidence.At(Inputs.None).Right("T_critical");
        bool isNear = Math.Abs(evidence.Right("T") / critical - 1 ?? 1) <= largestDistance;
        if (!evidence.Inputs.HasQuality || !(isNear || IsAfterLastRegularPressure(evidence)))
        {
            return false;
        }

        double originalError = evidence.ErrorOf(finding.Original);
        if (finding.Original.IsValue && evidence.ErrorOf(finding.Ours) <= UsualError)
        {
            return true;
        }

        return !finding.Original.IsValue ? evidence.ErrorOf(finding.Ours) <= LargestError
            : double.IsNaN(originalError)
            ? TableEvidence.IsClose(finding.Ours.ValueOrNull, finding.Original.ValueOrNull, LargestError)
            : originalError >= UselessValue && evidence.ErrorOf(finding.Ours) <= NotMuchLarger * originalError;
    }

    /// <summary>
    /// Whether a saturated state lies between the last two points of the saturation table. All pressures but the last one have the
    /// same ratio, and the last one is that of the critical point. For air this interval begins at 3.76 MPa and 132.27 K.
    /// </summary>
    private static bool IsAfterLastRegularPressure(TableEvidence evidence)
    {
        const int Intervals = 999;
        TableEvidence constants = evidence.At(Inputs.None);
        double? critical = constants.Right("p_critical");
        double? lowest = evidence.At(new Inputs("T", constants.Right("T_min") ?? double.NaN, "Q", 0)).Right("P");
        double ratio = Math.Pow(critical / lowest ?? double.NaN, 1.0 / Intervals);
        return evidence.Right("P") > critical / ratio;
    }

    /// <summary>
    /// Whether our state is that of the equations and the answer nearly the right one. Beside the saturation curve, a table of
    /// enthalpy can have a clearly worse density at this very state than where it was found.
    /// </summary>
    public static bool IsRightState(Finding finding, TableEvidence evidence)
    {
        const double NearlyRight = 0.02;
        return IsSame(evidence, "P") && IsSame(evidence, "T", "Dmolar", "Hmolar", "Smolar")
            && evidence.ErrorOf(finding.Ours) <= (TableTolerance.IsStored(evidence.Question.Output) ? UsualError : NearlyRight);
    }

    /// <summary>
    /// Whether nothing but noise is left of a property, because the density of a cold liquid does not change in any digit between
    /// two pressures of the grid. Everything else about the state must be right.
    /// </summary>
    public static bool IsOnlyNoise(TableEvidence evidence)
    {
        const double Everything = 1;
        return TableTolerance.RoundingOfPressureDerivative(evidence) >= Everything && IsRightExceptForPressure(evidence);
    }

    /// <summary>Whether everything else about our state is that of the equations.</summary>
    public static bool IsRightExceptForPressure(TableEvidence evidence) =>
        IsSame(evidence, "T", "Dmolar", "Hmolar", "Smolar");

    private static bool IsSame(TableEvidence evidence, params string[] outputs) => outputs.All(
        output => evidence.Difference(output, evidence.Right(output), evidence.Ours(output)) <= UsualError);

    /// <summary>
    /// Whether the right state lies in a cell with points of both phases. The original has found a cell beside it, and so have
    /// we, and it depends on luck which of the two is better.
    /// </summary>
    public static bool AreBothExtrapolated(Finding finding, TableEvidence evidence) =>
        finding.Original.IsValue && finding.Ours.IsValue
        && ErrorAtOurState(finding.Ours, evidence)
            <= (IsNearCriticalPoint(evidence) || !IsPrecise(evidence.Question.Output) ? LargestCriticalError : LargestError)
        && IsCellMixed(evidence);

    /// <summary>Whether a table contains a property together with its derivatives.</summary>
    public static bool IsPrecise(string output) =>
        TableTolerance.IsStored(output) && output is not ("viscosity" or "conductivity");

    /// <summary>
    /// Whether a small table may have a useless value of a property where the state itself is right. A wrong phase or quality is always
    /// an error.
    /// </summary>
    public static bool MayBeUseless(string output) => !IsPrecise(output) && output is not ("Phase" or "Q");

    /// <summary>Whether the right state lies in a cell with points of both phases, or without values at some points.</summary>
    public static bool IsCellMixed(TableEvidence evidence) =>
        !evidence.Inputs.HasQuality
        && GridStates.DirectInputs(evidence, evidence.Right) is { } right
        && new TableCell(evidence.At(right)).IsMixed();

    /// <summary>
    /// The equations of the original do not always find the state from the given properties, but from temperature and pressure.
    /// If it refuses this as well, our own equations are asked. Other suites check them.
    /// </summary>
    public static double ErrorAtOurState(Answer answer, TableEvidence evidence)
    {
        double error = evidence.ErrorOf(answer);
        if (double.IsNaN(error) && evidence.Ours("T") is { } temperature && evidence.Ours("P") is { } pressure)
        {
            error = evidence.At(new Inputs("T", temperature, "P", pressure)).ErrorOf(answer);
        }

        if (double.IsNaN(error))
        {
            error = evidence.Difference(
                evidence.Question.Output, evidence.RightFromUs(evidence.Question.Output), answer.ValueOrNull);
        }

        return double.IsNaN(error) ? ErrorOnCurve(answer, evidence) : error;
    }

    /// <summary>
    /// The error of a liquid or gas compared with the saturated one, where the equations themselves refuse the property. Either the
    /// state is on the saturation curve, and the equations count it to the boiling fluid. Or the liquid is frozen: at the same
    /// temperature it is almost the boiling one, whatever its pressure.
    /// </summary>
    private static double ErrorOnCurve(Answer answer, TableEvidence evidence)
    {
        double? phase = evidence.Ours("Phase");
        if (evidence.Ours("T") is not { } temperature || phase is not (Phases.Liquid or Phases.Gas))
        {
            return double.NaN;
        }

        TableEvidence saturated = evidence.At(new Inputs("T", temperature, "Q", phase == Phases.Gas ? 1 : 0));
        return IsFrozen(evidence) || IsOnSaturationCurve(evidence, phase.Value) ? saturated.ErrorOf(answer) : double.NaN;
    }

    /// <summary>Whether the equations refuse a liquid that we find in the table. Tables do not know the melting curve.</summary>
    public static bool IsFrozen(TableEvidence evidence) =>
        evidence.Inputs.Are("P", "T")
        && evidence.Ours("Phase") == Phases.Liquid
        && evidence.Right("Dmolar") is null && evidence.RightFromUs("Dmolar") is null
        && evidence.Inputs.ValueOf("P")
            > evidence.At(new Inputs("T", evidence.Inputs.ValueOf("T"), "Q", 0)).Right("P");

    /// <summary>
    /// The error of a derivative if the state is on the saturation curve and we count it to the boiling fluid. The derivative
    /// jumps there. Infinite for all other states.
    /// </summary>
    public static double ErrorInTwoPhases(Answer answer, TableEvidence evidence)
    {
        const double Trace = 1e-4;
        return evidence.Ours("Phase") == Phases.TwoPhase && evidence.Ours("P") is { } pressure
            && evidence.Ours("Q") is { } quality && Math.Min(Math.Abs(quality), Math.Abs(1 - quality)) <= Trace
            ? evidence.At(new Inputs("P", pressure, "Q", quality > 0.5 ? 1 - Trace : Trace)).ErrorOf(answer)
            : double.PositiveInfinity;
    }

    /// <summary>Whether we name the single phase that belongs to our temperature, pressure and density.</summary>
    public static bool IsPhaseOfOurState(TableEvidence evidence)
    {
        TableEvidence constants = evidence.At(Inputs.None);
        bool isHot = evidence.Ours("T") >= constants.Right("T_critical");
        bool isCompressed = evidence.Ours("P") >= constants.Right("p_critical");
        bool isDense = evidence.Ours("Dmolar") > constants.Right("rhomolar_critical");
        return evidence.Ours("Phase") == (isHot, isCompressed) switch
        {
            (true, true) => Phases.Supercritical,
            (true, false) => Phases.SupercriticalGas,
            (false, true) => Phases.SupercriticalLiquid,
            _ => isDense ? Phases.Liquid : Phases.Gas,
        };
    }

    /// <summary>
    /// Whether our density is that of a liquid or of a gas like the right one. Next to the critical point, the small error of
    /// temperature or pressure decides whether the fluid is called supercritical.
    /// </summary>
    public static bool IsDensityOnRightSide(TableEvidence evidence)
    {
        double? critical = evidence.At(Inputs.None).Right("rhomolar_critical");
        return (evidence.Ours("Dmolar") - critical) * (evidence.Right("Dmolar") - critical) > 0;
    }

    /// <summary>
    /// Whether the state is exactly on the saturation curve, so that nobody can tell if a little of the other phase is there.
    /// </summary>
    public static bool IsOnSaturationCurve(TableEvidence evidence, double ourPhase)
    {
        const double Trace = 1e-4;
        return ourPhase switch
        {
            Phases.Liquid => Math.Abs(evidence.Right("Q") ?? 1) <= Trace,
            Phases.Gas => Math.Abs(1 - evidence.Right("Q") ?? 1) <= Trace,
            _ => false,
        };
    }

    public static bool IsNearCriticalPoint(TableEvidence evidence)
    {
        const double Near = 0.1;
        return Math.Abs(evidence.Right("T") / evidence.At(Inputs.None).Right("T_critical") - 1 ?? 1) < Near;
    }
}
