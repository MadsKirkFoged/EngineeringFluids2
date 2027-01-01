using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>Compares the answers about humid air, whose states and errors have nothing in common with pure fluids.</summary>
/// <remarks>
/// A state that was searched is also checked without the original: it must have the property that was asked for. A
/// difference is only accepted with evidence that the original is wrong, or that both answers are solutions.
/// </remarks>
internal sealed class HumidAirJudge
{
    /// <summary>How well a state has to reproduce the property from which it was found.</summary>
    private const double LargestError = 1e-8;

    private static readonly Lazy<FluidUnderTest> s_air = new(() => FluidCatalog.Load(FluidCatalog.HumidAir));

    private readonly Case _case;
    private readonly Question _question;
    private readonly Evidence _evidence;
    private readonly HumidAirTolerance _tolerance;

    private HumidAirJudge(Case @case, ILibrary original, ILibrary ours)
    {
        (_case, _question) = (@case, @case.Question);
        _evidence = new Evidence(s_air.Value, _question, original.Ask(_question), ours.Ask(_question), original, ours);
        _tolerance = new HumidAirTolerance(original, ours);
    }

    private Answer Original => _evidence.Original;

    private Answer Ours => _evidence.Ours;

    public static Finding Examine(Case @case, ILibrary original, ILibrary ours)
    {
        var judge = new HumidAirJudge(@case, original, ours);
        Inputs inputs = @case.Question.Inputs;
        bool isSearch = inputs.Name1 != "T" || inputs.Name2 is not ("R" or "W" or "psi_w" or "P_w");
        bool isUnknown = @case.Question.Output == UnknownOf(inputs);
        bool areAllRefused = !judge.Original.IsValue && !judge.Ours.IsValue;

        // Every search has a solution, so we may not refuse it even if the original does. Only the very same message
        // is accepted: then the original is compared with itself.
        return judge.Ours.Kind == AnswerKind.Broken ? judge.Conclude(Verdict.BrokenAnswer, double.PositiveInfinity)
            : areAllRefused && (!isSearch || judge.Original == judge.Ours) ? judge.Conclude(Verdict.BothRefuse)
            : judge.Original == judge.Ours ? judge.Conclude(Verdict.SameValue)
            : !isSearch ? judge.ExamineProperty()
            : isUnknown ? judge.ExamineSearch()
            : judge.ExaminePropertyOfFoundState();
    }

    /// <summary>What a search has to find: the humidity if the temperature is known, otherwise the temperature.</summary>
    private static string UnknownOf(Inputs inputs) => inputs.Name1 == "T" ? "W" : "T";

    /// <summary>
    /// Judges a property of a state that has to be searched. First the search is judged, then the property of the state
    /// that was found.
    /// </summary>
    private Finding ExaminePropertyOfFoundState()
    {
        Question search = _question.For(UnknownOf(_question.Inputs));
        Finding ofSearch = Examine(new Case(_case.Topic, search), _evidence.OriginalLibrary, _evidence.OurLibrary);
        if (!ofSearch.Ours.IsValue)
        {
            return Fail(double.PositiveInfinity, "there is a solution");
        }

        const double Rounding = 1e-11;
        Question direct = StateAt(ofSearch.Ours.Value).For(_question.Output);
        Finding ofProperty = Examine(new Case(_case.Topic, direct), _evidence.OriginalLibrary, _evidence.OurLibrary);
        bool isSameState = Ours.IsValue && ofProperty.Ours.IsValue
            ? HumidAirTolerance.Difference(_question.Output, Ours.Value, ofProperty.Ours.Value) <= Rounding
            : Ours.IsValue == ofProperty.Ours.IsValue;
        if (!isSameState)
        {
            return Fail(double.PositiveInfinity, $"at the state that was found it is {ofProperty.Ours}");
        }

        // The answer is right if both steps are. Of two explanations, that of the search comes first.
        Finding decisive = ofSearch.IsFailure || (!ofSearch.IsAgreement && !ofProperty.IsFailure) ? ofSearch : ofProperty;
        return decisive with { Case = _case, Original = Original, Ours = Ours };
    }

    /// <summary>Judges a property of a given temperature and humidity.</summary>
    private Finding ExamineProperty()
    {
        double severity = Original.IsValue && Ours.IsValue
            ? HumidAirTolerance.Difference(_question.Output, Ours.Value, Original.Value)
                / _tolerance.For(_question, Ours.Value)
            : double.PositiveInfinity;
        if (severity <= 1)
        {
            return Conclude(Verdict.SameValue, severity);
        }

        if (HumidAirDefects.OfProperties.FirstOrDefault(known => known.Explains(_evidence)) is not { } defect)
        {
            if (OriginalAgreesBesideLimit())
            {
                return Conclude(Verdict.LastDigitDecides, severity) with
                {
                    Note = "a rounding error of the original exceeds the limit of dry or saturated air",
                };
            }

            return Fail(severity, "");
        }

        return !Ours.IsValue ? Excuse(defect, "we refuse, which is right")
            : HumidAirDefects.IsProvenByDefinition(_evidence) ? Excuse(defect, "our value is right")
            : Excuse(defect, "our value was not checked, because the right one is not known here") with
            {
                IsUnchecked = true,
            };
    }

    /// <summary>
    /// Whether both libraries agree about air that contains a very little less or more water. The original refuses its
    /// own result when it is just above a relative humidity of 1, or just below a mole fraction of 0. The amount of
    /// water in saturated air contains the error of its enhancement factor.
    /// </summary>
    private bool OriginalAgreesBesideLimit()
    {
        const double ChangeOfDryAir = 1e-15;
        if (Original.IsValue || !Ours.IsValue)
        {
            return false;
        }

        Inputs given = _question.Inputs;
        if (given.Value2 == 0 && _question.Output is ("W" or "psi_w" or "P_w" or "R"))
        {
            return Ours.Value == 0;
        }

        double tolerance = _tolerance.For(_question, Ours.Value);
        double[] changesOfSaturatedAir = [1e-9, 1e-8, 1e-7, 1e-6];
        return changesOfSaturatedAir
            .Select(change => given.Value2 * (1 - change))
            .Append(given.Value2 + ChangeOfDryAir)
            .Select(value => given with { Value2 = value })
            .Any(beside => _evidence.AskAt(beside) is { } original && _evidence.AskUsAt(beside) is { } ours
                && HumidAirTolerance.Difference(_question.Output, ours, original) <= tolerance);
    }

    /// <summary>Judges a temperature or humidity ratio that was found from another property.</summary>
    private Finding ExamineSearch()
    {
        if (!Ours.IsValue)
        {
            return Fail(double.PositiveInfinity, "there is a solution");
        }

        // Without the original: the state must have the property that was asked for.
        double given = _question.Inputs.Value2;
        Question back = BackFrom(Ours.Value);
        if (!(ErrorAt(back) <= LargestError))
        {
            return Fail(double.PositiveInfinity, $"our state has {back.Output} = {_evidence.OurLibrary.Ask(back)}");
        }

        if (!Original.IsValue)
        {
            return Excuse(
                OriginalHumidAir.IsEndless(Original) ? HumidAirDefects.EndlessSearch : HumidAirDefects.StateNotFound,
                "our state has the given properties");
        }

        double allowed = _question.Output == "T" ? 1e-6 : 1e-9 + 1e-6 * Ours.Value;
        double severity = Math.Abs(Ours.Value - Original.Value) / allowed;
        if (severity <= 1)
        {
            return Conclude(Verdict.SameValue, severity);
        }

        Finding LastDigitDecides(string note) => Conclude(Verdict.LastDigitDecides, severity) with { Note = note };

        // Does the other state have the property? Our library is asked, because its properties are compared as well.
        double inexact = _tolerance.For(back, given) + LargestError;
        if (!(ErrorAt(BackFrom(Original.Value)) <= inexact))
        {
            return Excuse(HumidAirDefects.InexactSearch, "our state has the given properties");
        }

        if (IsSameUpTo(inexact))
        {
            return LastDigitDecides("the property hardly changes between the two states");
        }

        // From here on there are two solutions. The original must have a bad reason for its choice.
        if (HumidAirDefects.OtherSolutions.FirstOrDefault(known => known.Explains(_evidence)) is { } defect)
        {
            return Excuse(defect, "our state has the given properties");
        }

        if (IsOneWithIceAndOneWithLiquid())
        {
            return LastDigitDecides("there are two solutions, one with ice and one with liquid water");
        }

        return OriginalFindsOursNearby(inexact)
            ? LastDigitDecides("there are two solutions, and the original returns either of them")
            : Fail(severity, "there are two solutions");
    }

    /// <summary>
    /// Whether the property stays the same all the way from our answer to that of the original. Between two separate
    /// solutions it does not.
    /// </summary>
    private bool IsSameUpTo(double allowed) => new[] { 0.25, 0.5, 0.75 }
        .Select(part => Ours.Value + part * (Original.Value - Ours.Value))
        .All(between => ErrorAt(BackFrom(between)) <= allowed);

    /// <summary>
    /// Whether the two temperatures lie on both sides of the point where ice melts, and close to it. Saturated air
    /// contains suddenly less water there, by 8e-4 of its value at 0.9 MPa, so that a value in this gap occurs twice.
    /// </summary>
    private bool IsOneWithIceAndOneWithLiquid()
    {
        const double IceMelts = 273.16;
        const double Closest = 0.02;
        double[] distances = [Original.Value - IceMelts, Ours.Value - IceMelts];
        return _question.Output == "T"
            && distances.All(distance => Math.Abs(distance) <= Closest)
            && distances.Min() <= 0 && distances.Max() > 0;
    }

    /// <summary>
    /// Whether the original returns our solution when the given property changes less than the original itself rounds
    /// it. For saturated air one solution is the end of the range where it searches, and a rounding error there decides
    /// whether it continues to the other one.
    /// </summary>
    private bool OriginalFindsOursNearby(double allowed)
    {
        // The small change also moves each solution a little, but not to the other one.
        const double SameSolution = 0.1;
        double separation = Math.Abs(Original.Value - Ours.Value);

        // The original takes heat capacities from finite differences, with rounding errors of about this size.
        const double RoundingOfDifferences = 1e-7;
        double largest = Math.Max(allowed, RoundingOfDifferences);
        double[] parts = [-1, -0.3, -0.1, -0.03, -0.01, 0.01, 0.03, 0.1, 0.3, 1];
        Inputs given = _question.Inputs;
        return parts
            .Select(part => _evidence.AskAt(given with { Value2 = given.Value2 * (1 + part * largest) }))
            .Any(answer => Math.Abs(answer - Ours.Value ?? separation) <= SameSolution * separation);
    }

    /// <summary>Asks for the property that was given, at a state that was found.</summary>
    private Question BackFrom(double found) => StateAt(found).For(_question.Inputs.Name2);

    /// <summary>Asks with the temperature and the water content of a state that was found.</summary>
    private Question StateAt(double found)
    {
        Inputs given = _question.Inputs;
        return _question.At(UnknownOf(given) == "T"
            ? given with { Name1 = "T", Value1 = found, Name2 = given.Name1, Value2 = given.Value1 }
            : given with { Name2 = "W", Value2 = found });
    }

    private double? ErrorAt(Question back) => _evidence.OurLibrary.Ask(back) is { IsValue: true } answer
        ? HumidAirTolerance.Difference(back.Output, answer.Value, _question.Inputs.Value2)
        : null;

    private Finding Conclude(Verdict verdict, double severity = 0) => new(_case, Original, Ours, verdict, severity);

    private Finding Excuse(KnownDefect defect, string note) =>
        Conclude(Verdict.KnownDefect) with { Defect = defect, Note = note };

    private Finding Fail(double severity, string note)
    {
        Verdict verdict = !Original.IsValue && !Ours.IsValue ? Verdict.DifferentValue
            : !Original.IsValue ? Verdict.ExtraAnswer
            : !Ours.IsValue ? Verdict.MissingAnswer
            : Verdict.DifferentValue;
        return Conclude(verdict, severity) with { Note = note };
    }
}
