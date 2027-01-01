using System.Collections.Concurrent;
using CoolPropSharp;
using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>
/// Compares the answers about cubic equations. The general judge comes first. What it cannot explain may be one of the known
/// defects of the original that only its cubic equations have.
/// </summary>
internal static class CubicJudge
{
    /// <summary>The judge needs the limits of the fluid in the cubic equation, which differ from those of the suite.</summary>
    private static readonly ConcurrentDictionary<string, FluidUnderTest> s_fluids = [];

    public static Finding Examine(Case @case, ILibrary original, ILibrary ours)
    {
        FluidUnderTest fluid = s_fluids.GetOrAdd(@case.Question.Fluid, FluidUnderTest.Load);
        Finding finding = new Judge(fluid, original, ours, new Tolerances(fluid)).Examine(@case);
        if (!finding.IsFailure)
        {
            return finding;
        }

        KnownDefect? defect = IsCompressedLiquidCalledLiquid(finding, original) ? s_wrongLabel
            : HasNegativeHeatCapacity(finding, original, ours) ? s_negativeHeatCapacity
            : IsNegativePressure(finding) ? s_negativePressure
            : IsHeatCapacityOfBoilingFluid(finding, original, fluid) ? s_uniformHeatCapacity
            : IsNotFound(finding, original, ours, fluid) ? NotFoundFrom(finding.Case.Question.Inputs)
            : IsUniformAlthoughBoiling(finding, original) ? s_uniformAlthoughBoiling
            : IsTooHot(finding, original, fluid) ? s_tooHot
            : IsRootLost(finding, original, ours, fluid) ? s_lostRoot
            : null;
        if (defect is not null)
        {
            return finding.ExplainedBy(
                defect, finding.Ours.IsValue ? "our value is right" : "we refuse, which is right");
        }

        return CubicRounding.Explains(finding, original, ours, fluid)
            ? finding with { Verdict = Verdict.LastDigitDecides }
            : finding;
    }

    private static readonly KnownDefect s_wrongLabel = new(
        "09-2.9a", "Temperature and density call a liquid above the critical pressure by another name");

    private static readonly KnownDefect s_negativeHeatCapacity = new(
        "09-2.9b", "The search ends at a temperature with a negative heat capacity, although there is another one");

    private static readonly KnownDefect s_negativePressure = new(
        "09-2.9c", "A negative pressure is accepted together with a density, but not with a temperature");

    private static readonly KnownDefect s_notFoundFromDensity = new(
        "09-2.9d", "Density with h, s or u leads to no state below the critical temperature");

    private static readonly KnownDefect s_notFoundFromPressure = new(
        "09-2.9g", "The search for a liquid from pressure and h, s or u stops where three densities have this pressure");

    private static KnownDefect NotFoundFrom(Inputs inputs) =>
        inputs.Has("P") ? s_notFoundFromPressure : s_notFoundFromDensity;

    /// <summary>
    /// The original refuses, although it confirms our state: at our temperature and the given density or pressure it has the
    /// given energy and also our answer.
    /// </summary>
    private static bool IsNotFound(Finding finding, ILibrary original, ILibrary ours, FluidUnderTest fluid)
    {
        const double SameValue = 1e-8;
        Question question = finding.Case.Question;
        Inputs inputs = question.Inputs;
        if (!inputs.HasEnergy || finding.Original.IsValue || !finding.Ours.IsValue
            || new[] { "Dmolar", "Dmass", "P" }.FirstOrDefault(inputs.Has) is not { } given
            || ours.Ask(question.For("T")).ValueOrNull is not { } temperature)
        {
            return false;
        }

        string energy = inputs.Name1 == given ? inputs.Name2 : inputs.Name1;
        Question sameState = question.At(new Inputs("T", temperature, given, inputs.ValueOf(given)));
        if (!IsClose(energy, original.Ask(sameState.For(energy)), inputs.ValueOf(energy)))
        {
            return false;
        }

        // The name of the phase is only reliable when the original is asked with temperature and pressure.
        return IsClose(question.Output, original.Ask(sameState), finding.Ours.Value)
            || (question.Output == "Phase" && original.Ask(sameState.For("P")).ValueOrNull is { } pressure
                && original.Ask(question.At(new Inputs("T", temperature, "P", pressure))).ValueOrNull
                    == finding.Ours.Value);

        // The pressure of a cold liquid is practically zero, so a relative error has no meaning there.
        bool IsClose(string output, Answer answer, double expected)
        {
            double naturalSize = output == "P"
                ? fluid.CriticalPressure
                : new Tolerances(fluid).For(question.For(output)).NaturalSize;
            return answer.IsValue && new Tolerance(SameValue, naturalSize).Severity(expected, answer.Value) <= 1;
        }
    }

    private static readonly KnownDefect s_uniformAlthoughBoiling = new(
        "09-2.9e", "A fluid that was declared to boil gets the properties of a uniform fluid");

    /// <summary>
    /// Whether the original gives a single phase although the phase was imposed as two-phase, and we give the state that the
    /// original finds without an imposed phase, or refuse because that state is a single phase.
    /// </summary>
    private static bool IsUniformAlthoughBoiling(Finding finding, ILibrary original)
    {
        const double SameValue = 1e-9;
        Question question = finding.Case.Question;
        Inputs inputs = question.Inputs;
        if (inputs is not { ImposedPhase: "twophase", HasDensity: true } || !inputs.Has("T")
            || original.Ask(question.For("Q")).ValueOrNull is >= 0 and <= 1)
        {
            return false;
        }

        Question free = question.At(inputs with { ImposedPhase = null });
        if (original.Ask(free.For("Q")).ValueOrNull is not { } quality)
        {
            return false;
        }

        bool boils = quality is >= 0 and <= 1;
        double? right = original.Ask(free).ValueOrNull;
        return boils
            ? Math.Abs(finding.Ours.ValueOrNull - right ?? double.NaN) <= SameValue * Math.Abs(right!.Value)
            : !finding.Ours.IsValue;
    }

    private static readonly KnownDefect s_tooHot = new(
        "09-2.9f", "Pressure and density lead to a state above the highest temperature, although one exists below it");

    /// <summary>
    /// At very high temperatures the pressure of a cubic equation falls when the fluid is heated, so two temperatures can have
    /// the same pressure and density. Ours must be the one that the question was made from.
    /// </summary>
    private static bool IsTooHot(Finding finding, ILibrary original, FluidUnderTest fluid)
    {
        const double SameValue = 1e-6;
        Question question = finding.Case.Question;
        return question.Inputs is { HasDensity: true } && question.Inputs.Has("P")
            && original.Ask(question.For("T")).ValueOrNull > fluid.MaximumTemperature
            && Math.Abs(finding.Ours.ValueOrNull / finding.Case.KnownValue - 1 ?? double.NaN) <= SameValue;
    }

    private static readonly KnownDefect s_lostRoot = new(
        "09-2.7b", "No density is found where the attraction between the molecules vanishes");

    /// <summary>
    /// Whether the original finds no density for a temperature and a pressure, although it calculates this pressure and our
    /// answer from our density.
    /// </summary>
    private static bool IsRootLost(Finding finding, ILibrary original, ILibrary ours, FluidUnderTest fluid)
    {
        const double Rounding = 1e-12;
        Question question = finding.Case.Question;
        Inputs inputs = question.Inputs;
        if (!inputs.Are("T", "P") || finding.Original.IsValue || !finding.Ours.IsValue
            || !finding.Original.Message.Contains("physical density root", StringComparison.Ordinal)
            || ours.Ask(question.For("Dmolar")).ValueOrNull is not { } density)
        {
            return false;
        }

        Question ourState = question.At(new Inputs("T", inputs.ValueOf("T"), "Dmolar", density));
        double? pressure = original.Ask(ourState.For("P")).ValueOrNull;
        return Math.Abs(pressure / inputs.ValueOf("P") - 1 ?? double.NaN) <= Rounding
            && new Confirmation(fluid, original, ours, new Tolerances(fluid)).ByOriginal(question, finding.Ours.Value);
    }

    private static readonly KnownDefect s_uniformHeatCapacity = new(
        "05-B10", "Properties of a uniform fluid are given for a mixture of liquid and vapour");

    /// <summary>
    /// Whether we return the heat capacity of liquid and vapour together, right next to the critical point. The usual judge
    /// takes a derivative there with steps that go beyond the critical temperature. This one stays where the fluid still boils
    /// according to the original. Much smaller steps are no use, because its energies scatter in the eleventh digit.
    /// </summary>
    private static bool IsHeatCapacityOfBoilingFluid(Finding finding, ILibrary original, FluidUnderTest fluid)
    {
        const double RightNextTo = 1e-4;
        const double LargestError = 2e-3;
        const double SmallestShare = 0.05; // of the distance to the critical temperature
        Question question = finding.Case.Question;
        double? temperature = original.Ask(question.For("T")).ValueOrNull;
        double? density = original.Ask(question.For("Dmolar")).ValueOrNull;
        double distance = fluid.CriticalTemperature - temperature ?? double.NaN;
        if (question.Output is not ("Cvmolar" or "Cvmass")
            || original.Ask(question.For("Q")).ValueOrNull is not (> 0 and < 1)
            || !(distance > 0 && distance < RightNextTo * fluid.CriticalTemperature))
        {
            return false;
        }

        string energy = question.Output == "Cvmolar" ? "Umolar" : "Umass";
        Question At(double t) => question.At(new Inputs("T", t, "Dmolar", density!.Value));
        double? EnergyAt(double t) => original.Ask(At(t).For(energy)).ValueOrNull;
        bool BoilsAt(double t) => original.Ask(At(t).For("Q")).ValueOrNull is > 0 and < 1;

        // Unless the fluid has the critical density, it stops boiling before the critical temperature.
        double step = 0.8 * distance;
        while (!BoilsAt(temperature!.Value + step))
        {
            step /= 2;
            if (step < SmallestShare * distance)
            {
                return false;
            }
        }

        double? expected = (EnergyAt(temperature.Value + step) - EnergyAt(temperature.Value - step)) / (2 * step);
        return Math.Abs(finding.Ours.ValueOrNull / expected - 1 ?? double.NaN) <= LargestError;
    }

    /// <summary>
    /// The pressure of a cold liquid, calculated from its density, can be slightly negative by rounding. The original then
    /// accepts it as an input, although no stable fluid has a negative pressure.
    /// </summary>
    private static bool IsNegativePressure(Finding finding)
    {
        Inputs inputs = finding.Case.Question.Inputs;
        return inputs.Has("P") && inputs.ValueOf("P") <= 0 && !finding.Ours.IsValue;
    }

    /// <summary>
    /// Whether the original returns a state with a negative heat capacity, which no fluid can have. The heat capacity of the
    /// ideal gas is often a polynomial that has no meaning at high temperatures. Our answer must be the state that the
    /// question was made from. If that is itself an impossible state, we may refuse, or return another one that has the asked
    /// properties and a positive heat capacity in the original. We may also refuse if the original shows that no possible state
    /// has the enthalpy or energy.
    /// </summary>
    private static bool HasNegativeHeatCapacity(Finding finding, ILibrary original, ILibrary ours)
    {
        const double SameValue = 1e-6;
        Question question = finding.Case.Question;
        if (!question.Inputs.Has("P") || !(original.Ask(question.For("Cvmolar")).ValueOrNull < 0))
        {
            return false;
        }

        bool IsKnown(Answer answer) =>
            Math.Abs(answer.ValueOrNull / finding.Case.KnownValue - 1 ?? double.NaN) <= SameValue;
        return IsKnown(finding.Ours)
            || (IsKnown(finding.Original) && (!finding.Ours.IsValue || IsOurStatePossible()))
            || (!finding.Ours.IsValue && NoPossibleStateHasIt());

        // Up to the temperature at which the heat capacity becomes negative, the property rises with temperature. So it is
        // missing below that temperature if it is still too small there.
        bool NoPossibleStateHasIt()
        {
            const int Steps = 60;
            double pressure = question.Inputs.ValueOf("P");
            string other = question.Inputs.Name1 == "P" ? question.Inputs.Name2 : question.Inputs.Name1;
            Question At(double temperature) => question.At(new Inputs("T", temperature, "P", pressure));
            double possible = original.Ask(question.For("T_critical")).ValueOrNull ?? double.NaN;
            double impossible = original.Ask(question.For("T")).ValueOrNull ?? double.NaN;
            if (!(possible < impossible) || !(original.Ask(At(possible).For("Cvmolar")).ValueOrNull > 0))
            {
                return false;
            }

            for (int i = 0; i < Steps; i++)
            {
                double middle = (possible + impossible) / 2;
                bool isPossible = original.Ask(At(middle).For("Cvmolar")).ValueOrNull > 0;
                (possible, impossible) = isPossible ? (middle, impossible) : (possible, middle);
            }

            return original.Ask(At(possible).For(other)).ValueOrNull < question.Inputs.ValueOf(other);
        }

        bool IsOurStatePossible()
        {
            double pressure = question.Inputs.ValueOf("P");
            string other = question.Inputs.Name1 == "P" ? question.Inputs.Name2 : question.Inputs.Name1;
            if (ours.Ask(question.For("T")).ValueOrNull is not { } temperature)
            {
                return false;
            }

            Question atOurState = question.At(new Inputs("T", temperature, "P", pressure));
            double? value = original.Ask(atOurState.For(other)).ValueOrNull;
            return Math.Abs(value / question.Inputs.ValueOf(other) - 1 ?? double.NaN) <= SameValue
                && original.Ask(atOurState.For("Cvmolar")).ValueOrNull > 0;
        }
    }

    /// <summary>
    /// Whether the original itself gives our name to the same state when it is asked with temperature and pressure.
    /// </summary>
    private static bool IsCompressedLiquidCalledLiquid(Finding finding, ILibrary original)
    {
        Question question = finding.Case.Question;
        Inputs inputs = question.Inputs;
        if (question.Output != "Phase" || inputs.ImposedPhase is not null
            || !inputs.Has("T") || !(inputs.Has("Dmolar") || inputs.Has("Dmass"))
            || finding.Original.ValueOrNull != (double)Phase.Liquid
            || finding.Ours.ValueOrNull != (double)Phase.SupercriticalLiquid)
        {
            return false;
        }

        double? pressure = original.Ask(question.For("P")).ValueOrNull;
        return pressure is { } p
            && original.Ask(question.At(new Inputs("T", inputs.ValueOf("T"), "P", p))).ValueOrNull
                == (double)Phase.SupercriticalLiquid;
    }
}
