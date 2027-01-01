using CoolPropSharp.Numerics;
using static CoolPropSharp.HumidAir.HumidAirConstants;

namespace CoolPropSharp.HumidAir;

/// <summary>
/// The equation of state of a gas at one temperature: p = (R·T/v)·(1 + B/v + C/v²), where v is the molar volume.
/// </summary>
/// <param name="Temperature">T in K.</param>
/// <param name="B">Second virial coefficient in m³/mol.</param>
/// <param name="C">Third virial coefficient in m⁶/mol².</param>
/// <param name="R">Molar gas constant in J/(mol·K).</param>
internal readonly record struct VirialEquation(
    double Temperature, TemperatureFunction B, TemperatureFunction C, double R = GasConstant)
{
    /// <summary>Allowed relative error of the pressure before the last step of the search.</summary>
    private const double PressureTolerance = 1e-9;

    /// <summary>Returns the molar volume in m³/mol of the gas.</summary>
    /// <param name="pressure">In Pa.</param>
    /// <remarks>
    /// The equation often has a second solution, as dense as a liquid. There it has no meaning, since it was made for
    /// gases. A gas is reached from zero density by compression, during which the pressure rises steadily, so the
    /// search ends where the pressure would start to fall.
    /// </remarks>
    /// <exception cref="SolutionNotFoundException">No gas can have this pressure.</exception>
    public double MolarVolumeOfGas(double pressure)
    {
        double idealDensity = pressure / (R * Temperature);
        (double b, double c) = (B.Value, C.Value);

        // Without a maximum of the pressure, B² < 3·C holds. Then 1 + B·rho + C·rho² is never less than 1/4.
        double densest = DensityOfHighestPressure() ?? 4 * idealDensity;
        RisingRoot density = RisingFunction.FindRoot(
            rho => (
                rho * (1 + rho * (b + rho * c)) / idealDensity - 1,
                (1 + rho * (2 * b + 3 * rho * c)) / idealDensity),
            lower: 0,
            upper: densest,
            start: idealDensity,
            PressureTolerance);

        return density.Position == RootPosition.InRange
            ? 1 / density.X
            : throw new SolutionNotFoundException(
                $"At {Temperature} K and {pressure} Pa the equation for humid air has no solution that is a gas.");
    }

    /// <summary>Slope of the pressure with respect to molar volume, in Pa·mol/m³.</summary>
    public double PressurePerVolume(double volume) =>
        -R * Temperature / (volume * volume) * (1 + 2 * B.Value / volume + 3 * C.Value / (volume * volume));

    /// <summary>Slope of the pressure with respect to temperature at constant volume, in Pa/K.</summary>
    public double PressurePerTemperature(double volume) => R / volume * (
        1 + (B.Value + Temperature * B.First) / volume
        + (C.Value + Temperature * C.First) / (volume * volume));

    /// <summary>Enthalpy minus that of the ideal gas at the same temperature, in J/mol.</summary>
    public double ResidualEnthalpy(double volume) => R * Temperature * (
        (B.Value - Temperature * B.First) / volume
        + (C.Value - Temperature * C.First / 2) / (volume * volume));

    /// <summary>
    /// Entropy minus that of the ideal gas at the same temperature and volume, in J/(mol·K).
    /// </summary>
    public double ResidualEntropy(double volume) => -R * (
        (B.Value + Temperature * B.First) / volume
        + (C.Value + Temperature * C.First) / (2 * volume * volume));

    /// <summary>
    /// Heat capacity at constant volume minus that of the ideal gas, in J/(mol·K).
    /// </summary>
    public double ResidualIsochoricHeatCapacity(double volume) => -R * Temperature * (
        (2 * B.First + Temperature * B.Second) / volume
        + (2 * C.First + Temperature * C.Second) / (2 * volume * volume));

    /// <summary>
    /// The lowest density in mol/m³ at which the pressure stops rising: the smallest positive solution of
    /// 1 + 2·B·rho + 3·C·rho² = 0. Null when the pressure rises for ever.
    /// </summary>
    private double? DensityOfHighestPressure()
    {
        double discriminant = B.Value * B.Value - 3 * C.Value;
        if (discriminant < 0)
        {
            return null;
        }

        // This form of the solution loses no digits when C is close to zero.
        double inverse = -B.Value + Math.Sqrt(discriminant);
        return inverse > 0 ? 1 / inverse : null;
    }
}
