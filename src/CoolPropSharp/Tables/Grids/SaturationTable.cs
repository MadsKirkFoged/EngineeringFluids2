namespace CoolPropSharp.Tables.Grids;

/// <summary>The saturation curve from the triple point to the critical point, as a table of liquid and vapour.</summary>
internal sealed class SaturationTable(SaturatedPhaseTable liquid, SaturatedPhaseTable vapour)
{
    /// <summary>
    /// The relative error of the density of a liquid in the tables. A cold liquid has almost the same density at all pressures, so
    /// one that is thinner than the boiling liquid by less than this need not boil.
    /// </summary>
    public const double ErrorOfLiquidDensity = 1e-4;

    public SaturatedPhaseTable Liquid { get; } = liquid;

    public SaturatedPhaseTable Vapour { get; } = vapour;

    /// <summary>Whether liquid and vapour exist together at a temperature or pressure.</summary>
    /// <param name="known">Temperature or pressure.</param>
    /// <param name="at">Its value.</param>
    public bool Contains(Property known, double at)
    {
        double[] values = Vapour[known];
        return at >= values[0] && at <= values[^1];
    }

    /// <summary>
    /// Returns where a fluid is relative to the saturation curve.
    /// </summary>
    /// <param name="known">Temperature or pressure. The curve must contain it.</param>
    /// <param name="at">Its value.</param>
    /// <param name="property">Another property.</param>
    /// <param name="value">Its value.</param>
    /// <returns>
    /// The vapour quality if the fluid has two phases, or null. The side is that of the single phase. For a mixture of two
    /// phases it is the nearer one.
    /// </returns>
    public (double? Quality, FluidSide Side) Locate(Property known, double at, Property property, double value)
    {
        (double ofLiquid, double minimumOfLiquid, double maximumOfLiquid) = Liquid.Bracket(known, at, property);
        (double ofVapour, double minimumOfVapour, double maximumOfVapour) = Vapour.Bracket(known, at, property);
        FluidSide side = Math.Abs(value - ofLiquid) <= Math.Abs(value - ofVapour) ? FluidSide.Liquid : FluidSide.Gas;

        // Close to the critical point the curve bends so much that the polynomials overshoot.
        bool isBetweenPoints = value >= Math.Min(minimumOfLiquid, minimumOfVapour)
            && value <= Math.Max(maximumOfLiquid, maximumOfVapour);
        bool isBetweenPhases = value >= Math.Min(ofLiquid, ofVapour) && value <= Math.Max(ofLiquid, ofVapour);
        if (!isBetweenPoints || !isBetweenPhases || ofLiquid == ofVapour)
        {
            return (null, side);
        }

        // The vapour of a heavy fluid can be so thin that a trace of it changes the density, although it is only rounding.
        const double Rounding = 1e-13;
        if (property == Property.MolarDensity)
        {
            double qualityFromVolume = Math.Clamp((1 / value - 1 / ofLiquid) / (1 / ofVapour - 1 / ofLiquid), 0, 1);
            bool isColdLiquid = known == Property.Temperature
                && qualityFromVolume < Rounding
                && value >= (1 - ErrorOfLiquidDensity) * ofLiquid;
            return (isColdLiquid ? null : qualityFromVolume, side);
        }

        double quality = (value - ofLiquid) / (ofVapour - ofLiquid);
        return (quality < Rounding ? 0 : quality > 1 - Rounding ? 1 : quality, side);
    }

    /// <summary>Returns the pressure in Pa at which a fluid with this temperature and vapour quality boils.</summary>
    /// <remarks>For a blend it differs between liquid and vapour. In between it is taken as linear, as in the original.</remarks>
    public double PressureAt(double temperature, double quality) =>
        quality * Vapour.PressureAt(temperature) + (1 - quality) * Liquid.PressureAt(temperature);

    /// <summary>Returns a property of a mixture of liquid and vapour.</summary>
    /// <param name="property">
    /// One that liquid and vapour contribute to in proportion to their amounts, the density, or the temperature. At a quality of
    /// 0 or 1 it can be any stored property.
    /// </param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="quality">Amount of vapour divided by the total amount.</param>
    public double Value(Property property, double pressure, double quality)
    {
        if (quality is 0 or 1)
        {
            return (quality == 0 ? Liquid : Vapour).At(pressure, property);
        }

        double ofLiquid = Liquid.At(pressure, property);
        double ofVapour = Vapour.At(pressure, property);
        return property == Property.MolarDensity
            ? 1 / (quality / ofVapour + (1 - quality) / ofLiquid)
            : quality * ofVapour + (1 - quality) * ofLiquid;
    }
}
