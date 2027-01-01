using CoolPropSharp.Data;

namespace CoolPropSharp;

/// <summary>What depends on the volume of a fuel gas. It is a part of <see cref="GasQuality"/>.</summary>
/// <remarks>All values belong to the temperature and pressure at which the volume is measured.</remarks>
public sealed record VolumetricGasQuality
{
    private static readonly Lazy<PureFluidModel> s_air = new(
        () => new PureFluidModel(FluidLibrary.Shipped.Find("Air"), PureFluidOptions.Default, FluidLibrary.Shipped));

    private VolumetricGasQuality(GasQuality gas, double compressibility, double compressibilityOfAir)
    {
        ReferenceConditions reference = gas.Reference;
        CompressibilityFactor = compressibility;
        MolarDensity = reference.MeteringPressure
            / (compressibility * gas.Gas.Constant(Property.GasConstant) * reference.MeteringTemperature);
        MassDensity = MolarDensity * gas.Gas.MolarMass;
        RelativeDensity = gas.Gas.MolarMass / s_air.Value.MolarMass * compressibilityOfAir / compressibility;
        GrossHeatingValue = gas.MolarGrossHeatingValue * MolarDensity;
        NetHeatingValue = gas.MolarNetHeatingValue * MolarDensity;
    }

    internal static VolumetricGasQuality OfIdealGas(GasQuality gas) => new(gas, 1, 1);

    /// <exception cref="OutOfRangeException">The gas is partly or completely liquid.</exception>
    internal static VolumetricGasQuality OfRealGas(GasQuality gas)
    {
        (double temperature, double pressure) = (gas.Reference.MeteringTemperature, gas.Reference.MeteringPressure);
        return new VolumetricGasQuality(
            gas,
            Supercompressibility.CompressibilityOfGas(gas.Gas, temperature, pressure),
            Supercompressibility.CompressibilityOfGas(s_air.Value, temperature, pressure));
    }

    /// <summary>Compressibility factor Z of the gas.</summary>
    public double CompressibilityFactor { get; }

    /// <summary>Density of the gas in mol/m³.</summary>
    public double MolarDensity { get; }

    /// <summary>Density of the gas in kg/m³.</summary>
    public double MassDensity { get; }

    /// <summary>Density divided by that of dry air at the same conditions, also called specific gravity.</summary>
    public double RelativeDensity { get; }

    /// <summary>Gross heating value in J/m³.</summary>
    public double GrossHeatingValue { get; }

    /// <summary>Net heating value in J/m³.</summary>
    public double NetHeatingValue { get; }

    /// <summary>
    /// Gross heating value divided by the square root of the relative density, in J/m³. Gases with the same Wobbe index give the
    /// same heat in the same burner.
    /// </summary>
    public double GrossWobbeIndex => GrossHeatingValue / Math.Sqrt(RelativeDensity);

    /// <summary>Net heating value divided by the square root of the relative density, in J/m³.</summary>
    public double NetWobbeIndex => NetHeatingValue / Math.Sqrt(RelativeDensity);
}
