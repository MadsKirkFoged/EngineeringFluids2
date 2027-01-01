using System.Collections.Immutable;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Transport;

namespace CoolPropSharp.Mixtures.AmmoniaWater;

/// <summary>
/// The thermal conductivity of liquid mixtures of ammonia and water: the average of the pure liquids at the same temperature and
/// pressure, weighted with the mole fractions, plus a difference that was fitted to measurements.
/// </summary>
/// <remarks>
/// <para>
/// F. N. Shamsetdinov et al., Int. J. Refrig. 36 (2013) 1347, for all compositions from 278 K to 356 K and up to 20 MPa. The authors
/// state an average deviation of 2.6 % from their measurements.
/// </para>
/// <para>
/// Below its boiling pressure, pure ammonia is a gas, and the average jumps down to a third of its value. The equation makes up for
/// it with a pole at 0.101 MPa, the only such pressure with measurements, and is wrong between. The conductivity of a liquid hardly
/// depends on such small changes of the pressure. So a lower pressure counts as the next one with measurements, 1.115 MPa, and
/// ammonia that would be a gas there counts as saturated liquid. The average deviation at 0.101 MPa is 2.4 % then.
/// </para>
/// </remarks>
/// <param name="ammonia">The model of pure ammonia.</param>
/// <param name="water">The model of pure water.</param>
/// <param name="indexOfAmmonia">The position of ammonia in a composition.</param>
internal sealed class AmmoniaWaterLiquidConductivity(
    Lazy<PureFluidModel> ammonia, Lazy<PureFluidModel> water, int indexOfAmmonia)
{
    private const double Megapascal = 1e6;

    private static readonly Lazy<Coefficients> s_coefficients =
        new(() => Coefficients.Read(CoefficientFile.Read("ammonia-water-conductivity")));

    /// <summary>Returns the conductivity in W/(m·K).</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="composition">The mole fractions.</param>
    /// <exception cref="OutOfRangeException">There are no measurements under this condition.</exception>
    public double At(double temperature, double pressure, Composition composition)
    {
        Coefficients c = s_coefficients.Value;
        if (temperature < c.LowestTemperature || temperature > c.HighestTemperature
            || pressure > c.HighestPressure * Megapascal)
        {
            throw new OutOfRangeException(
                $"The thermal conductivity of liquid ammonia and water is only known from {c.LowestTemperature} K to "
                + $"{c.HighestTemperature} K and up to {c.HighestPressure} MPa, but this state is at {temperature} K and "
                + $"{pressure / Megapascal} MPa.");
        }

        double effective = Math.Max(pressure, c.LowestPressure * Megapascal);
        double x = composition[indexOfAmmonia];
        return x * LiquidConductivity(ammonia.Value, temperature, effective)
            + (1 - x) * LiquidConductivity(water.Value, temperature, effective)
            + c.DifferenceAt(temperature, effective / Megapascal, x);
    }

    private static double LiquidConductivity(PureFluidModel fluid, double temperature, double pressure)
    {
        PureFluidState saturated = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);
        return pressure > saturated.Pressure
            ? fluid.StateAt(Property.Temperature, temperature, Property.Pressure, pressure).ThermalConductivity
            : saturated.ThermalConductivity;
    }

    /// <summary>The numbers of the publication, with its symbols. Pressures are in MPa.</summary>
    private sealed record Coefficients(
        ImmutableArray<double> A0,
        ImmutableArray<double> A1,
        double AConstant,
        double AFactor,
        double AExponent,
        double B,
        double ReferencePressure)
    {
        public required double LowestTemperature { get; init; }

        public required double HighestTemperature { get; init; }

        public required double LowestPressure { get; init; }

        public required double HighestPressure { get; init; }

        public static Coefficients Read(DataNode file) => new(
            file.Numbers("A0"),
            file.Numbers("A1"),
            file.Number("A_constant"),
            file.Number("A_factor"),
            file.Number("A_exponent"),
            file.Number("B"),
            file.Number("p0"))
        {
            LowestTemperature = file.Number("lowest_temperature"),
            HighestTemperature = file.Number("highest_temperature"),
            LowestPressure = file.Number("lowest_pressure"),
            HighestPressure = file.Number("highest_pressure"),
        };

        /// <summary>The difference from the average of the pure liquids in W/(m·K).</summary>
        /// <param name="temperature">In K.</param>
        /// <param name="pressure">In MPa.</param>
        /// <param name="x">Mole fraction of ammonia.</param>
        public double DifferenceAt(double temperature, double pressure, double x)
        {
            double symmetric = A0[0] + temperature * (A0[1] + temperature * A0[2]);
            double asymmetric = A1[0] + temperature * A1[1];
            double a = AConstant + AFactor * x * Math.Pow(temperature, AExponent);
            return x * (1 - x) * (symmetric + asymmetric * (1 - 2 * x))
                * (1 - a * Math.Log((B + pressure) / (B + ReferencePressure)));
        }
    }
}
