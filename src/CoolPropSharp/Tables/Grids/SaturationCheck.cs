namespace CoolPropSharp.Tables.Grids;

/// <summary>
/// Compares a state that was found in a table with the saturation curve. Next to the critical point, or where the points of a
/// table are far apart, a formula can have the wanted property at a place where the fluid is not. Every method finds one kind of
/// such an error.
/// </summary>
/// <remarks>docs/GRID-SEARCH.md lists which check follows which step of the search.</remarks>
internal sealed class SaturationCheck(TableLimits limits, SaturationTable saturation)
{
    /// <summary>
    /// How far the pressure or density of a state may seem to lie beyond the saturation curve, because interpolated values have
    /// errors.
    /// </summary>
    public const double LargestErrorBeyondCurve = 0.1;

    /// <summary>The same for the temperature. A change of it by 1 % changes the vapour pressure by about 10 %.</summary>
    private const double LargestErrorOfTemperature = 0.02;

    /// <summary>The relative error of the pressure that a small table has close to the critical point.</summary>
    private const double UsualErrorOfPressure = 0.02;

    /// <summary>The relative error of the density of a thin gas.</summary>
    private const double ErrorOfThinDensity = 0.01;

    /// <summary>In J/(mol·K). This is the entropy of the same error of the density.</summary>
    private const double ErrorOfThinEntropy = 0.1;

    /// <summary>Liquid or vapour on the curve.</summary>
    public SaturatedPhaseTable PhaseOn(FluidSide side) => side == FluidSide.Liquid ? saturation.Liquid : saturation.Vapour;

    /// <summary>
    /// Whether a state found from its pressure is a liquid far above the temperature at which it boils, or a gas far below it.
    /// </summary>
    public bool IsFarBeyondBoiling(double temperature, double pressure, FluidSide side)
    {
        double excess = temperature / PhaseOn(side).At(pressure, Property.Temperature) - 1;
        return (side == FluidSide.Liquid ? excess : -excess) > LargestErrorOfTemperature;
    }

    /// <summary>Whether a state found from its temperature can be a liquid or gas at its pressure.</summary>
    /// <param name="table">The table of temperature.</param>
    /// <param name="point">The place that was found in it.</param>
    /// <param name="side">The side of the saturation curve.</param>
    /// <param name="given">Density or entropy, from which it was found.</param>
    public bool Fits(InterpolatedTable table, GridPoint point, FluidSide side, Property given)
    {
        SaturatedPhaseTable phase = PhaseOn(side);
        double saturated = phase.PressureAt(point.X);
        double relativePressure = point.Y / saturated;
        double relativeDensity = table.Value(Property.MolarDensity, point) / phase.At(saturated, Property.MolarDensity);
        double heating = table.Value(Property.MolarEnthalpy, point) - phase.At(saturated, Property.MolarEnthalpy);
        return !HasOtherEnthalpyThanCurve(relativePressure, heating, given)
            && (side == FluidSide.Liquid
                ? IsPossibleLiquid(relativePressure, relativeDensity)
                : IsPossibleGas(relativePressure, relativeDensity, point.Y));
    }

    /// <summary>
    /// Whether a gas is thinner than every one in the table at its temperature. Otherwise the formula of a warmer place could
    /// still have the wanted property, at a quite different pressure.
    /// </summary>
    /// <param name="given">Density or entropy of the gas.</param>
    /// <param name="ofThinnest">The same for the gas at the lowest pressure of the table.</param>
    public static bool IsThinnerThanTable(KnownProperty given, double ofThinnest)
    {
        return given.Property == Property.MolarDensity
            ? given.Value < (1 - ErrorOfThinDensity) * ofThinnest
            : given.Value > ofThinnest + ErrorOfThinEntropy;
    }

    /// <summary>Whether a gas is the thinnest one in the table, except for the usual error of a table.</summary>
    /// <inheritdoc cref="IsThinnerThanTable"/>
    public static bool IsAlmostThinnest(KnownProperty given, double ofThinnest) =>
        Math.Abs(given.Value - ofThinnest) <= (given.Property == Property.MolarDensity
            ? ErrorOfThinDensity * ofThinnest
            : ErrorOfThinEntropy);

    /// <summary>
    /// Whether a state close to the curve has a quite different enthalpy than the saturated one. A formula that is used far
    /// outside its place can have the right density and nothing else.
    /// </summary>
    /// <param name="relativePressure">The pressure divided by that on the curve.</param>
    /// <param name="heating">The enthalpy minus that on the curve, in J/mol.</param>
    /// <param name="given">
    /// The property from which the state was found. A wrong density shows itself also in the pressure, but entropy and enthalpy are
    /// wrong together, so a state found from entropy needs the stricter limit.
    /// </param>
    private bool HasOtherEnthalpyThanCurve(double relativePressure, double heating, Property given)
    {
        // Relative to p/rho at the critical point, so 4 is about R·Tc.
        double largestDifference = given == Property.MolarEntropy ? 4 : 8;
        double unit = limits.CriticalPressure / limits.CriticalDensity;
        return Math.Abs(relativePressure - 1) <= LargestErrorBeyondCurve && !(Math.Abs(heating) <= largestDifference * unit);
    }

    /// <summary>
    /// Whether a liquid is not far below the pressure at which it boils. A little below is an error of the pressure, but then it
    /// must be thinner than the saturated liquid. Otherwise pressure and density contradict each other.
    /// </summary>
    private static bool IsPossibleLiquid(double relativePressure, double relativeDensity) =>
        relativePressure >= 1
        || (relativePressure >= 1 - LargestErrorBeyondCurve && relativeDensity <= 1 + LargestErrorBeyondCurve);

    /// <summary>
    /// Whether a gas is not far above the pressure at which it condenses. If it is a little above, it must be denser than the
    /// saturated vapour. And below the critical temperature no gas exists above the critical pressure.
    /// </summary>
    private bool IsPossibleGas(double relativePressure, double relativeDensity, double pressure) =>
        pressure <= limits.CriticalPressure
        && (relativePressure <= 1 + UsualErrorOfPressure
            || (relativePressure <= 1 + LargestErrorBeyondCurve && relativeDensity >= 1 - LargestErrorBeyondCurve));
}
