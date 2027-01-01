using System.Collections.Immutable;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Dielectric;

/// <summary>The dielectric constant of ordinary water.</summary>
/// <remarks>
/// IAPWS R8-97. It is valid from 238 K to 873 K and up to 1000 MPa, or 600 MPa above 323 K, and extrapolates smoothly to 1200 K. The
/// coefficients are in <c>data/dielectric/water.json</c>.
/// </remarks>
/// <param name="data">The coefficients.</param>
internal sealed class WaterDielectricEquation(DataNode data) : IDielectricEquation
{
    /// <summary>In C²/(J·m). This is the exact value at the time of the release.</summary>
    private const double PermittivityOfVacuum = 1 / (4e-7 * Math.PI * SpeedOfLight * SpeedOfLight);

    /// <summary>In m/s.</summary>
    private const double SpeedOfLight = 299792458;

    private readonly ImmutableArray<double> _factors = data.Numbers("n");
    private readonly ImmutableArray<double> _densityExponents = data.Numbers("i");
    private readonly ImmutableArray<double> _temperatureExponents = data.Numbers("j");
    private readonly double _criticalTemperature = data.Number("critical_temperature");
    private readonly double _criticalDensity = data.Number("critical_mass_density") / data.Number("molar_mass");
    private readonly double _supercooledFactor = data.Number("n_supercooled");
    private readonly double _supercooledTemperature = data.Number("temperature_supercooled");
    private readonly double _supercooledExponent = data.Number("exponent_supercooled");
    private readonly double _minimumTemperature = data.Number("minimum_temperature");
    private readonly double _maximumTemperature = data.Number("maximum_temperature");

    /// <summary>In K·m³/mol.</summary>
    private readonly double _dipoleFactor = data.Number("avogadro_number")
        * data.Number("dipole_moment") * data.Number("dipole_moment")
        / (PermittivityOfVacuum * data.Number("boltzmann_constant"));

    /// <summary>In m³/mol.</summary>
    private readonly double _polarizabilityFactor =
        data.Number("avogadro_number") * data.Number("polarizability") / (3 * PermittivityOfVacuum);

    /// <inheritdoc/>
    public double At(double temperature, double density)
    {
        if (!(temperature >= _minimumTemperature && temperature <= _maximumTemperature))
        {
            throw new OutOfRangeException(
                $"The equation for the dielectric constant of water is valid from {_minimumTemperature} K to {_maximumTemperature} K, "
                + $"not at {temperature} K.");
        }

        double a = _dipoleFactor * density * OrderOfDipoles(temperature, density) / temperature;
        double b = _polarizabilityFactor * density;
        return (1 + a + 5 * b + Math.Sqrt(9 + 2 * a + 18 * b + a * a + 10 * a * b + 9 * b * b)) / (4 - 4 * b);
    }

    /// <summary>The Harris-Alder factor g: how much more the neighbouring molecules point in the same direction than by chance.</summary>
    private double OrderOfDipoles(double temperature, double density)
    {
        double delta = density / _criticalDensity;
        double tau = _criticalTemperature / temperature;
        double g = 1 + _supercooledFactor * delta * Math.Pow(temperature / _supercooledTemperature - 1, _supercooledExponent);
        for (int k = 0; k < _factors.Length; k++)
        {
            g += _factors[k] * Math.Pow(delta, _densityExponents[k]) * Math.Pow(tau, _temperatureExponents[k]);
        }

        return g;
    }
}
