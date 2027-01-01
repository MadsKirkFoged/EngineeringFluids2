using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Incompressible;

/// <summary>
/// Values that the official DLL of CoolProp 8.1.0 returns. The liquids were chosen so that every kind of fit occurs.
/// </summary>
[TestClass]
public class RecordedStateTests
{
    private const double Rounding = 1e-12;

    [TestMethod]
    [DataRow("DowQ", 1.0, 400.0, 1e6, 884.4603045588223, 1986.9245663855852, 195230.5431188958, 562.3396590743732)]
    [DataRow("LiqNa", 1.0, 600.0, 1e7, 874.0390711953665, 1301.4997594586955, 425532.0877550824, double.NaN)]
    [DataRow("T72", 1.0, 350.0, 1e5, 1027.4494714615385, 1706.290483076923, 92620.00489756733, 288.37441359916005)]
    [DataRow("PBB", 1.0, 400.0, 2e6, 806.6212059883622, 2289.9198884, 223578.84773151777, double.NaN)]
    [DataRow("AEG", 0.3, 290.0, 3e5, 1046.4097350671577, 3636.4002990522145, -11297.363012941853, -39.39780672775848)]
    [DataRow("LiBr", 0.5, 330.0, 1e5, 1518.4338996454906, 2189.533720467838, 79429.34455218413, 255.1292807564128)]
    [DataRow("MITSW", 0.1, 300.0, 5e6, 1072.426482450173, 3709.610724248202, 29464.26043133301, 83.96866690695236)]
    [DataRow("ZM", 0.4, 280.0, 1e6, 1062.0263087524027, 3516.605376083613, -45999.37826832908, -163.49113835204295)]
    [DataRow("VCA", 0.2, 285.0, 2e5, 1183.9404701701499, 3087.933427419982, -25202.748753557607, -87.47665495608067)]
    [DataRow("MEG", 0.4, 300.0, 101325, 1048.4715917033004, 3546.725843446237, 24199.59848939318, 81.59928873134174)]
    [DataRow("ExampleMelinder", 0.25, 290.0, 1e6, 960.5925480180024, 4043.343966310658, -11928.29028322082, -44.120899293993034)]
    [DataRow("ExampleSecCool", 0.4, 268.15, 1e6, 948.4398223988737, 3630.404054356347, -91207.22303614077, -328.5350991149424)]
    public void Density_heat_capacity_enthalpy_and_entropy_are_those_of_the_original(
        string name, double fraction, double temperature, double pressure,
        double density, double heatCapacity, double enthalpy, double entropy)
    {
        IncompressibleState state = Liquids.Model(name, fraction).At(temperature, pressure);

        Close.AssertAreClose(density, state.MassDensity, Rounding);
        Close.AssertAreClose(heatCapacity, state.MassIsobaricHeatCapacity, Rounding);
        Close.AssertAreClose(enthalpy, state.MassEnthalpy, Rounding);
        Close.AssertAreClose(enthalpy - pressure / density, state.MassInternalEnergy, Rounding);

        // Not given where the original has another zero point by mistake, see 07-A10.6 in docs/DIFFERENCES.md.
        if (!double.IsNaN(entropy))
        {
            Close.AssertAreClose(entropy, state.MassEntropy, Rounding);
        }
    }

    [TestMethod]
    [DataRow("DowQ", 1.0, 400.0, 0.0005832394698161713, 0.10769620689649159)] // exponential
    [DataRow("T72", 1.0, 350.0, 0.0023888671046250263, 0.13267522521111966)] // logarithmic exponential
    [DataRow("PBB", 1.0, 400.0, 0.00210960310539801, 0.1224189636656545)]
    [DataRow("AEG", 0.3, 290.0, 0.002360771544020016, 0.44998719086177597)] // exponential of a polynomial
    [DataRow("LiBr", 0.5, 330.0, 0.0018764027527712014, 0.4763539930504633)]
    [DataRow("LBE", 1.0, 600.0, 0.0017360832000858598, 12.15562960516375)]
    public void Viscosity_and_conductivity_are_those_of_the_original(
        string name, double fraction, double temperature, double viscosity, double conductivity)
    {
        IncompressibleState state = Liquids.Model(name, fraction).At(temperature, 1e6);

        Close.AssertAreClose(viscosity, state.Viscosity, Rounding);
        Close.AssertAreClose(conductivity, state.ThermalConductivity, Rounding);
    }

    [TestMethod]
    [DataRow("DowQ", 1.0, 400.0, 854.6485376576999)] // logarithmic exponential
    [DataRow("LiqNa", 1.0, 600.0, 5.745161097123404)] // exponential
    [DataRow("HC10", 1.0, 350.0, 32080.991154744308)] // exponential of a polynomial
    [DataRow("LiBr", 0.5, 330.0, 4798.290183102106)] // depends on the concentration
    [DataRow("MITSW", 0.1, 300.0, 3317.7297135180033)]
    public void Vapour_pressure_is_that_of_the_original(
        string name, double fraction, double temperature, double pressure)
    {
        IncompressibleState boiling = Liquids.Model(name, fraction)
            .StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);

        Close.AssertAreClose(pressure, boiling.Pressure, Rounding);
        Assert.AreEqual(0, boiling.VapourQuality);
    }

    [TestMethod]
    [DataRow("MEG", 0.4, 249.33714164082545)] // polynomial
    [DataRow("AEG", 0.3, 257.4495509359175)] // exponential of a polynomial
    [DataRow("MITSW", 0.1, 267.03433867520005)]
    [DataRow("ZM", 0.4, 244.2707167984422)]
    public void Freezing_temperature_is_that_of_the_original(string name, double fraction, double temperature) =>
        Close.AssertAreClose(
            temperature, Liquids.Model(name, fraction).Constant(Property.FreezingTemperature), Rounding);

    /// <summary>The setting INCOMP_PREFER_CHEBYSHEV_CALORIC of the original was switched off for these values.</summary>
    [TestMethod]
    public void The_polynomials_of_older_releases_can_still_be_used()
    {
        IncompressibleState state = Liquids.Model("DowQ", useOldFits: true).At(400, 1e6);

        Close.AssertAreClose(884.3769614679442, state.MassDensity, Rounding);
        Close.AssertAreClose(195225.5273973642, state.MassEnthalpy, Rounding);
        Close.AssertAreClose(562.3294433403589, state.MassEntropy, Rounding);
    }

    [TestMethod]
    public void Temperature_is_found_from_enthalpy_entropy_or_density_as_in_the_original()
    {
        IncompressibleModel brine = Liquids.Model("MEG", 0.4);
        double TemperatureFrom(Property property, double value) =>
            brine.StateAt(property, value, Property.Pressure, Liquids.Atmosphere).Temperature;

        Close.AssertAreClose(298.8150827374381, TemperatureFrom(Property.MassEnthalpy, 20_000), Rounding);
        Close.AssertAreClose(301.5591660458051, TemperatureFrom(Property.MassEntropy, 100), Rounding);
        Close.AssertAreClose(296.9675555542808, TemperatureFrom(Property.MassDensity, 1050), Rounding);
    }
}
