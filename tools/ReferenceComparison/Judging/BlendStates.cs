using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Boiling blends at a given temperature. The original finds them with equal Gibbs energies of liquid and vapour, but
/// defines bubble and dew pressure by fitted curves when pressure and quality are given. The two disagree.
/// </summary>
/// <remarks>
/// The right state is found here from the original's own answers for pressure and quality: the pressure is searched at
/// which both the temperature and the second input fit.
/// </remarks>
internal static class BlendStates
{
    private const int Bisections = 60;

    /// <summary>Whether liquid and vapour exist together according to the curves for bubble and dew pressure.</summary>
    public static bool IsBoiling(Evidence evidence)
    {
        (double temperature, string name, double value) = Given(evidence);
        double? ValueAt(double quality) => AskSaturated(evidence.For(name), temperature, quality);
        return (value - ValueAt(0)) * (value - ValueAt(1)) <= 0;
    }

    /// <summary>
    /// The same temperature and density with an imposed phase, which keeps the original from asking its saturation
    /// curve.
    /// </summary>
    public static Inputs SinglePhaseOf(Evidence evidence)
    {
        (double temperature, string name, double value) = Given(evidence);
        double? density = evidence.Ask("Dmolar");
        return new Inputs(
            "T", temperature, name, value, density > evidence.Fluid.CriticalMolarDensity ? "liquid" : "gas");
    }

    /// <summary>
    /// Describes the state in a way that the original calculates correctly. Null when it boils and the original has no
    /// answer for pressure and quality, which happens close to the critical point.
    /// </summary>
    public static Inputs? Describe(Evidence evidence)
    {
        return IsBoiling(evidence) ? FindState(evidence)
            : evidence.Ask("Phase") is Phases.TwoPhase ? SinglePhaseOf(evidence)
            : evidence.Inputs;
    }

    /// <summary>
    /// The value of the original at the right pressure and quality, or null where it has none. Below the pressure of
    /// the triple point it refuses pressure with quality.
    /// </summary>
    public static double? RightValue(Evidence evidence)
    {
        string output = evidence.Question.Output;
        return FindState(evidence) is not { } state ? null
            : output is "Q" or "Qmass" ? state.ValueOf("Q")
            : MixtureProperties.NeedUniformFluid(output) ? MixtureProperties.RightValue(
                evidence with { Question = evidence.Question.At(state) })
            : evidence.AskAt(state);
    }

    /// <summary>
    /// The value of the original for the pressure of a saturated phase instead of its temperature. Null where another
    /// state has the same pressure, which happens where the bubble pressure passes its maximum.
    /// </summary>
    public static double? ValueAtSamePressure(Evidence evidence)
    {
        const double SameTemperature = 1e-9;
        if (evidence.Ask("P") is not { } pressure)
        {
            return null;
        }

        Inputs given = evidence.Inputs;
        var inputs = new Inputs("P", pressure, "Q", given.Quality);
        double? temperature = evidence.For("T").AskAt(inputs);
        return Math.Abs(temperature / given.ValueOf("T") - 1 ?? 1) <= SameTemperature
            ? evidence.AskAt(inputs)
            : null;
    }

    /// <summary>
    /// The bubble or dew pressure at a temperature, for the quality that was given. Null beyond the end of the curve.
    /// </summary>
    public static double? PressureOfSaturation(Evidence evidence, double temperature) =>
        evidence.For("P").AskAt(new Inputs("T", temperature, "Q", evidence.Inputs.Quality));

    /// <summary>
    /// Whether no blend boils at the given pressure and quality. The curves for bubble and dew pressure end at the
    /// critical point. Only the bubble curve of some blends goes a little higher before its end.
    /// </summary>
    public static bool IsAboveHighestPressure(Evidence evidence)
    {
        const int Steps = 200;
        const double LastPart = 0.01;
        double pressure = evidence.Inputs.ValueOf("P");
        double quality = evidence.Inputs.Quality;
        double critical = evidence.Fluid.CriticalTemperature;

        double? BubblePressure(int step) => evidence.For("P").AskAt(
            new Inputs("T", critical * (1 - LastPart * step / Steps), "Q", 0));

        return pressure > evidence.Fluid.CriticalPressure
            && (quality > 0 || !Enumerable.Range(0, Steps).Any(step => BubblePressure(step) >= pressure));
    }

    /// <summary>
    /// A property of the saturated liquid or vapour. At some temperatures close to the critical point the original
    /// fails, but at most of those right beside them it does not.
    /// </summary>
    private static double? AskSaturated(Evidence evidence, double temperature, double quality)
    {
        double[] shifts = [0, 1e-9, -1e-9, 1e-8, -1e-8, 1e-7, -1e-7, 1e-6, -1e-6, 1e-5, -1e-5];
        return shifts
            .Select(shift => evidence.AskAt(new Inputs("T", temperature * (1 + shift), "Q", quality)))
            .FirstOrDefault(value => value is not null);
    }

    private static (double Temperature, string Name, double Value) Given(Evidence evidence)
    {
        Inputs given = evidence.Inputs;
        string name = given.Name1 == "T" ? given.Name2 : given.Name1;
        return (given.ValueOf("T"), name, given.ValueOf(name));
    }

    /// <summary>Returns the pressure and quality of the state, or null when it is a single phase.</summary>
    private static Inputs? FindState(Evidence evidence)
    {
        (double temperature, string name, double value) = Given(evidence);

        double? PressureAt(double quality) => AskSaturated(evidence.For("P"), temperature, quality);
        if (PressureAt(1) is not { } dew || PressureAt(0) is not { } bubble)
        {
            return null;
        }

        // A line of constant temperature through the dome, from dew at 0 to bubble at 1. The curves for dew and bubble
        // of SES36 are the same. Then only the quality changes along the line.
        Inputs? StateOnLine(double position) => dew == bubble
            ? new Inputs("P", dew, "Q", 1 - position)
            : StateAt(evidence, temperature, dew + position * (bubble - dew));

        // How far the second property is from its value.
        double? Difference(double position) => StateOnLine(position) is { } state
            ? evidence.For(name).AskAt(state) - value
            : null;

        if (Difference(0) is not { } atDew || Difference(1) is not { } atBubble || atDew * atBubble > 0)
        {
            return null;
        }

        (double low, double high) = (0, 1);
        for (int i = 0; i < Bisections; i++)
        {
            double middle = (low + high) / 2;
            if (Difference(middle) is not { } atMiddle)
            {
                return null;
            }

            (low, high) = atMiddle * atDew > 0 ? (middle, high) : (low, middle);
        }

        return StateOnLine((low + high) / 2);
    }

    private static Inputs? StateAt(Evidence evidence, double temperature, double pressure)
    {
        double? TemperatureAt(double quality) => evidence.For("T").AskAt(new Inputs("P", pressure, "Q", quality));
        double? quality = (temperature - TemperatureAt(0)) / (TemperatureAt(1) - TemperatureAt(0));
        return quality is { } known ? new Inputs("P", pressure, "Q", Math.Clamp(known, 0, 1)) : null;
    }
}
