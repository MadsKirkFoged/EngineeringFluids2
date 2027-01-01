using CoolPropSharp.Numerics;

namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>Finds the states of a single substance.</summary>
/// <param name="equation">The equation of one substance.</param>
internal sealed class PureFlash(PcSaftEquation equation) : IFlash
{
    private static readonly double[] s_onlyComponent = [1];

    private readonly Lazy<UniformPhase?> _critical = new(() => PureCriticalPoint.Find(equation));

    private PcSaftComponent Substance => equation.Components[0];

    /// <summary>
    /// The highest temperature in K at which the substance boils, or infinity if the equation ends before.
    /// </summary>
    private double CriticalTemperature => _critical.Value?.Temperature ?? double.PositiveInfinity;

    /// <inheritdoc/>
    public FlashResult AtTemperatureAndPressure(double temperature, double pressure)
    {
        var isotherm = new Isotherm(equation, temperature, s_onlyComponent);
        if (isotherm.LacksLiquid)
        {
            throw HasNoLiquidAt(temperature);
        }

        // A gas is only stable if the equation can tell that a liquid is not.
        UniformPhase stable = pressure <= isotherm.HighestPressure
            ? isotherm.FindStable(pressure)!
            : throw new OutOfRangeException(
                $"The pressure {pressure} Pa is too high for {Substance}: the molecules would have to overlap.");
        return FlashResult.Of(stable, pressure, NameOf(stable));
    }

    /// <inheritdoc/>
    public FlashResult AtTemperatureAndPressure(double temperature, double pressure, bool isLiquid)
    {
        var isotherm = new Isotherm(equation, temperature, s_onlyComponent);
        UniformPhase phase = (isLiquid ? isotherm.FindLiquid(pressure) : isotherm.FindGas(pressure))
            ?? throw new SolutionNotFoundException(
                $"There is no {(isLiquid ? "liquid" : "gaseous")} {Substance} at {temperature} K and {pressure} Pa, not "
                + $"even a metastable one.");
        return FlashResult.Of(phase, pressure, NameOf(phase));
    }

    /// <inheritdoc/>
    public FlashResult AtTemperatureAndQuality(double temperature, double quality) =>
        FlashResult.Of(BoilingAt(temperature) with { Quality = quality });

    /// <inheritdoc/>
    public FlashResult AtPressureAndQuality(double pressure, double quality)
    {
        double highest = _critical.Value is { } critical
            ? critical.Temperature * (1 - 1e-9)
            : equation.TemperatureRange.Highest;
        PhasePair? boiling = _critical.Value is { } known
            ? PureBoilingPoint.Find(equation, known, pressure, highest)
            : null;
        boiling ??= BoilingAt(SearchBoilingTemperature(pressure, highest));
        return FlashResult.Of(boiling with { Quality = quality });
    }

    /// <summary>Encloses the boiling temperature in K between two others, and then searches between them.</summary>
    private double SearchBoilingTemperature(double pressure, double highest)
    {
        double lowest = Math.Max(equation.TemperatureRange.Lowest, 1e-2 * highest);
        double Excess(double inverse) =>
            PureSaturation.FindAt(equation, 1 / inverse) is { } pair ? Math.Log(pressure / pair.Pressure) : double.NaN;

        // ln p is almost a straight line in 1/T. The search goes down from the highest temperature.
        const double Step = 0.8;
        double upper = highest;
        double excessAtUpper = Excess(1 / upper);
        if (excessAtUpper > 0)
        {
            throw NoBoilingAt(pressure, "The pressure is too high.");
        }

        double lower = upper;
        double excessAtLower = excessAtUpper;
        while (excessAtLower < 0)
        {
            (upper, excessAtUpper) = (lower, excessAtLower);
            if (lower <= lowest)
            {
                throw NoBoilingAt(pressure, "The pressure is too low.");
            }

            lower = Math.Max(Step * lower, lowest);
            excessAtLower = Excess(1 / lower);
            if (double.IsNaN(excessAtLower))
            {
                throw NoBoilingAt(pressure, "The pressure is too low.");
            }
        }

        RootResult inverseTemperature = BracketedRoot.Brent(
            Excess, new CurvePoint(1 / upper, excessAtUpper), new CurvePoint(1 / lower, excessAtLower));
        return 1 / inverseTemperature.Require($"the boiling temperature of {Substance} at {pressure} Pa");
    }

    /// <inheritdoc/>
    public FlashResult AtTemperatureAndDensity(double temperature, double density)
    {
        PhasePair? boiling = temperature < CriticalTemperature ? PureSaturation.FindAt(equation, temperature) : null;
        if (boiling is null && new Isotherm(equation, temperature, s_onlyComponent).LacksLiquid)
        {
            throw HasNoLiquidAt(temperature);
        }

        if (boiling is not null && density < boiling.Liquid.Density && density > boiling.Vapour.Density)
        {
            double liquidVolume = 1 / boiling.Liquid.Density;
            double quality = (1 / density - liquidVolume) / (1 / boiling.Vapour.Density - liquidVolume);
            return FlashResult.Of(boiling with { Quality = quality });
        }

        var phase = new UniformPhase(equation, temperature, density, s_onlyComponent);
        return FlashResult.Of(phase, phase.Pressure, NameOf(phase));
    }

    /// <inheritdoc/>
    public FlashResult AtTemperatureAndDensity(double temperature, double density, Phase name)
    {
        var phase = new UniformPhase(equation, temperature, density, s_onlyComponent);
        return FlashResult.Of(phase, phase.Pressure, name);
    }

    private PhasePair BoilingAt(double temperature) => PureSaturation.FindAt(equation, temperature)
        ?? throw (temperature < CriticalTemperature
            ? HasNoLiquidAt(temperature)
            : new SolutionNotFoundException(
                $"{Substance} does not boil at {temperature} K. Its critical temperature is {CriticalTemperature} K."));

    private SolutionNotFoundException HasNoLiquidAt(double temperature) => new(
        $"At {temperature} K, far below the freezing point, the equation of {Substance} has no liquid at all. So nothing boils, "
        + $"and it cannot be told whether the gas is stable. The gas is calculated if this phase is imposed.");

    private SolutionNotFoundException NoBoilingAt(double pressure, string reason)
    {
        string limit = _critical.Value is { } critical
            ? InvariantText.Of($" The critical pressure is {critical.Pressure} Pa.")
            : "";
        return new SolutionNotFoundException($"{Substance} does not boil at {pressure} Pa. {reason}{limit}");
    }

    /// <summary>
    /// The name of a phase. As in the original, it is supercritical when the temperature is above the critical one,
    /// whatever the pressure.
    /// </summary>
    private Phase NameOf(UniformPhase phase)
    {
        if (_critical.Value is not { } critical)
        {
            return phase.PackingFraction > PureCriticalPoint.TypicalPacking ? Phase.Liquid : Phase.Gas;
        }

        return phase.Temperature >= critical.Temperature ? Phase.Supercritical
            : phase.Density > critical.Density ? Phase.Liquid
            : Phase.Gas;
    }
}
