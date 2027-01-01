using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Combustion;

[TestClass]
public class GasQualityTests
{
    private const double Kilojoule = 1000;
    private static readonly double[] s_temperatures = [273.15, 288.15, 293.15, 298.15];

    public static IEnumerable<object[]> StandardValues =>
        File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Combustion", "Iso6976.txt"))
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => line.Split(' '))
            .Select(line => new object[]
            {
                line[0], line.Skip(1).Select(text => double.Parse(text, CultureInfo.InvariantCulture)).ToArray(),
            });

    /// <summary>
    /// The standard has older enthalpies of formation. So its values at 25 °C differ, but the influence of the temperature must be
    /// the same.
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(StandardValues))]
    public void Heating_values_agree_with_ISO_6976(string fluid, double[] expected)
    {
        FluidModel gas = CoolProp.LoadModel(fluid);
        double tolerance = fluid switch
        {
            "CarbonylSulfide" => 0.004,
            "Ammonia" => 0.001,
            _ => 0.0005,
        };
        (double gross, double net) = At(298.15);
        Assert.AreEqual(expected[3], gross, tolerance * expected[3]);

        // The enthalpy of formation shifts both by the same amount.
        Assert.AreEqual(expected[7] - expected[3], net - gross, 0.06);

        for (int i = 0; i < 3; i++)
        {
            // The value of n-butane at 0 °C does not fit to those at the other temperatures.
            if (fluid == "n-Butane" && i == 0)
            {
                continue;
            }

            (double grossHere, double netHere) = At(s_temperatures[i]);
            Assert.AreEqual(expected[i] - expected[3], grossHere - gross, 0.13);
            Assert.AreEqual(expected[i + 4] - expected[7], netHere - net, 0.14);
        }

        (double Gross, double Net) At(double temperature)
        {
            var quality = GasQuality.Of(gas, new ReferenceConditions(temperature, 288.15));
            return (quality.MolarGrossHeatingValue / Kilojoule, quality.MolarNetHeatingValue / Kilojoule);
        }
    }

    /// <summary>The example of ISO 6976:1995, annex D: a natural gas at 15/15 °C.</summary>
    [TestMethod]
    public void The_example_of_ISO_6976_is_reproduced()
    {
        string[] names = ["methane", "ethane", "propane", "n-butane", "isobutane", "n-pentane", "nitrogen", "carbondioxide"];
        var gas = GergModel.Create(
            GergEdition.Gerg2008,
            names,
            new Composition(0.9247, 0.0350, 0.0098, 0.0022, 0.0034, 0.0006, 0.0175, 0.0068));

        var quality = GasQuality.Of(gas, ReferenceConditions.Celsius15And15);

        AssertWithin(919.09e3, quality.MolarGrossHeatingValue, 0.0001);
        AssertWithin(38.87e6, quality.IdealGas.GrossHeatingValue, 0.0002);
        AssertWithin(38.96e6, quality.RealGas.GrossHeatingValue, 0.0002);
        AssertWithin(0.6035, quality.IdealGas.RelativeDensity, 0.0003);
        AssertWithin(0.6046, quality.RealGas.RelativeDensity, 0.0003);
        AssertWithin(0.7409, quality.RealGas.MassDensity, 0.0002);
        AssertWithin(50.04e6, quality.IdealGas.GrossWobbeIndex, 0.0002);
        AssertWithin(0.9977, quality.RealGas.CompressibilityFactor, 0.0001);
    }

    [TestMethod]
    [DataRow("Methane[0.7]&Hydrogen[0.3]")]
    [DataRow("Methane-PengRobinson[0.7]&Hydrogen[0.3]")]
    public void A_mixture_has_the_average_of_its_components(string gas)
    {
        double mixture = CoolProp.Props1SI(gas, "HHVmolar");
        double average = 0.7 * CoolProp.Props1SI("Methane", "HHVmolar") + 0.3 * CoolProp.Props1SI("Hydrogen", "HHVmolar");

        Assert.AreEqual(average, mixture, 1e-9 * average);
    }

    /// <summary>The heating value belongs to the molecules and not to the equation of state.</summary>
    [TestMethod]
    [DataRow("GERG2008::H2S")]
    [DataRow("AGA8DETAIL::hydrogensulfide")]
    [DataRow("PR::HydrogenSulfide")]
    [DataRow("EOSLNG::HydrogenSulfide")]
    [DataRow("HydrogenSulfide-SRK")]
    public void Every_model_has_the_same_heating_value(string fluid)
    {
        double expected = CoolProp.Props1SI("HydrogenSulfide", "LHVmolar");

        Assert.AreEqual(expected, CoolProp.PropsSI("LHVmolar", "T", 300, "P", 1e5, fluid), 1e-9 * expected);
    }

    [TestMethod]
    [DataRow("Nitrogen")]
    [DataRow("Oxygen")]
    [DataRow("CarbonDioxide")]
    [DataRow("SulfurDioxide")]
    [DataRow("Argon")]
    [DataRow("Air")]
    public void What_does_not_burn_has_no_heat(string fluid)
    {
        Assert.AreEqual(0, CoolProp.Props1SI(fluid, "HHVmolar"), 1e-6);
        Assert.AreEqual(0, CoolProp.Props1SI(fluid, "LHVmolar"), 1e-6);
    }

    /// <summary>
    /// The WebBook of NIST has 2533.2 kJ/mol for tetrahydrofuran. The other enthalpies of combustion belong to its enthalpies of
    /// formation of the elements' products, -393.51 and -285.83 kJ/mol.
    /// </summary>
    [TestMethod]
    [DataRow("Tetrahydrofuran", 2533.2)]
    [DataRow("m-Xylene", 8 * 393.51 + 5 * 285.83 + 17.2)]
    [DataRow("p-Xylene", 8 * 393.51 + 5 * 285.83 + 17.9)]
    [DataRow("n-Undecane", 11 * 393.51 + 12 * 285.83 - 270.3)]
    [DataRow("n-Dodecane", 12 * 393.51 + 13 * 285.83 - 290.9)]
    public void Added_enthalpies_of_formation_are_used(string fluid, double expected)
    {
        AssertWithin(expected * Kilojoule, CoolProp.Props1SI(fluid, "HHVmolar"), 0.0002);
    }

    [TestMethod]
    [DataRow("R134a", "the element F")]
    [DataRow("R40", "the element Cl")]
    [DataRow("MM", "the element Si")]
    [DataRow("Deuterium", "the element D")]
    [DataRow("R410A", "formula")]
    [DataRow("PropyleneGlycol", "enthalpy of formation")]
    [DataRow("PR::Methane[0.9]&R32[0.1]", "the element F")]
    public void Fluids_without_a_defined_heating_value_are_refused(string fluid, string reason)
    {
        var error = Assert.ThrowsException<PropertyNotAvailableException>(() => CoolProp.Props1SI(fluid, "HHVmass"));

        StringAssert.Contains(error.Message, reason);
    }

    [TestMethod]
    public void A_liquid_has_a_heating_value_but_no_volume_as_a_gas()
    {
        var quality = GasQuality.Of(CoolProp.LoadModel("n-Hexane"), ReferenceConditions.Celsius15And15);

        Assert.IsTrue(quality.MolarGrossHeatingValue > 0);
        Assert.IsTrue(quality.IdealGas.GrossHeatingValue > 0);
        Assert.ThrowsException<OutOfRangeException>(() => quality.RealGas);
    }

    [TestMethod]
    [DataRow(250)]
    [DataRow(400)]
    [DataRow(double.NaN)]
    public void A_combustion_without_liquid_water_is_refused(double temperature)
    {
        FluidModel methane = CoolProp.LoadModel("Methane");

        Assert.ThrowsException<OutOfRangeException>(
            () => GasQuality.Of(methane, new ReferenceConditions(temperature, 288.15)));
    }

    /// <summary>F_pv = sqrt(Z_b / Z), with Z_b at 60 °F and 14.73 psia.</summary>
    [TestMethod]
    [DataRow("Methane[0.9]&Ethane[0.1]")]
    [DataRow("AGA8DETAIL::Methane[0.9]&Ethane[0.1]")]
    [DataRow("AGA8GROSS::Methane[0.9]&Ethane[0.1]")]
    public void The_supercompressibility_factor_follows_from_two_compressibility_factors(string gas)
    {
        double atBase = CoolProp.PropsSI("Z", "T", 288.7055555555556, "P", 101559.7749, gas);
        double flowing = CoolProp.PropsSI("Z", "T", 300, "P", 5e6, gas);

        Assert.AreEqual(Math.Sqrt(atBase / flowing), CoolProp.PropsSI("FPV", "T", 300, "P", 5e6, gas), 1e-9);
    }

    /// <summary>Mixtures call every dense fluid a liquid. These are far above their critical temperatures of about 210 K.</summary>
    [TestMethod]
    [DataRow("Methane[0.9]&Ethane[0.1]", 250, 1.2e7)]
    [DataRow("GERG2008::Methane[0.9]&Ethane[0.1]", 300, 3e7)]
    [DataRow("PR::Methane[0.9]&Ethane[0.1]", 300, 3e7)]
    public void A_dense_gas_has_a_supercompressibility_factor(string gas, double temperature, double pressure)
    {
        double atBase = CoolProp.PropsSI(
            "Z", "T", Supercompressibility.BaseTemperature, "P", Supercompressibility.BasePressure, gas);
        double flowing = CoolProp.PropsSI("Z", "T", temperature, "P", pressure, gas);

        Assert.AreEqual(Math.Sqrt(atBase / flowing), CoolProp.PropsSI("FPV", "T", temperature, "P", pressure, gas), 1e-12);
    }

    [TestMethod]
    [DataRow("Propane", 300, 5e6)]
    [DataRow("Methane[0.9]&Ethane[0.1]", 110, 1.2e7)]
    [DataRow("Methane[0.9]&Ethane[0.1]", 190, 3e6)]
    [DataRow("SRK::Methane[0.9]&Ethane[0.1]", 150, 5e6)]
    public void A_liquid_has_no_supercompressibility_factor(string fluid, double temperature, double pressure)
    {
        Assert.ThrowsException<OutOfRangeException>(
            () => CoolProp.PropsSI("FPV", "T", temperature, "P", pressure, fluid));
    }

    [TestMethod]
    public void A_mixture_that_is_liquid_at_the_conditions_of_the_volume_has_no_volume_as_a_gas()
    {
        var quality = GasQuality.Of(CoolProp.LoadModel("n-Hexane[0.5]&n-Heptane[0.5]"), ReferenceConditions.Celsius15And15);

        Assert.ThrowsException<OutOfRangeException>(() => quality.RealGas);
    }

    [TestMethod]
    public void The_arguments_of_a_constant_can_be_swapped()
    {
        Assert.AreEqual(CoolProp.Props1SI("Methane", "HHVmass"), CoolProp.Props1SI("HHVmass", "Methane"));
        Assert.ThrowsException<UnknownPropertyException>(() => CoolProp.Props1SI("Methane", "FPV"));
    }

    private static void AssertWithin(double expected, double actual, double tolerance) =>
        Assert.AreEqual(expected, actual, tolerance * Math.Abs(expected));
}
