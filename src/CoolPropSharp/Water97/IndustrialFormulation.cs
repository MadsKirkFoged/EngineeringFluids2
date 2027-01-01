namespace CoolPropSharp.Water97;

/// <summary>
/// The properties of water and steam from pressure and temperature: selects the region and evaluates its equation.
/// </summary>
/// <remarks>
/// <para>
/// IAPWS R7-97(2012), Revised Release on the IAPWS Industrial Formulation 1997 for the Thermodynamic Properties of
/// Water and Steam.
/// </para>
/// <para>
/// This class is also the entry point for other models that need the properties of water, such as that of humid air:
/// <see cref="LiquidAt"/>, <see cref="VapourAt"/>, and <see cref="SaturationLine"/> for the vapour pressure.
/// </para>
/// </remarks>
internal static class IndustrialFormulation
{
    /// <summary>
    /// Returns the properties of the liquid from the equation of region 1, whatever the phase of water is at this
    /// temperature and pressure. The equation is made for 273.15 K to 623.15 K and gives sensible values a little
    /// outside of its range.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public static UniformWater LiquidAt(double temperature, double pressure) =>
        GibbsEquation.Liquid.At(temperature, pressure);

    /// <summary>
    /// Returns the properties of the vapour from the equation of region 2, whatever the phase of water is at this
    /// temperature and pressure. The equation is made for 273.15 K to 1073.15 K and gives sensible values a little
    /// outside of its range.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public static UniformWater VapourAt(double temperature, double pressure) =>
        GibbsEquation.Vapour.At(temperature, pressure);

    /// <summary>Returns the properties of a single phase.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="side">
    /// The side of the saturation line. It is needed only on this line; otherwise the pressure decides.
    /// </param>
    /// <exception cref="OutOfRangeException">The temperature or the pressure is out of range.</exception>
    /// <exception cref="AmbiguousStateException">The state is saturated, and the side is not given.</exception>
    public static UniformWater At(double temperature, double pressure, Side? side = null) =>
        InRegion(RegionAt(temperature, pressure, side), temperature, pressure, side);

    /// <summary>Evaluates the equation of a certain region.</summary>
    public static UniformWater InRegion(Region region, double temperature, double pressure, Side? side = null) =>
        region switch
        {
            Region.Liquid => GibbsEquation.Liquid.At(temperature, pressure),
            Region.Vapour => GibbsEquation.Vapour.At(temperature, pressure),
            Region.NearCritical => NearCriticalEquation.At(temperature, pressure, side),
            Region.HotGas => GibbsEquation.HotGas.At(temperature, pressure),
            _ => throw new ArgumentOutOfRangeException(nameof(region), region, "This region is not a single phase."),
        };

    /// <summary>Returns the properties of the saturated liquid or the saturated vapour.</summary>
    /// <param name="pressure">In Pa.</param>
    /// <param name="side">Liquid or vapour.</param>
    /// <exception cref="OutOfRangeException">There is no equilibrium at this pressure.</exception>
    public static UniformWater SaturatedAt(double pressure, Side side) =>
        InRegion(SaturatedRegionAt(pressure, side), SaturationLine.TemperatureAt(pressure), pressure, side);

    /// <summary>Returns the region whose equation describes the saturated liquid or the saturated vapour.</summary>
    public static Region SaturatedRegionAt(double pressure, Side side) =>
        pressure > WaterConstants.MinimumPressureOfNearCritical ? Region.NearCritical
        : side == Side.Liquid ? Region.Liquid
        : Region.Vapour;

    /// <summary>Checks the pressure against the range of all regions.</summary>
    /// <exception cref="OutOfRangeException">The pressure is out of range.</exception>
    public static void RequirePressureInRange(double pressure)
    {
        if (pressure is not (>= WaterConstants.MinimumPressure and <= WaterConstants.MaximumPressure))
        {
            throw new OutOfRangeException(
                $"The industrial formulation is valid from {WaterConstants.MinimumPressure} Pa to "
                + $"{WaterConstants.MaximumPressure} Pa, not at {pressure} Pa.");
        }
    }

    /// <summary>Returns the region of a temperature and a pressure.</summary>
    /// <inheritdoc cref="At"/>
    public static Region RegionAt(double temperature, double pressure, Side? side = null)
    {
        RequirePressureInRange(pressure);
        return temperature switch
        {
            >= WaterConstants.MinimumTemperature and <= WaterConstants.MinimumTemperatureOfNearCritical =>
                RegionAtLowTemperature(temperature, pressure, side),

            > WaterConstants.MinimumTemperatureOfNearCritical and <= WaterConstants.MaximumTemperature =>
                pressure >= WaterConstants.MinimumPressureOfNearCritical
                && pressure > RegionBoundaries.PressureBetween2And3(temperature)
                    ? Region.NearCritical
                    : Region.Vapour,

            > WaterConstants.MaximumTemperature and <= WaterConstants.MaximumTemperatureOfHotGas =>
                pressure <= WaterConstants.MaximumPressureOfHotGas
                    ? Region.HotGas
                    : throw new OutOfRangeException(
                        $"Above {WaterConstants.MaximumTemperature} K the industrial formulation is valid up to "
                        + $"{WaterConstants.MaximumPressureOfHotGas} Pa, not at {pressure} Pa."),

            _ => throw new OutOfRangeException(
                $"The industrial formulation is valid from {WaterConstants.MinimumTemperature} K to "
                + $"{WaterConstants.MaximumTemperatureOfHotGas} K, not at {temperature} K."),
        };
    }

    private static Region RegionAtLowTemperature(double temperature, double pressure, Side? side)
    {
        double saturation = SaturationLine.PressureAt(temperature);
        return side switch
        {
            Side.Liquid => Region.Liquid,
            Side.Vapour => Region.Vapour,
            _ when pressure > saturation => Region.Liquid,
            _ when pressure < saturation => Region.Vapour,
            _ => throw new AmbiguousStateException(
                $"At {temperature} K and {pressure} Pa both liquid and vapour of water exist. Give the vapour quality "
                + $"together with the pressure or the temperature, or impose the phase."),
        };
    }
}
