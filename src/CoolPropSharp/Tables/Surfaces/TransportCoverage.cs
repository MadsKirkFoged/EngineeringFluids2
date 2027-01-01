namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// Finds out whether a model of corresponding states gives the viscosity and the conductivity in the whole range of the tables.
/// </summary>
/// <remarks>
/// Such a model fails in a cold liquid at high pressure first, and one that was fitted to liquids alone also in a dense vapour. So
/// states of these kinds are tried. Several temperatures are necessary, because the conductivity does not need the viscosity in the
/// very coldest liquid.
/// </remarks>
/// <param name="source">The model and its range.</param>
internal sealed class TransportCoverage(SurfaceSource source)
{
    /// <summary>Temperature of the dense vapour, divided by the critical one.</summary>
    private const double DenseVapour = 0.95;

    /// <summary>Highest temperature of the liquids that are tried, divided by the critical one.</summary>
    private const double EndOfColdLiquids = 0.75;

    private const int LiquidStates = 20;

    /// <summary>Whether the model gives a value for all states that are tried.</summary>
    /// <param name="property">The viscosity or the conductivity.</param>
    public bool IsComplete(Property property)
    {
        AxisScale temperatures = AxisScale.Linear(
            source.LowestTemperature, EndOfColdLiquids * source.CriticalTemperature);
        return IsKnown(property, DenseVapour * source.CriticalTemperature, Property.MolarQuality, 1)
            && Enumerable.Range(0, LiquidStates).All(i => IsKnown(
                property, temperatures.FromUnit(i / (LiquidStates - 1.0)), Property.Pressure, source.HighestPressure));
    }

    private bool IsKnown(Property property, double temperature, Property second, double value)
    {
        FluidState state;
        try
        {
            state = source.Model.StateAt(Property.Temperature, temperature, second, value);
        }
        catch (FluidPropertyException)
        {
            // There is no such state, for example because the liquid would freeze.
            return true;
        }

        try
        {
            return double.IsFinite(state[property]);
        }
        catch (FluidPropertyException)
        {
            return false;
        }
    }
}
