namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// Finds the density up to which tables for temperature and density reach: that at the highest pressure for which the
/// model gives a state.
/// </summary>
/// <remarks>
/// At a low temperature this is less than the highest pressure of the model, because the fluid becomes solid.
/// </remarks>
internal sealed class HighestDensity(SurfaceSource source)
{
    /// <summary>
    /// The search starts this much above the pressure at which the liquid boils, or above the critical pressure.
    /// </summary>
    private const double AboveLowestPressure = 1.001;

    private const int MaximumSteps = 50;

    /// <summary>Accuracy of the highest pressure, as a fraction of it.</summary>
    private const double RelativeAccuracy = 1e-6;

    /// <summary>Returns the density in kg/m³ of the most compressed liquid.</summary>
    /// <remarks>
    /// The melting lines of some fluids, such as deuterium, have a gap at which only the boiling liquid is left.
    /// </remarks>
    /// <param name="temperature">In K, below the critical temperature.</param>
    public double OfLiquidAt(double temperature)
    {
        SaturatedPair boiling = source.Saturation.AtTemperature(temperature)
            ?? throw new SolutionNotFoundException(
                $"The saturated state of {source.Model.Name} at {temperature} K cannot be calculated.");
        return FindAt(temperature, AboveLowestPressure * boiling.Liquid.Pressure) ?? boiling.Liquid.Density;
    }

    /// <summary>Returns the density in kg/m³ of the most compressed fluid.</summary>
    /// <param name="temperature">In K, above the critical temperature.</param>
    public double OfSupercriticalAt(double temperature) =>
        FindAt(temperature, AboveLowestPressure * source.CriticalPressure) ?? throw new SolutionNotFoundException(
            $"No state of the dense {source.Model.Name} can be calculated at {temperature} K.");

    /// <param name="temperature">In K.</param>
    /// <param name="lowestPressure">In Pa. Where the search ends.</param>
    /// <returns>The density, or null when there is no state at any of the pressures.</returns>
    private double? FindAt(double temperature, double lowestPressure)
    {
        double pressure = Math.Max(source.HighestPressure, lowestPressure);
        double refused = double.PositiveInfinity;
        double? density = DensityAt(temperature, pressure);
        for (int step = 0; density is null && step < MaximumSteps && pressure > lowestPressure; step++)
        {
            refused = pressure;
            pressure = Math.Max(pressure / 2, lowestPressure);
            density = DensityAt(temperature, pressure);
        }

        for (int step = 0; density is not null && double.IsFinite(refused) && step < MaximumSteps; step++)
        {
            if (refused - pressure <= RelativeAccuracy * refused)
            {
                break;
            }

            double middle = (pressure + refused) / 2;
            if (DensityAt(temperature, middle) is { } better)
            {
                (pressure, density) = (middle, better);
            }
            else
            {
                refused = middle;
            }
        }

        return density;
    }

    private double? DensityAt(double temperature, double pressure)
    {
        try
        {
            return source.Model.StateAt(Property.Temperature, temperature, Property.Pressure, pressure).MassDensity;
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }
}
