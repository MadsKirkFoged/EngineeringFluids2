using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Checks the states that both libraries find in a grid with the tables of the original. It needs no search when it gets the
/// pressure with temperature or enthalpy, so these answers show whether a search has ended in the right place.
/// </summary>
internal static class GridStates
{
    /// <summary>Whether the tables of the original give the wanted property at a state found by either library.</summary>
    public static bool IsConsistent(TableEvidence evidence, Func<string, double?> found)
    {
        const double SameValue = 1e-7;
        (string name, double wanted) = SearchedProperty(evidence.Inputs);
        return DirectInputs(evidence, found) is { } direct
            && evidence.Difference(name, wanted, evidence.At(direct).Original(name)) <= SameValue;
    }

    /// <summary>
    /// Whether the original answers the same if it gets the state that it has found. A search can end in the cell next to that of
    /// the state. Then density and temperature are nearly right, but the derivatives and the viscosity are not.
    /// </summary>
    public static bool HasSameAnswerWithoutSearch(TableEvidence evidence)
    {
        const double SameValue = 1e-7;
        string output = evidence.Question.Output;
        return evidence.Original(output) is not { } answer
            || (DirectInputs(evidence, evidence.Original) is { } direct
                && evidence.Difference(output, answer, evidence.At(direct).Original(output)) <= SameValue);
    }

    /// <summary>The same state, in the variables of the table.</summary>
    public static Inputs? DirectInputs(TableEvidence evidence, Func<string, double?> found)
    {
        string variable = evidence.Inputs.Has("T") ? "T" : "Hmolar";
        return found("P") is { } pressure && found(variable) is { } x ? new Inputs(variable, x, "P", pressure) : null;
    }

    public static (string Name, double Value) SearchedProperty(Inputs inputs) =>
        inputs.Name1 is "P" or "T" ? (inputs.Name2, inputs.Value2) : (inputs.Name1, inputs.Value1);

    /// <summary>
    /// Whether the original has our answer at our state, if it does not need to search for it. On the border of two cells, a
    /// hair's breadth decides which one is used.
    /// </summary>
    public static bool TablesConfirmOurState(Finding finding, TableEvidence evidence)
    {
        const double SameValue = 1e-6;
        const double Step = 1e-7;
        string output = evidence.Question.Output;
        return IsConsistent(evidence, evidence.Ours)
            && DirectInputs(evidence, evidence.Ours) is { } direct
            && new[] { 1 - Step, 1, 1 + Step }.Any(factor => evidence.Difference(
                output,
                finding.Ours.Value,
                evidence.At(direct with { Value1 = factor * direct.Value1 }).Original(output)) <= SameValue);
    }

    /// <summary>
    /// Between two Taylor series the values jump, so that some do not occur at all. Then both libraries continue one of the
    /// series a little, and the table of the original has another value at the state of either library. Our own tables must show
    /// this jump beside our state. Otherwise they have the given property somewhere, and we should have found it.
    /// </summary>
    public static bool IsInGapBetweenSeries(TableEvidence evidence) =>
        evidence.Table.Method == TableFluid.TaylorSeries
        && !IsConsistent(evidence, evidence.Original)
        && !IsConsistent(evidence, evidence.Ours)
        && DoOurTablesJumpOverGivenValue(evidence);

    /// <summary>
    /// Whether our own tables have the given property at our state, or only less and more of it on the two sides of a jump beside it.
    /// </summary>
    public static bool HaveOurTablesGivenValueOrJump(TableEvidence evidence) =>
        DoOurTablesHaveGivenValue(evidence) || DoOurTablesJumpOverGivenValue(evidence);

    /// <summary>Whether our tables jump from less than the given property to more, half a step of the grid from our state or nearer.</summary>
    private static bool DoOurTablesJumpOverGivenValue(TableEvidence evidence)
    {
        const double LargestDistance = 0.5;
        const double SameValue = 1e-6;
        const int Halvings = 30;
        if (OurStateWithoutSearch(evidence) is not { } state)
        {
            return false;
        }

        (string name, double wanted) = SearchedProperty(evidence.Inputs);
        TableEvidence StateAt(double steps) => state.At(new TableCell(state).Beside(evidence.Inputs.Has("P"), steps));
        double ExcessAt(double steps) => StateAt(steps).Ours(name) - wanted ?? double.NaN;

        (double low, double high) = (-LargestDistance, LargestDistance);
        double excessOfLow = ExcessAt(low);
        if (!(excessOfLow * ExcessAt(high) < 0))
        {
            return false;
        }

        for (int i = 0; i < Halvings; i++)
        {
            double middle = (low + high) / 2;
            (low, high) = excessOfLow * ExcessAt(middle) > 0 ? (middle, high) : (low, middle);
        }

        return evidence.Difference(name, StateAt(low).Ours(name), StateAt(high).Ours(name)) > SameValue;
    }

    /// <summary>
    /// Our state in the variables of the table, or null if we have none. The error of the pressure can lead a little beyond the
    /// saturation curve, so the phase is named. The hottest states are only in the table of temperature. That of enthalpy has none
    /// there, or a colder state, if the enthalpy of a cubic equation falls again.
    /// </summary>
    private static TableEvidence? OurStateWithoutSearch(TableEvidence evidence)
    {
        const double SamePlace = 0.1;
        if (DirectInputs(evidence, evidence.Ours) is not { } direct || evidence.Ours("T") is not { } temperature)
        {
            return null;
        }

        TableEvidence state = At(direct);
        TableEvidence stateInOtherTable = At(new Inputs("T", temperature, "P", direct.ValueOf("P")));
        return TableEvidence.IsClose(state.Ours("T"), temperature, SamePlace) && !IsOnlyInOtherTable() ? state : stateInOtherTable;

        // Then the equations must confirm the temperature, since the table of enthalpy does not.
        bool IsOnlyInOtherTable()
        {
            const double SameValue = 1e-6;
            (string name, double wanted) = SearchedProperty(evidence.Inputs);
            return evidence.Inputs.Has("P")
                && !(evidence.Difference(name, wanted, state.Ours(name)) <= SameValue)
                && evidence.Difference(name, wanted, stateInOtherTable.Ours(name)) <= SameValue
                && evidence.Difference("T", evidence.Right("T"), temperature) <= GridErrors.LargestErrorBesideCurve;
        }

        TableEvidence At(Inputs inputs) =>
            evidence.At(inputs with { ImposedPhase = Phases.NameOf(evidence.Ours("Phase")) });
    }

    /// <summary>
    /// Between two Taylor series the values jump. If the state is there, the last digits decide which series is used. Then the
    /// original must have our answer a hair's breadth from our state, and jump there from less than the given property to more.
    /// </summary>
    public static bool IsBetweenSeries(Finding finding, TableEvidence evidence)
    {
        const double Step = 1e-7;
        const double SameValue = 1e-6;
        if (evidence.Table.Method != TableFluid.TaylorSeries || !finding.Ours.IsValue
            || DirectInputs(evidence, evidence.Ours) is not { } direct)
        {
            return false;
        }

        string output = evidence.Question.Output;
        (string name, double wanted) = SearchedProperty(evidence.Inputs);
        TableEvidence before = evidence.At(direct with { Value1 = (1 - Step) * direct.Value1 });
        TableEvidence after = evidence.At(direct with { Value1 = (1 + Step) * direct.Value1 });
        bool isJump = direct == evidence.Inputs || (before.Original(name) - wanted) * (after.Original(name) - wanted) <= 0;
        return isJump && new[] { before, after }.Any(
            side => evidence.Difference(output, finding.Ours.Value, side.Original(output)) <= SameValue);
    }

    /// <summary>
    /// Whether our own tables give the wanted property and our answer at the state that we have found, if they do not need to search
    /// for it. An error of the search shows here even if nobody else knows the right state.
    /// </summary>
    public static bool DoOurTablesAgree(Finding finding, TableEvidence evidence)
    {
        if (!DoOurTablesHaveGivenValue(evidence))
        {
            return false;
        }

        if (evidence.Ours("Phase") == Phases.TwoPhase || OurStateWithoutSearch(evidence) is not { } state || IsSameQuestion(state, evidence))
        {
            return true;
        }

        string output = evidence.Question.Output;
        bool isBesideHole = GridErrors.IsCellMixed(evidence);
        return output == "Phase"
            || (isBesideHole && !TableTolerance.IsStored(output) && state.Ours(output) is null) // Refused there.
            || evidence.Difference(output, finding.Ours.Value, state.Ours(output)) <= AllowedJump(evidence, isBesideHole).Answer;
    }

    /// <summary>Whether our own tables give the wanted property at the state that we have found, if they do not need to search for it.</summary>
    public static bool DoOurTablesHaveGivenValue(TableEvidence evidence)
    {
        const double SameQuality = 5e-3;
        if (evidence.Ours("Phase") == Phases.TwoPhase)
        {
            // Nothing is searched for in a grid, and temperature and pressure do not determine the state.
            // On the curve itself, the original counts some states to the single phase.
            double? quality = evidence.Right("Q") is >= 0 and <= 1 and var known ? known : evidence.RightFromUs("Q");
            return evidence.Difference("Q", quality, evidence.Ours("Q")) <= SameQuality;
        }

        if (OurStateWithoutSearch(evidence) is not { } state)
        {
            return false;
        }

        (string name, double wanted) = SearchedProperty(evidence.Inputs);
        return IsSameQuestion(state, evidence)
            || evidence.Difference(name, wanted, state.Ours(name)) <= AllowedJump(evidence, GridErrors.IsCellMixed(evidence)).Given;
    }

    /// <summary>Whether the question already has the variables of the table, so that nothing had to be searched for.</summary>
    private static bool IsSameQuestion(TableEvidence state, TableEvidence evidence) =>
        evidence.Inputs == state.Inputs with { ImposedPhase = evidence.Inputs.ImposedPhase };

    /// <summary>
    /// How much two formulas for the same state may differ, relative to the value: in the property that was given, and in the
    /// answer. They only differ where a state is not described by the formula of its own cell.
    /// </summary>
    private static (double Given, double Answer) AllowedJump(TableEvidence evidence, bool isBesideHole)
    {
        const double SameValue = 1e-6;
        const double ErrorAtBoilingPressure = 1e-4; // There we return the liquid even if it does not fit exactly.
        const double BesideCurve = GridErrors.LargestErrorBesideCurve;
        bool isStored = TableTolerance.IsStored(evidence.Question.Output);
        bool isNearCriticalPoint = GridErrors.IsNearCriticalPoint(evidence);
        bool isRough = isBesideHole || isNearCriticalPoint; // There series are continued as well, and differ more.
        return (IsInGapBetweenSeries(evidence), isBesideHole) switch
        {
            (true, _) => isRough ? (0.1, isStored ? 0.1 : 0.5) : (0.02, isStored ? 0.02 : 0.2),

            // Beside a hole several formulas can stand in for the missing one. They differ by the errors that they have there.
            (false, true) => isNearCriticalPoint ? (0.02, isStored ? 0.1 : 0.5) : (BesideCurve, isStored ? BesideCurve : 0.5),
            (false, false) => (ErrorAtBoilingPressure, SameValue),
        };
    }

    /// <summary>
    /// Whether the other properties are the same in both tables, so that a difference must have another reason than the state.
    /// Viscosity and conductivity are different: beside the saturation curve they come from other points than the rest.
    /// </summary>
    public static bool HasOriginalOurState(TableEvidence evidence)
    {
        const double SameValue = 1e-6;
        string asked = evidence.Question.Output;
        return asked is not ("viscosity" or "conductivity" or "Prandtl")
            && new[] { "T", "P", "Hmolar", "Smolar", "Umolar", asked[0] == 'S' ? "Dmolar" : "T" } // H and U of a thin gas follow T.
                .Where(output => output[0] != asked[0])
                .All(output => evidence.Difference(output, evidence.Original(output), evidence.Ours(output)) <= SameValue);
    }

    /// <summary>Whether we refuse the whole state and not just one property. The given one is always returned.</summary>
    public static bool DoWeRefuseState(TableEvidence evidence)
    {
        char given = SearchedProperty(evidence.Inputs).Name[0];
        return new[] { "Dmolar", "Hmolar", "Smolar" }
            .Where(output => output[0] != given)
            .All(output => evidence.Ours(output) is null);
    }

    /// <summary>
    /// Whether the original finds a gas or liquid where the fluid boils according to the equations and to us. Then it gives
    /// properties that a mixture of both phases does not have.
    /// </summary>
    public static bool IsUniformOnlyForOriginal(TableEvidence evidence)
    {
        const double SameQuality = 5e-3;
        return evidence.Original("Q") is not (>= 0 and <= 1)
            && evidence.Right("Q") is > 0 and < 1 and var quality
            && evidence.Difference("Q", quality, evidence.Ours("Q")) <= SameQuality;
    }

    /// <summary>Whether the original itself refuses the state that it has found, if it does not need to search for it.</summary>
    public static bool IsNoState(TableEvidence evidence) =>
        DirectInputs(evidence, evidence.Original) is not { } state || evidence.At(state).Original("Dmolar") is null;

    /// <summary>
    /// Whether neither library has the right state, if it is given in the variables of the table. The original finds something
    /// from other properties only because its search uses cells that it otherwise rejects.
    /// </summary>
    public static bool DoBothRefuseWithoutSearch(TableEvidence evidence) =>
        DirectInputs(evidence, evidence.Right) is { } right
        && evidence.At(right).Original("Dmolar") is null
        && evidence.At(right).Ours("Dmolar") is null;

    /// <summary>
    /// Whether the original has the right state up to the usual error of a table, although its search works differently. Then the
    /// grid is fine enough for this state, and nothing about the original excuses a wrong answer of ours, or none.
    /// </summary>
    public static bool HasOriginalRightState(TableEvidence evidence) =>
        IsRightUpTo(GridErrors.UsualError, evidence, evidence.Original);

    /// <summary>
    /// Whether the original has the right state and we have a clearly different one. Such an answer is always an error of ours. The
    /// pressure of a cold liquid is an exception: it cannot be known better if the equations have the given density there as well.
    /// </summary>
    public static bool IsOnlyOriginalRight(TableEvidence evidence)
    {
        const double SameValue = 1e-4;
        (string name, double wanted) = SearchedProperty(evidence.Inputs);
        return !evidence.Inputs.HasQuality && evidence.Inputs != Inputs.None
            && HasOriginalRightState(evidence)
            && !IsRightUpTo(GridErrors.UselessValue, evidence, evidence.Ours)
            && !(DirectInputs(evidence, evidence.Ours) is { } direct
                && evidence.Difference(name, wanted, evidence.At(direct).Right(name)) <= SameValue);
    }

    /// <summary>
    /// Whether our state is that of the equations in every property. The limit is far below the effect of a search that ends in a
    /// wrong place: a tenth of a column changes a property by about 1e-4.
    /// </summary>
    public static bool IsOurStateExact(TableEvidence evidence)
    {
        const double SameState = 1e-5;
        return IsRightUpTo(SameState, evidence, evidence.Ours);
    }

    /// <summary>Whether our state is that of the equations in every property, up to an error.</summary>
    public static bool IsOurStateRightUpTo(double largestError, TableEvidence evidence) =>
        IsRightUpTo(largestError, evidence, evidence.Ours);

    private static bool IsRightUpTo(double largestError, TableEvidence evidence, Func<string, double?> found) =>
        new[] { "T", "P", "Dmolar", "Hmolar", "Smolar" }.All(
            output => evidence.Difference(output, evidence.Right(output), found(output)) <= largestError);

    /// <summary>Whether the original is wrong by more than 1 % in the answer or in any property of the state.</summary>
    public static bool IsFarFromRight(TableEvidence evidence)
    {
        const double Far = 0.01;
        return new[] { evidence.Question.Output }.Concat(new[] { "T", "P", "Dmolar", "Hmolar", "Smolar" }).Any(output =>
            evidence.Right(output) is { } right
            && !(evidence.Difference(output, right, evidence.Original(output)) <= Far));
    }
}
