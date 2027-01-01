namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>
/// A simple estimate of the vapour pressure of each component on its own. By Raoult's law it gives first compositions of
/// liquid and vapour.
/// </summary>
/// <remarks>
/// The logarithm of a vapour pressure is almost a straight line in 1/T. The line goes through two points that are
/// calculated with the equation of state itself. Above the critical temperature it is continued.
/// </remarks>
internal sealed class Volatility
{
    private readonly PcSaftEquation[] _pure;
    private readonly (double Intercept, double Slope)?[] _lines;

    /// <param name="equation">The equation of the mixture.</param>
    public Volatility(PcSaftEquation equation)
    {
        _pure = new PcSaftEquation[equation.Components.Length];
        _lines = new (double, double)?[_pure.Length];
        for (int i = 0; i < _pure.Length; i++)
        {
            _pure[i] = new PcSaftEquation([equation.Components[i]], new PcSaftInteraction[1, 1]);
            _lines[i] = equation.Components[i].IsIon ? null : LineOf(_pure[i]);
        }
    }

    /// <summary>Returns the estimated vapour pressure in Pa. Ions do not evaporate, so for them it is zero.</summary>
    /// <param name="component">Index of the component.</param>
    /// <param name="temperature">In K.</param>
    public double VapourPressureOf(int component, double temperature) =>
        _lines[component] is { } line ? Math.Exp(line.Intercept - line.Slope / temperature) : 0;

    /// <summary>
    /// Whether a component should condense at a partial pressure, but the equation has no liquid of it. See
    /// <see cref="Isotherm.LacksLiquid"/>.
    /// </summary>
    /// <param name="component">Index of the component.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="partialPressure">In Pa.</param>
    public bool LacksLiquid(int component, double temperature, double partialPressure) =>
        partialPressure > VapourPressureOf(component, temperature)
        && new Isotherm(_pure[component], temperature, [1]).LacksLiquid;

    private static (double Intercept, double Slope) LineOf(PcSaftEquation pure)
    {
        const double DistanceBetweenPoints = 0.75;
        PhasePair upper = FindHighestBoiling(pure);
        double lowerTemperature = Math.Max(DistanceBetweenPoints * upper.Temperature, pure.TemperatureRange.Lowest);
        PhasePair lower = PureSaturation.FindAt(pure, lowerTemperature)
            ?? throw new SolutionNotFoundException(
                $"No vapour pressure of {pure.Components[0]} was found at {lowerTemperature} K.");

        double slope = Math.Log(upper.Pressure / lower.Pressure) / (1 / lower.Temperature - 1 / upper.Temperature);
        return (Math.Log(upper.Pressure) + slope / upper.Temperature, slope);
    }

    /// <summary>
    /// Returns a state not far below the critical point, or at the highest temperature of the equation.
    /// </summary>
    private static PhasePair FindHighestBoiling(PcSaftEquation pure)
    {
        const double Step = 0.9;
        const double LowestTemperature = 1;
        for (double temperature = HighestBoilingTemperature(pure); temperature > LowestTemperature; temperature *= Step)
        {
            if (PureSaturation.FindAt(pure, temperature) is { } boiling)
            {
                return boiling;
            }
        }

        throw new SolutionNotFoundException($"No temperature was found at which {pure.Components[0]} boils.");
    }

    /// <summary>
    /// A temperature in K above which the substance cannot be liquid. The critical one is far below it.
    /// </summary>
    public static double HighestBoilingTemperature(PcSaftEquation pure)
    {
        const double LargestRatioToEnergy = 10;
        return Math.Min(LargestRatioToEnergy * pure.Components[0].DispersionEnergy, pure.TemperatureRange.Highest);
    }
}
