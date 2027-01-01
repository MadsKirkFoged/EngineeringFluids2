using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Incompressible;

/// <summary>What is refused, and whether the message says why.</summary>
[TestClass]
public class LimitTests
{
    [TestMethod]
    public void A_brine_below_its_freezing_point_is_reported_as_frozen() =>
        AssertIsOutOfRange(
            () => Liquids.Model("MEG", 0.4).At(240, 1e5),
            "MEG with 40 % by mass is frozen at 240 K. It freezes at 249.33714 K.");

    [TestMethod]
    public void A_liquid_above_its_highest_temperature_is_reported_as_too_hot() =>
        AssertIsOutOfRange(
            () => Liquids.Model("MEG", 0.4).At(480, 1e5),
            "480 K is too hot for MEG with 40 % by mass. Its data end at 373.15 K.");

    [TestMethod]
    public void A_liquid_below_its_lowest_temperature_is_reported_as_too_cold() =>
        AssertIsOutOfRange(
            () => Liquids.Model("DowQ").At(200, 1e5), "200 K is too cold for DowQ. Its data begin at 238.15 K.");

    [TestMethod]
    public void A_liquid_below_its_vapour_pressure_is_reported_as_boiling() =>
        AssertIsOutOfRange(() => Liquids.Model("DowQ").At(600, 1e5), "it boils below 288171.");

    [TestMethod]
    public void The_limits_themselves_are_allowed()
    {
        IncompressibleModel brine = Liquids.Model("MEG", 0.4);
        double freezing = brine.Constant(Property.FreezingTemperature);

        Assert.AreEqual(freezing, brine.At(freezing, 0).Temperature);
        Assert.AreEqual(373.15, brine.At(373.15, 1e5).Temperature);
        Assert.ThrowsException<OutOfRangeException>(() => brine.At(freezing - 1e-8, 1e5));
        Assert.ThrowsException<OutOfRangeException>(() => brine.At(373.15 + 1e-8, 1e5));
    }

    /// <summary>
    /// -50 + 273.15 is 223.14999999999998, less than the lowest temperature of 223.15 K. HC50 has 1378 kg/m3 there, according to the
    /// technical data sheet of Dynalene HC, revision 1 of 2020.
    /// </summary>
    [TestMethod]
    public void A_rounding_error_does_not_matter_at_the_ends_of_the_range()
    {
        Assert.AreEqual(1378, Liquids.Model("HC50").At(-50 + 273.15, 1e5).MassDensity, 0.5);

        IncompressibleModel brine = Liquids.Model("MEG", 0.4);
        double freezing = brine.Constant(Property.FreezingTemperature);
        double atEnd = brine.At(freezing, 1e5).MassDensity;
        Assert.AreEqual(atEnd, brine.At(freezing - 5e-10, 1e5).MassDensity, 1e-9);
        Assert.AreEqual(373.15, brine.At(373.15 + 5e-10, 1e5).Temperature, 1e-9);
    }

    /// <summary>
    /// The vapour pressure of T66 starts at 70 °C, which is 343.15 K, with 0.011 kPa according to the data of its manufacturer.
    /// </summary>
    [TestMethod]
    public void The_vapour_pressure_is_known_at_its_first_temperature()
    {
        IncompressibleModel oil = Liquids.Model("T66");

        Assert.AreEqual(11, oil.StateAt(Property.Temperature, 343.15, Property.MolarQuality, 0).Pressure, 0.5);
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => oil.StateAt(Property.Temperature, 343.15 - 1e-8, Property.MolarQuality, 0));
    }

    [TestMethod]
    public void The_message_about_a_missing_concentration_explains_how_to_give_it() =>
        AssertIsOutOfRange(
            () => IncompressibleLiquid.Find("MEG").CreateModel(),
            "There are no data of MEG without a concentration. The concentration must be between 0 % and 60 %, for "
            + "example 'INCOMP::MEG[0.3]'.");

    [TestMethod]
    [DataRow("INCOMP::MEG", "no data of MEG with 100 % by mass")]
    [DataRow("INCOMP::MEG", "The text 'INCOMP::MEG' means 100 %.")]
    [DataRow("INCOMP::MEG[]", "no data of MEG without a concentration")]
    [DataRow("INCOMP::MEG[0.7]", "no data of MEG with 70 % by mass")]
    public void A_text_with_a_missing_or_impossible_concentration_is_refused(string fluid, string partOfMessage) =>
        AssertIsOutOfRange(() => CoolProp.PropsSI("D", "T", 300, "P", 1e5, fluid), partOfMessage);

    /// <summary>The density is from the DLL of CoolProp 8.1.0.</summary>
    [TestMethod]
    public void A_text_without_a_concentration_means_the_undiluted_product() =>
        Assert.AreEqual(1339.8420740557215, CoolProp.PropsSI("D", "T", 320, "P", 1e6, "INCOMP::AKF"), 1e-9);

    [TestMethod]
    [DataRow(0.8)]
    [DataRow(-0.1)]
    [DataRow(double.NaN)]
    public void A_concentration_outside_of_the_range_is_refused_at_once(double fraction) =>
        AssertIsOutOfRange(() => Liquids.Model("MEG", fraction), "between 0 % and 60 %");

    [TestMethod]
    public void The_message_tells_when_the_concentration_is_by_volume() =>
        AssertIsOutOfRange(() => Liquids.Model("AEG", 0.9), "AEG with 90 % by volume");

    [TestMethod]
    [DataRow("INCOMP::MEG")]
    [DataRow("INCOMP::MEG[]")]
    public void A_text_without_a_concentration_is_enough_to_ask_for_the_limits(string fluid)
    {
        FluidModel brine = CoolProp.LoadModel(fluid);

        Assert.AreEqual(173.15, brine.Constant(Property.MinimumTemperature));
        Assert.AreEqual(373.15, brine.Constant(Property.MaximumTemperature));
        Assert.AreEqual(0, brine.Constant(Property.MinimumFraction));
        Assert.AreEqual(0.6, brine.Constant(Property.MaximumFraction));
        AssertIsOutOfRange(() => brine.Constant(Property.FreezingTemperature), "between 0 % and 60 %");
    }

    [TestMethod]
    [DataRow("INCOMP::EthyleneGlycol", "'MEG' (Ethylene Glycol - aq)")]
    [DataRow("INCOMP::Propylene Glycol", "'MPG' (Propylene Glycol - aq)")]
    [DataRow("INCOMP::NaCl", "'MNA' (Sodium Chloride (NaCl) - aq)")]
    [DataRow("INCOMP::meg", "'MEG' (Ethylene Glycol - aq)")]
    [DataRow("MEG", "'INCOMP::MEG[0.3]'")]
    [DataRow("MEG[0.3]", "'INCOMP::MEG[0.3]'")]
    [DataRow("DowQ", "'INCOMP::DowQ'")]
    [DataRow("HumidAir", "CoolProp.HAPropsSI")]
    public void The_message_about_an_unknown_name_leads_to_the_right_one(string fluid, string hint)
    {
        var error = Assert.ThrowsException<UnknownFluidException>(() => CoolProp.LoadModel(fluid));
        StringAssert.Contains(error.Message, hint);
    }

    [TestMethod]
    [DataRow(Property.MassEnthalpy, -1e6, "The liquid freezes at 249.34 K")]
    [DataRow(Property.MassEnthalpy, 1e6, "too hot")]
    [DataRow(Property.MassEntropy, -1e4, "The liquid freezes at 249.34 K")]
    [DataRow(Property.MassEntropy, 1e4, "too hot")]
    [DataRow(Property.MassDensity, 1200.0, "The liquid freezes at 249.34 K")]
    [DataRow(Property.MassDensity, 900.0, "too hot")]
    public void An_impossible_value_is_refused_with_the_reason(Property property, double value, string reason) =>
        AssertIsOutOfRange(
            () => Liquids.Model("MEG", 0.4).StateAt(property, value, Property.Pressure, 1e5), reason);

    [TestMethod]
    [DataRow(300.0, -1.0)]
    [DataRow(300.0, double.NaN)]
    [DataRow(double.PositiveInfinity, 1e5)]
    public void Impossible_numbers_are_refused(double temperature, double pressure) =>
        Assert.ThrowsException<OutOfRangeException>(() => Liquids.Model("DowQ").At(temperature, pressure));

    [TestMethod]
    public void Other_pairs_of_properties_are_refused_with_the_possible_ones()
    {
        var error = Assert.ThrowsException<UnsupportedInputException>(
            () => Liquids.Model("DowQ").StateAt(Property.MassEnthalpy, 1e5, Property.MassEntropy, 300));

        StringAssert.Contains(error.Message, "needs the pressure and one of temperature");
    }

    [TestMethod]
    public void Vapour_and_imposed_phases_are_refused()
    {
        IncompressibleModel oil = Liquids.Model("DowQ");

        Assert.ThrowsException<UnsupportedInputException>(
            () => oil.StateAt(Property.Temperature, 400, Property.MolarQuality, 1));
        Assert.ThrowsException<UnsupportedInputException>(
            () => oil.StateAt(Property.Temperature, 400, Property.Pressure, 1e6, Phase.Liquid));
    }

    [TestMethod]
    public void The_vapour_pressure_is_refused_where_its_fit_is_not_valid()
    {
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => Liquids.Model("DowQ").StateAt(Property.Temperature, 393.14, Property.MolarQuality, 0));
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => Liquids.Model("MEG", 0.4).StateAt(Property.Temperature, 300, Property.MolarQuality, 0));
    }

    [TestMethod]
    public void Properties_that_the_data_do_not_contain_are_refused()
    {
        IncompressibleState acetone = Liquids.Model("Acetone").At(300, 1e6);

        Assert.ThrowsException<PropertyNotAvailableException>(() => acetone.Viscosity);
        Assert.ThrowsException<PropertyNotAvailableException>(() => acetone[Property.PrandtlNumber]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => acetone.MolarDensity);
        Assert.ThrowsException<PropertyNotAvailableException>(() => acetone[Property.MolarEnthalpy]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => acetone[Property.SpeedOfSound]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => acetone[Property.MolarMass]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => acetone[Property.FreezingTemperature]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => acetone[Property.MolarQuality]);
        Assert.IsNull(acetone.VapourQuality);
        Assert.AreEqual(Phase.Liquid, acetone.Phase);
    }

    private static void AssertIsOutOfRange(Func<object> action, string partOfMessage)
    {
        var error = Assert.ThrowsException<OutOfRangeException>(() => action());
        StringAssert.Contains(error.Message, partOfMessage);
    }

    private static void AssertIsOutOfRange(Func<double> action, string partOfMessage) =>
        AssertIsOutOfRange(() => (object)action(), partOfMessage);
}
