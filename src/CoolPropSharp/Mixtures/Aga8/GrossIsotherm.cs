using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Aga8;

/// <summary>p = rho·R·T·(1 + B·rho + C·rho²) at one temperature, in SI units.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="GasConstant">In J/(mol·K).</param>
/// <param name="Second">B in m³/mol.</param>
/// <param name="Third">C in m⁶/mol².</param>
internal sealed record GrossIsotherm(double Temperature, double GasConstant, double Second, double Third)
{
    private const double CubicMetrePerLitre = 1e-3;

    /// <param name="gas">The gas.</param>
    /// <param name="temperature">In K.</param>
    /// <exception cref="OutOfRangeException">The equation cannot be used at this temperature.</exception>
    public static GrossIsotherm Of(GrossGas gas, double temperature)
    {
        (double second, double third) = gas.VirialsAt(temperature);
        return new GrossIsotherm(
            temperature,
            GrossTables.Published.GasConstant,
            second * CubicMetrePerLitre,
            third * CubicMetrePerLitre * CubicMetrePerLitre);
    }

    /// <summary>
    /// The density in mol/m³ up to which the pressure rises, or infinity. Beyond it the equation does not describe a gas.
    /// </summary>
    private double HighestDensity
    {
        get
        {
            // The slope of the pressure is proportional to 1 + 2·B·rho + 3·C·rho². This is its smallest positive root.
            double discriminant = Second * Second - 3 * Third;
            if (discriminant < 0)
            {
                return double.PositiveInfinity;
            }

            double root = 1 / (Math.Sqrt(discriminant) - Second);
            return root > 0 ? root : double.PositiveInfinity;
        }
    }

    /// <summary>The pressure in Pa.</summary>
    /// <param name="density">In mol/m³.</param>
    /// <exception cref="OutOfRangeException">There is no gas with this density.</exception>
    public double PressureAt(double density) => density >= 0 && density < HighestDensity
        ? Pressure(density)
        : throw NoGas($"a density of {density} mol/m³");

    /// <summary>The density of the gas in mol/m³.</summary>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="OutOfRangeException">There is no gas with this pressure.</exception>
    public double DensityAt(double pressure)
    {
        double idealDensity = pressure / (GasConstant * Temperature);
        double highest = HighestDensity;
        double upper = highest;
        if (double.IsInfinity(highest))
        {
            for (upper = 2 * idealDensity; Pressure(upper) < pressure; upper *= 2)
            {
            }
        }
        else if (Pressure(highest) <= pressure)
        {
            throw NoGas($"a pressure of {pressure} Pa");
        }

        const double RelativeTolerance = 1e-10;
        return RisingFunction.FindRoot(
            rho => (Pressure(rho) - pressure, Slope(rho)), 0, upper, idealDensity, RelativeTolerance * pressure).X;
    }

    private double Pressure(double density) =>
        density * GasConstant * Temperature * (1 + (Second + Third * density) * density);

    private double Slope(double density) =>
        GasConstant * Temperature * (1 + (2 * Second + 3 * Third * density) * density);

    private OutOfRangeException NoGas(InvariantText what) =>
        new($"The GROSS equation has no gas with {what.ToString()} at {Temperature} K.");
}
