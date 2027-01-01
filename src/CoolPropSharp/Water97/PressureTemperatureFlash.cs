namespace CoolPropSharp.Water97;

/// <summary>The state for a pressure and a temperature.</summary>
internal static class PressureTemperatureFlash
{
    /// <summary>
    /// The relative error of the vapour pressure. This close to the saturation line the caller may impose the side.
    /// </summary>
    private const double SaturationMargin = 3.3e-5;

    /// <param name="pressure">In Pa.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="imposedPhase">
    /// The phase if it is known. It has an effect only next to the saturation line, where it cannot be told for certain
    /// from pressure and temperature. Elsewhere it is ignored, as in the original.
    /// </param>
    /// <exception cref="OutOfRangeException">The pressure or the temperature is out of range.</exception>
    /// <exception cref="AmbiguousStateException">The state is saturated, and no phase is imposed.</exception>
    public static WaterCondition Solve(double pressure, double temperature, Phase? imposedPhase)
    {
        double? saturation = temperature
            is >= WaterConstants.MinimumTemperature and <= WaterConstants.CriticalTemperature
            ? SaturationLine.PressureAt(temperature)
            : null;
        Side? imposedSide = saturation is { } line && Math.Abs(pressure - line) <= SaturationMargin * line
            ? SideOf(imposedPhase)
            : null;

        UniformWater water = IndustrialFormulation.At(temperature, pressure, imposedSide);
        Side side = imposedSide ?? (pressure > saturation ? Side.Liquid : Side.Vapour);
        Phase phase = WaterPhases.IsCriticalPoint(temperature, pressure)
            ? Phase.CriticalPoint
            : WaterPhases.At(temperature, pressure, side);
        return WaterCondition.OfSinglePhase(water, phase);
    }

    private static Side? SideOf(Phase? phase) => phase switch
    {
        Phase.Liquid or Phase.SupercriticalLiquid => Side.Liquid,
        Phase.Gas or Phase.SupercriticalGas => Side.Vapour,
        _ => null,
    };
}
