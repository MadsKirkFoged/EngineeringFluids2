namespace CoolPropSharp.Water97;

/// <summary>Names the phase of a state that is not saturated.</summary>
internal static class WaterPhases
{
    /// <summary>
    /// Whether a state given by temperature and pressure is so close to the critical point that it is called by its name.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public static bool IsCriticalPoint(double temperature, double pressure)
    {
        // The margins of the original.
        const double TemperatureMargin = 3.3e-6;
        const double PressureMargin = 3.3e-5;
        return Math.Abs(temperature - WaterConstants.CriticalTemperature) < TemperatureMargin
            && Math.Abs(pressure - WaterConstants.CriticalPressure) < PressureMargin;
    }

    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="side">The side of the saturation line. It has no influence above the critical point.</param>
    public static Phase At(double temperature, double pressure, Side side)
    {
        bool isHot = temperature > WaterConstants.CriticalTemperature;
        bool isCompressed = pressure > WaterConstants.CriticalPressure;
        return (isHot, isCompressed) switch
        {
            (true, true) => Phase.Supercritical,
            (true, false) => Phase.SupercriticalGas,
            (false, true) => Phase.SupercriticalLiquid,
            _ => side == Side.Liquid ? Phase.Liquid : Phase.Gas,
        };
    }
}
