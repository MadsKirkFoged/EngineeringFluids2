using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>Which of two densities is wanted where a mixture can be a gas as well as a liquid.</summary>
internal enum Side
{
    Gas,
    Liquid,
}

/// <summary>
/// The result of a search for the density that belongs to a pressure, which starts at one end of the pressure curve. A few
/// points of the curve are enough for it, but it does not always decide the question.
/// </summary>
/// <remarks>
/// Newton's method starts from a gas that is thinner, or from a liquid that is denser than the wanted one. On these two branches
/// the pressure curve is bent in such a way that every step stays on the same side of the solution, and that the slope falls
/// from step to step. If this is not so, the curve has another shape than expected, and nothing is known: every value is empty.
/// </remarks>
/// <param name="Density">In mol/m³, or null if none was found.</param>
/// <param name="Ends">Whether the branch is known to end before it reaches the pressure.</param>
/// <param name="LastPressure">
/// In Pa. If the branch ends, it does so close to this pressure: that of a gas not below it, that of a liquid not above it.
/// </param>
/// <param name="IsCertain">
/// Whether the curve kept its bend on the whole way. Then the density lies on the branch where the search began. Otherwise it can
/// belong to a ripple of the equation between gas and liquid: good enough for a trial phase, but not for the mixture itself.
/// </param>
internal readonly record struct DensityApproach(double? Density, bool Ends, double LastPressure, bool IsCertain)
{
    /// <summary>Searches from one side.</summary>
    /// <param name="side">Where to start.</param>
    /// <param name="mixture">The equation for the composition.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public static DensityApproach From(Side side, IMixtureAtComposition mixture, double temperature, double pressure) =>
        From(side, mixture, mixture.Equation.AtTemperature(temperature), pressure);

    /// <summary>The same as the other method, for a caller that needs the equation at this temperature several times.</summary>
    /// <param name="side">Where to start.</param>
    /// <param name="mixture">The equation for the composition.</param>
    /// <param name="pressures">The same equation at the temperature.</param>
    /// <param name="pressure">In Pa.</param>
    public static DensityApproach From(
        Side side, IMixtureAtComposition mixture, EquationAtTemperature pressures, double pressure)
    {
        const double Tolerance = 1e-9; // relative error of the pressure
        const double Rounding = 1e-11;
        const int MaximumSteps = 40;
        const double ThinGas = 0.5;
        double idealSlope = mixture.Equation.GasConstant * pressures.Temperature;
        double density = side == Side.Gas
            ? pressure / idealSlope
            : CompressedLiquidDensity(mixture, pressures, pressure);
        (double lastDensity, PressureAndSlopes last) = (density, default);

        // At high pressure, an ideal gas would be as dense as a liquid, and nobody knows on which branch the search begins.
        bool keepsBend = side == Side.Liquid || density < ThinGas * mixture.DensityBetweenGasAndLiquid;
        for (int i = 0; i < MaximumSteps; i++)
        {
            PressureAndSlopes p = pressures.PressureAt(density);
            keepsBend = keepsBend && (i == 0 || KeepsBend(last, p, density - lastDensity));
            if (i > 0 && keepsBend && TurnsBefore(side, p, pressure))
            {
                return new DensityApproach(null, Ends: true, p.Pressure, IsCertain: true);
            }

            double difference = p.Pressure - pressure;
            double step = -difference / p.First;
            bool isFlatter = i == 0 || p.First <= last.First * (1 + Tolerance);
            if (p.First <= 0 || !isFlatter || (side == Side.Gas && !IsGasLike(p, density, idealSlope)))
            {
                return default;
            }

            if (Math.Abs(difference) <= Tolerance * pressure || Math.Abs(step) <= Rounding * density)
            {
                return new DensityApproach(density + step, Ends: false, pressure, keepsBend);
            }

            if (!IsOnRightSide(side, p, pressure))
            {
                return default;
            }

            (lastDensity, last) = (density, p);
            density += Shorten(step, p);
        }

        return default;
    }

    /// <summary>
    /// Whether a further step leads towards the solution. A gas whose pressure rises faster and faster is approached from the
    /// other side.
    /// </summary>
    private static bool IsOnRightSide(Side side, PressureAndSlopes p, double pressure)
    {
        bool isBentUp = p.Second > 0;
        return side == Side.Liquid || isBentUp ? p.Pressure > pressure && isBentUp : p.Pressure < pressure;
    }

    /// <summary>
    /// Whether the slope has changed its sign before the pressure was reached. A curve that is bent in one way lies on one side
    /// of its tangents, so the pressure was not missed in between if the curve <see cref="KeepsBend"/>.
    /// </summary>
    private static bool TurnsBefore(Side side, PressureAndSlopes p, double pressure)
    {
        bool isBentAsExpected = p.Second > 0 == (side == Side.Liquid);
        return p.First <= 0 && isBentAsExpected && IsOnRightSide(side, p, pressure);
    }

    /// <summary>
    /// Whether the slope changes between two points as their bends say. Multi-fluid equations have ripples between gas and
    /// liquid, and a long step can lead over one of them to another place with a similar bend.
    /// </summary>
    private static bool KeepsBend(PressureAndSlopes last, PressureAndSlopes p, double distance)
    {
        const double LargestDeviation = 0.3;
        const double Rounding = 1e-6;
        double change = p.First - last.First;
        if (Math.Abs(change) < Rounding * last.First)
        {
            return true;
        }

        double bend = change / distance;
        double expected = (p.Second + last.Second) / 2;
        return Math.Abs(bend / expected - 1) < LargestDeviation && last.Second * p.Second > 0;
    }

    /// <summary>
    /// If the curve keeps its bend, it turns at some distance. A longer step would only lead past this point, and perhaps into
    /// another branch.
    /// </summary>
    private static double Shorten(double step, PressureAndSlopes p)
    {
        const double JustBeyond = 1.2;
        double longest = JustBeyond * Math.Abs(p.First / p.Second);
        return Math.Clamp(step, -longest, longest);
    }

    /// <summary>
    /// Whether the pressure of a gas could rise like this. If its curve is bent down from zero density on, a line from there
    /// is steeper than the curve. If it is bent up, it is still not much steeper than that of an ideal gas. Between gas and
    /// liquid, multi-fluid equations have a slope that is larger by orders of magnitude.
    /// </summary>
    private static bool IsGasLike(PressureAndSlopes p, double density, double idealSlope)
    {
        const double Rounding = 1e-9;
        const double SteepestGas = 10; // times the slope of an ideal gas
        double steepest = p.Second > 0 ? SteepestGas * idealSlope : p.Pressure / density * (1 + Rounding);
        return p.First <= steepest;
    }

    /// <summary>A density at which a liquid has a higher pressure than the wanted one.</summary>
    private static double CompressedLiquidDensity(
        IMixtureAtComposition mixture, EquationAtTemperature pressures, double pressure)
    {
        const double UsualLiquid = 3; // times the density between gas and liquid
        const double Compression = 1.1;
        double density = UsualLiquid * mixture.DensityBetweenGasAndLiquid;
        while (density < mixture.HighestDensity && pressures.PressureAt(density).Pressure < pressure)
        {
            density *= Compression;
        }

        return Math.Min(density, mixture.HighestDensity);
    }
}
