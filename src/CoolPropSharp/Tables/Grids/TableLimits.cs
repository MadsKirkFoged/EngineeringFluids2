namespace CoolPropSharp.Tables.Grids;

/// <summary>The range that the tables of a fluid cover, and its critical point.</summary>
/// <param name="LowestTemperature">In K. The saturation curve starts here.</param>
/// <param name="HighestTemperature">In K.</param>
/// <param name="LowestPressure">In Pa. That of the saturated liquid at the lowest temperature.</param>
/// <param name="HighestPressure">In Pa.</param>
/// <param name="CriticalTemperature">In K.</param>
/// <param name="CriticalPressure">In Pa.</param>
/// <param name="CriticalDensity">In mol/m³.</param>
/// <param name="CriticalEntropy">In J/(mol·K).</param>
internal sealed record TableLimits(
    double LowestTemperature,
    double HighestTemperature,
    double LowestPressure,
    double HighestPressure,
    double CriticalTemperature,
    double CriticalPressure,
    double CriticalDensity,
    double CriticalEntropy)
{
    /// <summary>
    /// The tables reach far above the range of the equation, as those of the original do. Then a state with a high enthalpy at
    /// a low pressure is still inside.
    /// </summary>
    private const double TemperatureFactor = 1.499;

    public static TableLimits Of(FluidModel source)
    {
        const double AlmostCritical = 1.00001; // At the critical temperature itself some equations fail.
        double criticalTemperature = source.Constant(Property.CriticalTemperature);
        double criticalDensity = source.Constant(Property.CriticalMolarDensity);
        double lowestTemperature = Math.Max(
            source.Constant(Property.TriplePointTemperature), source.Constant(Property.MinimumTemperature));
        return new TableLimits(
            lowestTemperature,
            TemperatureFactor * source.Constant(Property.MaximumTemperature),
            source.StateAt(Property.Temperature, lowestTemperature, Property.MolarQuality, 0).Pressure,
            source.Constant(Property.MaximumPressure),
            criticalTemperature,
            source.Constant(Property.CriticalPressure),
            criticalDensity,
            source.StateAt(
                Property.Temperature, AlmostCritical * criticalTemperature, Property.MolarDensity, criticalDensity)[Property.MolarEntropy]);
    }

    /// <summary>Whether a density is that of a liquid or gas on the given side of the saturation curve.</summary>
    public bool IsOnSide(double density, FluidSide side) => side switch
    {
        FluidSide.Liquid => density > CriticalDensity,
        FluidSide.Gas => density < CriticalDensity,
        _ => true,
    };

    /// <summary>Returns the name of the phase of a uniform fluid.</summary>
    public Phase PhaseOf(double temperature, double pressure, double density) =>
        new CriticalValues(CriticalTemperature, CriticalPressure, CriticalDensity).PhaseOf(temperature, pressure, density);
}
