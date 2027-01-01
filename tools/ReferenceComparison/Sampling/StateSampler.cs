using ReferenceComparison.Libraries;

namespace ReferenceComparison.Sampling;

/// <summary>A condition to test and the part of the phase diagram it was chosen from.</summary>
internal sealed record SampleState(string Region, Inputs Inputs);

/// <summary>
/// Chooses conditions all over the range of a fluid, with extra attention to the places where property code tends to
/// fail: the critical point, the saturation line, the lowest temperatures and metastable states.
/// </summary>
/// <param name="fluid">The fluid.</param>
/// <param name="original">Supplies saturation pressures.</param>
/// <param name="skipped">Receives the states that could not be chosen.</param>
/// <param name="purpose">Each suite has its own states.</param>
/// <param name="seed">Any text. Another seed leads to other states.</param>
internal sealed class StateSampler(
    FluidUnderTest fluid, ILibrary original, SkippedCases skipped, string purpose, string seed)
{
    private readonly EvenSpread _spread = new($"{seed}{fluid.Name}/{purpose}");

    /// <summary>One state with a single phase from every region, repeated <paramref name="rounds"/> times.</summary>
    public IEnumerable<SampleState> SinglePhase(int rounds) => Repeat(rounds, round =>
    [
        Gas(),
        Liquid(),
        BeyondCriticalTemperature(),
        ColdLiquid(),
        ColdGas(),
        NearCritical(round),
        NearSaturation(round),
    ]);

    /// <summary>Saturated liquid and vapour, and a mixture of the two.</summary>
    public IEnumerable<SampleState> Saturated(int rounds) => Repeat(rounds, round =>
    [
        Saturation("saturated liquid", 0, byPressure: round % 2 == 0),
        Saturation("saturated vapour", 1, byPressure: round % 2 == 1),
        Saturation("two-phase", null, byPressure: round % 2 == 0),
        SaturationNearCritical(round),
    ]);

    /// <summary>
    /// A gas and a liquid beside the saturation curve and just below the critical temperature. In the grid of a table, points of
    /// both phases are neighbours there, so it is hard to find the right state.
    /// </summary>
    public IEnumerable<SampleState> BesideEndOfCurve(int rounds) => Repeat(rounds, _ =>
    [
        BesideEndOfCurve("gas below critical temperature", quality: 1, sign: -1),
        BesideEndOfCurve("liquid below critical temperature", quality: 0, sign: 1),
    ]);

    /// <summary>States that exist only because the phase is imposed.</summary>
    public IEnumerable<SampleState> Metastable(int rounds) => Repeat(rounds, _ =>
    [
        SuperheatedLiquid(),
        SubcooledVapour(),
    ]);

    /// <summary>A region yields null when the original could not supply a value needed to choose the state.</summary>
    private static IEnumerable<SampleState> Repeat(int rounds, Func<int, SampleState?[]> states) =>
        Enumerable.Range(0, rounds).SelectMany(states).OfType<SampleState>();

    private SampleState? Gas()
    {
        (double u, double v) = _spread.Next();
        double temperature = Between(fluid.MinimumTemperature, fluid.CriticalTemperature, u);
        return SaturationPressure(temperature, 1) is { } dewPressure
            ? ByPressure("gas", temperature, BetweenLogarithmic(1e-4 * dewPressure, 0.98 * dewPressure, v))
            : null;
    }

    private SampleState? Liquid()
    {
        (double u, double v) = _spread.Next();
        double temperature = Between(fluid.MinimumTemperature, fluid.CriticalTemperature, u);

        // The square root favours high pressures; evenly spread logarithms would mostly give almost saturated liquid.
        return SaturationPressure(temperature, 0) is { } boilingPressure
            ? ByPressure(
                "liquid", temperature,
                BetweenLogarithmic(1.02 * boilingPressure, fluid.MaximumPressure, Math.Sqrt(v)))
            : null;
    }

    private SampleState BeyondCriticalTemperature()
    {
        (double u, double v) = _spread.Next();

        // A few equations end below 1.2 times the critical temperature. The original does not enforce that limit.
        double highest = Math.Max(fluid.MaximumTemperature, 1.2 * fluid.CriticalTemperature);
        return ByPressure(
            "above critical temperature",
            Between(1.002 * fluid.CriticalTemperature, highest, u),
            BetweenLogarithmic(1e-5 * fluid.CriticalPressure, fluid.MaximumPressure, v));
    }

    private SampleState? ColdLiquid()
    {
        (double u, double v) = _spread.Next();
        double temperature = NearlyFrozen(u);
        return SaturationPressure(temperature, 0) is { } boilingPressure
            ? ByPressure(
                "cold liquid", temperature,
                BetweenLogarithmic(1.05 * boilingPressure, 0.3 * fluid.CriticalPressure, v))
            : null;
    }

    private SampleState? BesideEndOfCurve(string region, int quality, int sign)
    {
        const double LargestDistance = 0.1; // Of the pressure, relative to the saturation curve.
        (double u, double v) = _spread.Next();
        double temperature = Between(0.95, 0.999, u) * fluid.CriticalTemperature;
        double? pressure = (1 + sign * LargestDistance * v) * SaturationPressure(temperature, quality);

        // For a few fluids, such as R161, the range of the equation ends below the critical pressure.
        return pressure <= fluid.MaximumPressure ? ByPressure(region, temperature, pressure.Value) : null;
    }

    private SampleState? ColdGas()
    {
        (double u, double v) = _spread.Next();
        double temperature = NearlyFrozen(u);
        return SaturationPressure(temperature, 1) is { } dewPressure
            ? ByPressure("cold gas", temperature, Between(0.05, 0.97, v) * dewPressure)
            : null;
    }

    /// <summary>
    /// Within 2 % of the critical temperature and mostly much closer. Every other state is given by its density,
    /// because near the critical point the density hardly depends on the pressure in a usable way.
    /// </summary>
    private SampleState NearCritical(int round)
    {
        (double u, double v) = _spread.Next();
        double distance = 2 * u - 1;
        double temperature = fluid.CriticalTemperature * (1 + 0.02 * distance * distance * distance);

        return round % 2 == 0
            ? new SampleState("near critical", new Inputs(
                "T", temperature, "Dmolar", fluid.CriticalMolarDensity * Between(0.7, 1.3, v)))
            : ByPressure("near critical", temperature, fluid.CriticalPressure * Between(0.95, 1.10, v));
    }

    /// <summary>Between 1 % and a few parts per million away from the saturation line, on both sides of it.</summary>
    private SampleState? NearSaturation(int round)
    {
        (double u, double v) = _spread.Next();
        double temperature = Between(fluid.MinimumTemperature, 0.995 * fluid.CriticalTemperature, u);
        double distance = BetweenLogarithmic(3e-6, 1e-2, v);
        bool isLiquid = round % 2 == 0;

        return SaturationPressure(temperature, isLiquid ? 0 : 1) is { } pressure
            ? ByPressure("near saturation", temperature, pressure * (isLiquid ? 1 + distance : 1 - distance))
            : null;
    }

    /// <param name="region">Name of the region for the report.</param>
    /// <param name="quality">The vapour quality, or null to choose one between liquid and vapour.</param>
    /// <param name="byPressure">Whether the state is given by its pressure instead of its temperature.</param>
    private SampleState? Saturation(string region, double? quality, bool byPressure)
    {
        (double u, double v) = _spread.Next();
        double temperature = Between(fluid.MinimumTemperature, 0.9999 * fluid.CriticalTemperature, u);
        double chosenQuality = quality ?? Between(0.02, 0.98, v);

        // The original accepts a temperature with a quality between 0 and 1 for pure fluids only.
        bool needsPressure = byPressure || (fluid.IsPseudoPure && quality is null);
        if (!needsPressure)
        {
            return new SampleState(region, new Inputs("T", temperature, "Q", chosenQuality));
        }

        return SaturationPressure(temperature, 0) is { } pressure
            ? new SampleState(region, new Inputs("P", pressure, "Q", chosenQuality))
            : null;
    }

    /// <summary>
    /// Within 1 % below the critical temperature. Some equations have several densities for one pressure there, and the
    /// right one has to be chosen.
    /// </summary>
    private SampleState SaturationNearCritical(int round)
    {
        (double u, _) = _spread.Next();
        double temperature = fluid.CriticalTemperature * (1 - 0.01 * u);
        return new SampleState("saturated near critical", new Inputs("T", temperature, "Q", round % 2));
    }

    private SampleState? SuperheatedLiquid()
    {
        (double u, double v) = _spread.Next();
        double temperature = Between(0.6, 0.98, u) * fluid.CriticalTemperature;
        return temperature > fluid.MinimumTemperature && SaturationPressure(temperature, 0) is { } boilingPressure
            ? ByPressure("superheated liquid", temperature, Between(0.5, 0.995, v) * boilingPressure, "liquid")
            : null;
    }

    private SampleState? SubcooledVapour()
    {
        (double u, double v) = _spread.Next();
        double temperature = Between(0.6, 0.98, u) * fluid.CriticalTemperature;
        return temperature > fluid.MinimumTemperature && SaturationPressure(temperature, 1) is { } dewPressure
            ? ByPressure("subcooled vapour", temperature, Between(1.005, 1.15, v) * dewPressure, "gas")
            : null;
    }

    private double? SaturationPressure(double temperature, double quality)
    {
        var question = new Question(fluid.Name, "P", new Inputs("T", temperature, "Q", quality));
        Answer answer = original.Ask(question);
        if (answer is { IsValue: true, Value: > 0 })
        {
            return answer.Value;
        }

        skipped.Add($"no saturation pressure to choose a state from: {question} gives {answer}");
        return null;
    }

    /// <summary>Within 3 % above the lowest temperature of the equation.</summary>
    private double NearlyFrozen(double fraction) => fluid.MinimumTemperature * Between(1.0001, 1.03, fraction);

    private static SampleState ByPressure(string region, double temperature, double pressure, string? phase = null) =>
        new(region, new Inputs("T", temperature, "P", pressure, phase));

    private static double Between(double low, double high, double fraction) => low + (high - low) * fraction;

    private static double BetweenLogarithmic(double low, double high, double fraction) =>
        low * Math.Pow(high / low, fraction);
}
