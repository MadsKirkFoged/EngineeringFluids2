using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Aga8;

/// <summary>The GROSS equation. The check values are those in the programs of NIST, https://github.com/usnistgov/AGA8.</summary>
[TestClass]
public class Aga8GrossModelTests
{
    // Of the gas with all components, at 25/0 °C.
    private const double HeatingValue = 41.37676728724603e6;
    private const double RelativeDensity = 0.7112387718599272;
    private const double Nitrogen = 0.02;
    private const double CarbonDioxide = 0.06;

    private static readonly ReferenceConditions s_reference = ReferenceConditions.Celsius25And0;

    private static readonly Aga8GrossModel s_fromComposition = Aga8GrossModel.Create(
        Aga8DetailModel.AllComponents, Aga8PublishedStateTests.GasWithAllComponents, checkLimits: false);

    [TestMethod]
    public void The_density_from_the_composition_has_the_check_value()
    {
        Aga8GrossState state = s_fromComposition.StateAt(Property.Temperature, 300, Property.Pressure, 1e7, Phase.Gas);

        AssertClose(5117.641317088482, state.MolarDensity);
        AssertClose(0.7833795701012788, state[Property.CompressibilityFactor]);
    }

    [TestMethod]
    public void Method_1_has_the_check_value()
    {
        var gas = Aga8GrossModel.FromHeatingValue(HeatingValue, RelativeDensity, CarbonDioxide, s_reference);

        AssertClose(5144.374668159809, DensityAt300Kelvin(gas));
        AssertClose(HeatingValue, gas.HeatingValueAt(s_reference));
        AssertClose(RelativeDensity, gas.RelativeDensityAt(s_reference));
    }

    [TestMethod]
    public void Method_2_has_the_check_value()
    {
        var gas = Aga8GrossModel.FromNitrogen(RelativeDensity, Nitrogen, CarbonDioxide, s_reference);

        AssertClose(5197.833636353455, DensityAt300Kelvin(gas));
        AssertClose(42.15440903329388e6, gas.HeatingValueAt(s_reference));
    }

    /// <summary>
    /// For the ratio of a gas to air, the programs calculate the compressibility factor with both virial coefficients, although
    /// methods 1 and 2 use only the second one. The results differ by 4E-6.
    /// </summary>
    [TestMethod]
    public void The_relative_density_from_the_composition_has_the_check_value()
    {
        const double MolarMassOfAir = 0.0289625;
        double compressibility = s_fromComposition.StateAt(
            Property.Temperature, 273.15, Property.Pressure, 101325, Phase.Gas)[Property.CompressibilityFactor];
        double secondOfAir = -0.12527 + 0.000591 * 273.15 - 6.62e-7 * 273.15 * 273.15;
        double compressibilityOfAir = 1 + secondOfAir * 101.325 / (8.31451 * 273.15);

        AssertClose(RelativeDensity, s_fromComposition.MolarMass / MolarMassOfAir * compressibilityOfAir / compressibility);
        Assert.AreEqual(RelativeDensity, s_fromComposition.RelativeDensityAt(s_reference), 4e-6);
        Assert.AreEqual(HeatingValue, s_fromComposition.HeatingValueAt(s_reference), 4e-6 * HeatingValue);
    }

    /// <summary>The same gas must result, whatever the conditions are at which it was measured.</summary>
    [TestMethod]
    public void Other_reference_conditions_lead_to_the_same_gas()
    {
        var expected = Aga8GrossModel.FromNitrogen(0.62, 0.01, 0.02, s_reference);
        ReferenceConditions american = ReferenceConditions.Fahrenheit60And60;

        var gas = Aga8GrossModel.FromHeatingValue(
            expected.HeatingValueAt(american), expected.RelativeDensityAt(american), 0.02, american);

        Assert.AreEqual(0.01, gas.Nitrogen, 1e-10);
        AssertClose(DensityAt300Kelvin(expected), DensityAt300Kelvin(gas));
    }

    [TestMethod]
    [DataRow(270, 5e6, 0.0015)]
    [DataRow(300, 5e6, 0.001)]
    [DataRow(330, 1e7, 0.001)]
    public void The_density_of_a_pipeline_gas_agrees_with_GERG_2008(double temperature, double pressure, double tolerance)
    {
        string[] names = ["methane", "ethane", "propane", "nitrogen", "carbondioxide"];
        var composition = new Composition(0.93, 0.04, 0.01, 0.01, 0.01);

        double density = Aga8GrossModel.Create(names, composition)
            .StateAt(Property.Temperature, temperature, Property.Pressure, pressure).MolarDensity;

        double expected = GergModel.Create(GergEdition.Gerg2008, names, composition)
            .StateAt(Property.Temperature, temperature, Property.Pressure, pressure).MolarDensity;
        Assert.AreEqual(expected, density, tolerance * expected);
    }

    [TestMethod]
    public void Temperature_and_density_lead_to_the_same_state()
    {
        var gas = Aga8GrossModel.FromNitrogen(0.62, 0.01, 0.02, s_reference);
        Aga8GrossState expected = gas.StateAt(Property.Temperature, 290, Property.Pressure, 8e6);

        AssertClose(8e6, gas.StateAt(Property.Temperature, 290, Property.MolarDensity, expected.MolarDensity).Pressure);
        AssertClose(8e6, gas.StateAt(Property.MassDensity, expected.MassDensity, Property.Temperature, 290).Pressure);
    }

    [TestMethod]
    [DataRow(260, 5e6)]
    [DataRow(340, 5e6)]
    [DataRow(300, 1.3e7)]
    public void Conditions_outside_of_the_range_are_refused(double temperature, double pressure)
    {
        var gas = Aga8GrossModel.FromNitrogen(0.62, 0.01, 0.02, s_reference);

        Assert.ThrowsException<OutOfRangeException>(
            () => gas.StateAt(Property.Temperature, temperature, Property.Pressure, pressure));
    }

    [TestMethod]
    public void Unusual_gases_are_refused()
    {
        Refuse(() => Aga8GrossModel.Create(["methane", "hydrogensulfide"], new Composition(0.9, 0.1)));
        Refuse(() => Aga8GrossModel.Create(["nitrogen"], new Composition(1), checkLimits: false));
        Refuse(() => Aga8GrossModel.FromNitrogen(0.95, 0.01, 0.02, s_reference));
        Refuse(() => Aga8GrossModel.FromHeatingValue(40e6, 1.2, 0.02, s_reference));
        Refuse(() => Aga8GrossModel.FromHeatingValue(double.NaN, 0.6, 0.02, s_reference));

        static void Refuse(Func<Aga8GrossModel> create) => Assert.ThrowsException<OutOfRangeException>(create);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void A_component_that_is_named_twice_is_refused(bool checkLimits)
    {
        var error = Assert.ThrowsException<UnknownFluidException>(
            () => Aga8GrossModel.Create(["methane", "CH4", "nitrogen"], new Composition(0.5, 0.45, 0.05), checkLimits));

        StringAssert.Contains(error.Message, "methane is in the mixture twice");
    }

    [TestMethod]
    public void A_gas_that_condenses_is_refused()
    {
        var gas = Aga8GrossModel.Create(["methane", "n-butane"], new Composition(0.95, 0.05), checkLimits: false);

        var error = Assert.ThrowsException<OutOfRangeException>(
            () => gas.StateAt(Property.Temperature, 265, Property.Pressure, 4e6));

        StringAssert.Contains(error.Message, "liquid and vapour");
    }

    [TestMethod]
    public void Only_the_density_is_known()
    {
        const string Gas = "AGA8GROSS::Methane[0.95]&Ethane[0.05]";

        Assert.IsTrue(CoolProp.PropsSI("D", "T", 300, "P", 5e6, Gas) > 0);
        Assert.ThrowsException<PropertyNotAvailableException>(() => CoolProp.PropsSI("H", "T", 300, "P", 5e6, Gas));
        Assert.ThrowsException<UnsupportedInputException>(() => CoolProp.PropsSI("T", "P", 5e6, "H", 1e5, Gas));
    }

    private static double DensityAt300Kelvin(Aga8GrossModel gas) =>
        gas.StateAt(Property.Temperature, 300, Property.Pressure, 1e7).MolarDensity;

    private static void AssertClose(double expected, double actual) =>
        Assert.AreEqual(expected, actual, 1e-12 * Math.Abs(expected));
}
