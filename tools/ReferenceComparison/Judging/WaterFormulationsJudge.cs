using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>
/// Compares the answers about the special models of water. Neither of them knows a state by its temperature and
/// density, which the general judge relies on. Here every difference is examined at the temperature and pressure of our
/// state.
/// </summary>
internal static class WaterFormulationsJudge
{
    /// <summary>A sum of up to 40 terms that partly cancel, or a quotient of such sums.</summary>
    private const double DirectEvaluation = 1e-10;

    /// <summary>In kg/mol, as both libraries use it for the industrial formulation.</summary>
    private const double MolarMass = 0.018015268;

    /// <summary>
    /// In K. The published equations for the temperature have errors up to 0.025 K. For enthalpy with entropy the error
    /// of the pressure comes on top.
    /// </summary>
    private const double ErrorOfTemperature = 0.05;

    /// <summary>In Pa. From here on, 07-B10.1 makes entropy and enthalpy of a mixture useless in the original.</summary>
    private const double StartOfUselessMixtures = 21.9e6;

    private static readonly Lazy<FluidUnderTest> s_water = new(() => FluidUnderTest.Load("Water"));

    private static readonly DefectRule s_singlePhaseTakenForMixture = new(
        "07-B7a", "Single phases beside saturation get wrong values from enthalpy and entropy",
        IsSinglePhaseTakenForMixture);

    private static readonly DefectRule[] s_defects =
    [
        new("07-B8", "The phase beside the saturation line is always liquid",
            e => e.Inputs.Are("T", "P") && e.Question.Output == "Phase" && IsBesideSaturation(e)),
        new("07-B8", "States out of range have a phase, although they have no other property",
            e => e.OnlyOriginalAnswers && e.Question.Output == "Phase" && e.Ask("Dmass") is null),
        new("07-B2", "Saturated water is refused at the lowest and at the critical temperature",
            e => e.OnlyWeAnswer && e.Inputs.Are("T", "Q") && e.Inputs.ValueOf("T") is 273.15 or 647.096),
        s_singlePhaseTakenForMixture,
        new("07-B7b", "A mixture at the triple point has no vapour",
            e => e.Inputs.HasEnthalpyAndEntropy && e.Ask("P") < 612 && e.AskUs("Q") >= 0),
        new("07-B7c", "States at the ends of the range are refused",
            e => e.Inputs.HasEnthalpyAndEntropy && e.OnlyWeAnswer),
        new("07-B6", "The calculated temperature leaves the range",
            e => e.Inputs.HasEnthalpyOrEntropy
                && (e.OnlyWeAnswer || e.Ask("T") is < 273.15 or > 1073.15 || e.AskUs("T") <= 273.2)),
        new("07-B10.1", "Entropy or enthalpy of a mixture is useless close to the critical pressure",
            e => e.Inputs.Has("P") && e.Inputs.HasEnthalpyOrEntropy && e.AskUs("Q") >= 0
                && e.Inputs.ValueOf("P") > StartOfUselessMixtures),
    ];

    public static Finding Examine(Case @case, ILibrary original, ILibrary ours)
    {
        Question question = @case.Question;
        Answer originalAnswer = original.Ask(question);
        Answer ourAnswer = ours.Ask(question);
        Finding Conclude(Verdict verdict, double severity = double.PositiveInfinity) =>
            new(@case, originalAnswer, ourAnswer, verdict, severity);

        if (ourAnswer.Kind == AnswerKind.Broken)
        {
            return Conclude(Verdict.BrokenAnswer);
        }

        if (!originalAnswer.IsValue && !ourAnswer.IsValue)
        {
            return Conclude(Verdict.BothRefuse, 0);
        }

        var evidence = new Evidence(
            s_water.Value, question, originalAnswer, ourAnswer, original, ours);
        double difference = originalAnswer.IsValue && ourAnswer.IsValue
            ? Math.Abs(originalAnswer.Value - ourAnswer.Value)
            : double.PositiveInfinity;
        if (difference <= RoundingError(evidence))
        {
            return Conclude(Verdict.SameValue, difference == 0 ? 0 : difference / RoundingError(evidence));
        }

        double severity = difference / AllowedDifference(evidence);
        if (severity <= 1)
        {
            return Conclude(Verdict.OriginalUnsteady, severity);
        }

        DefectRule? defect = s_defects.FirstOrDefault(known => known.Explains(evidence));
        bool isRight = question.Fluid == WaterFormulationsSuite.Industrial
            && (ourAnswer.IsValue ? IsRight(evidence, defect is not null) : IsRightToRefuse(evidence, defect));
        return (defect, isRight) switch
        {
            (not null, true) => Conclude(Verdict.KnownDefect, severity) with
            {
                Defect = defect,
                Note = "our value is right",
            },
            (null, true) when originalAnswer.IsValue && question.Output is not ("Phase" or "Q") && IsCloser(evidence) =>
                Conclude(Verdict.OriginalLessExact, severity),
            _ when IsUnsteadyMixture(evidence, difference) => Conclude(Verdict.OriginalUnsteady, severity),
            _ when AnswersAgreeAfterSmallShift(evidence) => Conclude(Verdict.LastDigitDecides, severity) with
            {
                // If the last digit decides whether there is an answer at all, this says nothing about our value.
                IsUnchecked = !originalAnswer.IsValue,
                Note = originalAnswer.IsValue ? "" : "our value was not checked, because the original refuses here",
            },
            _ => Conclude(
                !originalAnswer.IsValue ? Verdict.ExtraAnswer
                : !ourAnswer.IsValue ? Verdict.MissingAnswer
                : Verdict.DifferentValue,
                severity),
        };
    }

    private static bool IsSinglePhaseTakenForMixture(Evidence e) =>
        e.Inputs.HasEnthalpyAndEntropy && e.AskUs("Q") == -1 && e.Ask("Q") == -1 && e.Ask("Phase") == Phases.TwoPhase;

    /// <summary>
    /// The original returns the surface tension of a single phase that it takes for a mixture, and the phase of a state
    /// that does not exist.
    /// </summary>
    private static bool IsRightToRefuse(Evidence e, DefectRule? defect) => e.Question.Output switch
    {
        "surface_tension" => defect == s_singlePhaseTakenForMixture,
        "Phase" => defect is not null,
        _ => false,
    };

    /// <summary>
    /// Whether our state has the given properties at least as exactly as that of the original. Both report the enthalpy
    /// and entropy that belong to the temperature and pressure they found.
    /// </summary>
    private static bool IsCloser(Evidence e)
    {
        if (!e.Inputs.HasEnthalpyAndEntropy)
        {
            // The other inputs need no search, so no difference can come from it.
            return false;
        }

        double Error(Func<string, double?> ask) =>
            Math.Abs(ask("Hmolar") / MolarMass - e.Inputs.ValueOf("Hmass") ?? double.NaN)
            + (ask("T") * Math.Abs(ask("Smolar") / MolarMass - e.Inputs.ValueOf("Smass") ?? double.NaN) ?? double.NaN);
        const double Rounding = 1e-6;
        return Error(e.AskUs) <= Error(e.Ask) + Rounding;
    }

    /// <summary>
    /// Whether the original changes the entropy or enthalpy of a mixture just as much when the last digits of the inputs
    /// change. This happens where 07-B10.1 makes them useless.
    /// </summary>
    private static bool IsUnsteadyMixture(Evidence e, double difference)
    {
        if (!e.Inputs.Has("P") || e.Inputs.ValueOf("P") < StartOfUselessMixtures || !(e.Ask("Q") >= 0)
            || e.Question.Output is not ("Hmass" or "Hmolar" or "Smass" or "Smolar"))
        {
            return false;
        }

        double[] shifts = [-3e-15, 0, 3e-15];
        return (from first in shifts
                from second in shifts
                select e.AskAt(e.Inputs with
                {
                    Value1 = e.Inputs.Value1 * (1 + first),
                    Value2 = e.Inputs.Value2 * (1 + second),
                }))
            .Any(nudged => Math.Abs(nudged - e.Original.Value ?? 0) >= difference);
    }

    /// <summary>
    /// Whether one library gives the answer of the other one, or refuses like it, when the last digits of the inputs
    /// change. On the saturation line they decide between a single phase and a mixture with a quality of 0 or 1. At the
    /// critical pressure, the error of the density in the original moves this line much further than a last digit.
    /// </summary>
    private static bool AnswersAgreeAfterSmallShift(Evidence e)
    {
        double[] ShiftsOf(string name, double value)
        {
            double[] ofRounding = [-1e-13, -3e-15, 0, 3e-15, 1e-13];
            double error = name is "Hmass" or "Smass" ? ErrorOfDensitySearch(e.For(name)) / Math.Abs(value) : 0;
            double[] parts = error > 0 ? [-1, -0.3, -0.1, 0.1, 0.3, 1] : [];
            return [.. ofRounding, .. parts.Select(part => part * error)];
        }

        double allowed = AllowedDifference(e);
        bool Agree(Answer one, Answer other) => one.IsValue && other.IsValue
            ? Math.Abs(one.Value - other.Value) <= allowed
            : one.IsValue == other.IsValue;

        return (from first in ShiftsOf(e.Inputs.Name1, e.Inputs.Value1)
                from second in ShiftsOf(e.Inputs.Name2, e.Inputs.Value2)
                select e.Question.At(e.Inputs with
                {
                    Value1 = e.Inputs.Value1 * (1 + first),
                    Value2 = e.Inputs.Value2 * (1 + second),
                }))
            .Any(nudged => Agree(e.OurLibrary.Ask(nudged), e.Original) || Agree(e.OriginalLibrary.Ask(nudged), e.Ours));
    }

    private static bool IsBesideSaturation(Evidence e) =>
        e.AskAt(new Inputs("T", e.Inputs.ValueOf("T"), "Q", 0)) is not null
        && e.For("P").AskAt(new Inputs("T", e.Inputs.ValueOf("T"), "Q", 0)) is { } saturation
        && Math.Abs(e.Inputs.ValueOf("P") / saturation - 1) <= 3.4e-5;

    /// <summary>
    /// Whether the original confirms our answer. Our state is given to it as pressure with temperature or quality,
    /// which it calculates without a search. There it must return our value, and the properties that were asked for.
    /// </summary>
    private static bool IsRight(Evidence e, bool isInexactSearch) =>
        e.Ours.IsValue && FoundState.Of(e) is { } state && state.HasGivenInputs(isInexactSearch)
        && (state.HasOurValue() || state.HasOurValueCloser());

    /// <summary>The state that we found, described by properties from which the original calculates directly.</summary>
    private sealed record FoundState(Evidence Evidence, Inputs Inputs, double Temperature, double Pressure)
    {
        /// <summary>The original refuses higher and lower pressures.</summary>
        private const double LowestPressure = 611.213;
        private const double CriticalPressure = 22.064e6;
        private const double CriticalTemperature = 647.096;
        private const double CriticalDensity = 322;

        private bool IsMixture => Inputs.Has("Q");

        /// <summary>Null if we do not know the state ourselves.</summary>
        public static FoundState? Of(Evidence e)
        {
            if (e.AskUs("T") is not { } temperature || e.AskUs("P") is not { } pressure)
            {
                return null;
            }

            // The original refuses its own vapour pressures at 273.15 K, 611.21268 Pa, and at 647.096 K,
            // 22064000.0003 Pa. There it is asked at the next pressure that it accepts.
            Inputs state = e.AskUs("Q") is { } quality and >= 0
                ? new Inputs("P", Math.Clamp(pressure, LowestPressure, CriticalPressure), "Q", quality)
                : new Inputs("T", temperature, "P", Math.Max(pressure, LowestPressure));
            return new FoundState(e, state, temperature, pressure);
        }

        /// <summary>Whether the original calculates the same value for our state.</summary>
        public bool HasOurValue()
        {
            double right = Evidence.Question.Output switch
            {
                "Phase" when IsMixture => Phases.TwoPhase,

                // Beside the saturation line the original does not know the phase, but its density tells it.
                "Phase" when Pressure < CriticalPressure && Temperature < CriticalTemperature =>
                    Phases.NumberOf(ValueOf("Dmass") > CriticalDensity ? "liquid" : "gas"),
                var output => ValueOf(output) ?? double.NaN,
            };
            double errorOfPressure = Inputs.ValueOf("P") == Pressure ? 0 : 1e-6 * Math.Abs(right);
            return Math.Abs(right - Evidence.Ours.Value)
                <= AllowedDifference(EvidenceFor(Evidence.Question.Output)) + errorOfPressure;
        }

        /// <summary>
        /// Whether our value is nearly right and closer than that of the original. Both take the entropy that belongs to
        /// an enthalpy, and the reverse, at a temperature that has a small error. In the original this error is larger at
        /// the ends of the range, see 07-B6 and section 4 of docs/DIFFERENCES.md.
        /// </summary>
        public bool HasOurValueCloser()
        {
            double largestError = Evidence.Question.Output switch
            {
                "Hmass" => 200,
                "Hmolar" => 200 * MolarMass,
                "Smass" => 0.2,
                "Smolar" => 0.2 * MolarMass,
                _ => 0,
            };
            return Evidence.Original.IsValue
                && ValueOf(Evidence.Question.Output) is { } right
                && Math.Abs(Evidence.Ours.Value - right) is var ourError && ourError <= largestError
                && ourError < Math.Abs(Evidence.Original.Value - right);
        }

        /// <summary>Whether our state has the properties that were asked for, according to the original.</summary>
        /// <param name="isInexactSearch">Whether the errors of the published equations are allowed.</param>
        public bool HasGivenInputs(bool isInexactSearch)
        {
            // A mixture is found exactly.
            double errorOfTemperature = isInexactSearch && !IsMixture ? ErrorOfTemperature : 0;
            Inputs given = Evidence.Inputs;
            return Fits(given.Name1, given.Value1, errorOfTemperature)
                && Fits(given.Name2, given.Value2, errorOfTemperature);
        }

        private bool Fits(string name, double given, double errorOfTemperature)
        {
            const double SmallestErrorOfEnthalpy = 0.03;
            double errorOfEnthalpy = Math.Max(SmallestErrorOfEnthalpy, errorOfTemperature * ValueOf("Cpmass") ?? 0);
            double value = name == "T" ? Temperature : ValueOf(name) ?? double.NaN;
            return value == given || Math.Abs(value - given) <= name switch
            {
                "T" => 1e-9 * given,
                "Hmass" => errorOfEnthalpy + ErrorOfDensitySearch(EvidenceFor(name)),
                "Smass" => errorOfEnthalpy / Temperature + ErrorOfDensitySearch(EvidenceFor(name)),
                _ => 1e-6 * Math.Abs(given),
            };
        }

        private double? ValueOf(string output) => Evidence.For(output).AskAt(Inputs);

        private Evidence EvidenceFor(string output) => new Evidence(
            Evidence.Fluid, Evidence.Question.At(Inputs), Evidence.Original, Evidence.Ours,
            Evidence.OriginalLibrary, Evidence.OurLibrary).For(output);
    }

    private static double AllowedDifference(Evidence e) => RoundingError(e) + ErrorOfDensitySearch(e);

    /// <summary>The difference between two correct programs that add up the same terms in another order.</summary>
    private static double RoundingError(Evidence e)
    {
        double value = Math.Abs(e.Original.IsValue ? e.Original.Value : e.Ours.Value);
        double natural = e.Question.Output switch
        {
            "Hmass" or "Umass" => 1e5,
            "Smass" => 461.5,
            "Hmolar" or "Umolar" => 1.8e3,
            "Smolar" => 8.3,
            "surface_tension" => 1e-5,
            "Phase" => 0,
            "Q" => 1,
            _ => value,
        };
        double allowed = e.Question.Output == "Phase" ? 0 : DirectEvaluation * Math.Max(value, natural);
        return allowed + ErrorOfSurfaceTension(e, value);
    }

    /// <summary>
    /// The surface tension is nearly proportional to (Tc - T)^1.256. Close to the critical point it magnifies the
    /// rounding of the temperature.
    /// </summary>
    private static double ErrorOfSurfaceTension(Evidence e, double value)
    {
        const double Critical = 647.096;
        const double RoundingOfTemperature = 1e-12;
        return e.Question.Output == "surface_tension" && e.AskUs("T") is { } temperature and < Critical
            ? 1.256 * value * RoundingOfTemperature * temperature / (Critical - temperature)
            : 0;
    }

    /// <summary>
    /// The error of the original around the critical point. Its search for the density stops when the pressure divided
    /// by rho² is right to 1e-14. So the density belongs to a pressure with a relative error of 1e-14·rho², with rho in
    /// kg/m³.
    /// </summary>
    private static double ErrorOfDensitySearch(Evidence e)
    {
        if (e.Ask("T") is not { } temperature || e.Ask("P") is not { } pressure
            || temperature is < 623.15 or > 863.15 || pressure < 16.529e6 || e.Question.Output == "Phase")
        {
            return 0;
        }

        double quality = e.Ask("Q") ?? -1;
        if (quality < 0)
        {
            return ErrorAt(new Inputs("T", temperature, "P", pressure), e.Question.Output, e.Ask("Dmass") > 322);
        }

        var liquid = new Inputs("P", pressure, "Q", 0);
        var vapour = new Inputs("P", pressure, "Q", 1);

        // The quality is calculated from the enthalpy or entropy of the two phases.
        if (e.Question.Output == "Q")
        {
            string? given = new[] { "Hmass", "Smass" }.FirstOrDefault(e.Inputs.Has);
            return given is null ? 0
                : ErrorOfMixture(given) / (e.For(given).AskAt(vapour) - e.For(given).AskAt(liquid)) ?? 0;
        }

        return ErrorOfMixture(e.Question.Output);

        // The errors of the phases add up to that of the mixture.
        double ErrorOfMixture(string output) => ErrorAt(liquid, output, true) + ErrorAt(vapour, output, false);

        // Our library is asked, because the values of the original are not steady enough for such a small step.
        double ErrorAt(Inputs state, string output, bool isLiquid)
        {
            const double Margin = 3;
            double density = e.For("Dmass").AskAt(state) ?? 0;
            double step = Margin * 1e-14 * density * density;
            var beside = new Inputs("T", temperature, "P", pressure * (isLiquid ? 1 + step : 1 - step));
            return Math.Abs(e.For(output).AskUsAt(beside) - e.For(output).AskUsAt(state) ?? 0);
        }
    }
}
