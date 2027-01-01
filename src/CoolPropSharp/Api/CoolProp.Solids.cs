namespace CoolPropSharp;

/// <content>Functions for the borders of the solid: melting line and sublimation line.</content>
public static partial class CoolProp
{
    /// <summary>Returns the temperature in K at which a pure fluid melts or freezes.</summary>
    /// <param name="fluid">A pure fluid, for example "Water".</param>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="FluidPropertyException">
    /// There is no such fluid, no equation for it, or the equation does not reach this pressure.
    /// </exception>
    /// <exception cref="UnsupportedModelException">The text names a mixture or another backend.</exception>
    public static double MeltingTemperature(string fluid, double pressure) =>
        LoadPureFluid(fluid).MeltingTemperatureAt(pressure);

    /// <summary>Returns the pressure in Pa at which a pure fluid melts or freezes.</summary>
    /// <param name="fluid">A pure fluid, for example "Water".</param>
    /// <param name="temperature">In K.</param>
    /// <exception cref="FluidPropertyException">
    /// There is no such fluid, no equation for it, or the equation does not reach this temperature.
    /// </exception>
    /// <exception cref="UnsupportedModelException">The text names a mixture or another backend.</exception>
    public static double MeltingPressure(string fluid, double temperature) =>
        LoadPureFluid(fluid).MeltingPressureAt(temperature);

    /// <summary>Returns the temperature in K at which the solid and its vapour are in equilibrium.</summary>
    /// <param name="fluid">A pure fluid, for example "CO2".</param>
    /// <param name="pressure">In Pa, not above that of the triple point.</param>
    /// <inheritdoc cref="MeltingTemperature" path="/exception"/>
    public static double SublimationTemperature(string fluid, double pressure) =>
        LoadPureFluid(fluid).SublimationTemperatureAt(pressure);

    /// <summary>Returns the pressure in Pa at which the solid and its vapour are in equilibrium.</summary>
    /// <param name="fluid">A pure fluid, for example "CO2".</param>
    /// <param name="temperature">In K, not above that of the triple point.</param>
    /// <inheritdoc cref="MeltingPressure" path="/exception"/>
    public static double SublimationPressure(string fluid, double temperature) =>
        LoadPureFluid(fluid).SublimationPressureAt(temperature);

    /// <summary>Tells whether a pure fluid is solid, according to its melting line and its sublimation line.</summary>
    /// <param name="fluid">A pure fluid, for example "CO2".</param>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <inheritdoc cref="PureFluidModel.IsSolidAt" path="/remarks"/>
    /// <exception cref="FluidPropertyException">
    /// There is no such fluid, or its lines are not known at this temperature and pressure.
    /// </exception>
    /// <exception cref="UnsupportedModelException">The text names a mixture or another backend.</exception>
    public static bool IsSolid(string fluid, double temperature, double pressure) =>
        LoadPureFluid(fluid).IsSolidAt(temperature, pressure);
}
