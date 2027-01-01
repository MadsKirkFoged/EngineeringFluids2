using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Dielectric;

/// <summary>The dielectric constant of a fluid whose molecules have no dipole moment, or a very small one.</summary>
/// <remarks>
/// A. H. Harvey and E. W. Lemmon, Int. J. Thermophys. 26 (2005) 31, equations 5 and 6. The coefficients are in
/// <c>data/dielectric/nonpolar-fluids.json</c>.
/// </remarks>
internal sealed class NonpolarDielectricEquation : IDielectricEquation
{
    /// <summary>The published coefficients need the density in mol/cm³.</summary>
    private const double CubicMetrePerCubicCentimetre = 1e-6;

    private readonly string _name;
    private readonly bool _isKirkwood;
    private readonly double _referenceTemperature;
    private readonly double _minimumTemperature;
    private readonly (double AtReference, double Slope) _a;
    private readonly (double AtReference, double Slope) _b;
    private readonly (double AtReference, double Slope) _c;
    private readonly double _dipoleTerm;
    private readonly double _exponent;

    /// <param name="fluid">The coefficients of a fluid.</param>
    /// <param name="referenceTemperature">In K, the same for all fluids.</param>
    public NonpolarDielectricEquation(DataNode fluid, double referenceTemperature)
    {
        _name = fluid.Text("name");
        _isKirkwood = fluid.Text("polarization") switch
        {
            "kirkwood" => true,
            "clausius_mossotti" => false,
            _ => throw fluid.Error("Unknown kind of polarization"),
        };
        _referenceTemperature = referenceTemperature;
        _minimumTemperature = fluid.OptionalNumber("minimum_temperature") ?? 0;
        _a = Pair("a");
        _b = Pair("b");
        _c = Pair("c");
        _dipoleTerm = fluid.Number("a_mu");
        _exponent = fluid.Number("d");

        (double, double) Pair(string name) => (fluid.Numbers(name)[0], fluid.Numbers(name)[1]);
    }

    /// <inheritdoc/>
    public double At(double temperature, double density)
    {
        if (temperature < _minimumTemperature)
        {
            throw CannotBeExtrapolated(temperature, density);
        }

        double rho = density * CubicMetrePerCubicCentimetre;
        double cold = _referenceTemperature / temperature - 1;
        double a = _a.AtReference + _a.Slope * (temperature / _referenceTemperature - 1) + _dipoleTerm / temperature;
        double b = _b.AtReference + _b.Slope * cold;
        double c = (_c.AtReference + _c.Slope * cold) * Math.Pow(rho, _exponent);

        // More molecules in the same volume are always polarized more. Far outside of the measurements the last term is too strong.
        double slope = a + 2 * b * rho + (_exponent + 1) * c;
        if (!(slope > 0))
        {
            throw CannotBeExtrapolated(temperature, density);
        }

        double polarization = (a + b * rho + c) * rho;
        return _isKirkwood
            ? Polarization.SolveKirkwood(polarization)
            : Polarization.SolveClausiusMossotti(polarization);
    }

    private OutOfRangeException CannotBeExtrapolated(double temperature, double density) => new(
        $"The equation for the dielectric constant of {_name} cannot be extrapolated to {temperature} K and {density} mol/m³.");
}
