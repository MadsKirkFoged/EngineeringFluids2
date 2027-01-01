using CoolPropSharp.Api;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

[TestClass]
public class PropertyCatalogueTests
{
    [TestMethod]
    public void Every_property_has_a_name_and_a_description()
    {
        foreach (Property property in Enum.GetValues<Property>())
        {
            PropertyDescription description = PropertyCatalogue.Describe(property);

            Assert.AreEqual(property, description.Property);
            Assert.AreNotEqual("", description.Meaning);
        }
    }

    [TestMethod]
    [DataRow("T", Property.Temperature)]
    [DataRow("D", Property.MassDensity)]
    [DataRow("Dmass", Property.MassDensity)]
    [DataRow("DMASS", Property.MassDensity)]
    [DataRow("C", Property.MassIsobaricHeatCapacity)]
    [DataRow("O", Property.MassIsochoricHeatCapacity)]
    [DataRow("A", Property.SpeedOfSound)]
    [DataRow("I", Property.SurfaceTension)]
    [DataRow("M", Property.MolarMass)]
    [DataRow("Tcrit", Property.CriticalTemperature)]
    [DataRow("TCRIT", Property.CriticalTemperature)]
    [DataRow("SPEED_OF_SOUND", Property.SpeedOfSound)]
    public void Names_aliases_and_upper_case_forms_are_known(string name, Property expected)
    {
        Assert.IsTrue(PropertyCatalogue.TryFind(name, out Property property));
        Assert.AreEqual(expected, property);
    }

    [TestMethod]
    [DataRow("joule_thomson_coefficient", Property.JouleThomsonCoefficient, "K/Pa")]
    [DataRow("heat_capacity_ratio", Property.HeatCapacityRatio, "-")]
    [DataRow("KINEMATIC_VISCOSITY", Property.KinematicViscosity, "m^2/s")]
    [DataRow("isothermal_throttling_coefficient", Property.MassIsothermalThrottlingCoefficient, "J/kg/Pa")]
    [DataRow("Hmass_vaporization", Property.MassHeatOfVaporisation, "J/kg")]
    [DataRow("dPsat_dT", Property.SaturationPressureSlope, "Pa/K")]
    [DataRow("Csatmolar", Property.MolarSaturationHeatCapacity, "J/mol/K")]
    [DataRow("Dvirial", Property.FourthVirialCoefficient, "m^9/mol^3")]
    [DataRow("B12virial", Property.CrossSecondVirialCoefficient, "m^3/mol")]
    public void Additions_to_the_names_of_the_original(string name, Property expected, string units)
    {
        Assert.AreEqual(expected, PropertyCatalogue.Describe(name).Property);
        Assert.AreEqual(units, PropertyCatalogue.Describe(name).Units);
    }

    [TestMethod]
    [DataRow("t")]
    [DataRow("hmass")]
    [DataRow("d")]
    [DataRow(" T")]
    [DataRow("")]
    public void Other_spellings_are_unknown(string name)
    {
        Assert.IsFalse(PropertyCatalogue.TryFind(name, out _));
    }

    /// <summary>
    /// 194 is the length of the original's "parameter_list". The dielectric constant and 43 properties that follow from other ones are
    /// additions with two forms of their names.
    /// </summary>
    [TestMethod]
    public void All_names_are_listed_once_in_ordinal_order()
    {
        string[] names = [.. PropertyCatalogue.AllNames];

        Assert.AreEqual(194 + 2 + 2 * 43, names.Length);
        CollectionAssert.AreEqual(names.Distinct().Order(StringComparer.Ordinal).ToArray(), names);
    }

    [TestMethod]
    public void A_description_tells_units_and_use()
    {
        PropertyDescription density = PropertyCatalogue.Describe("D");

        Assert.AreEqual("Dmass", density.Name);
        Assert.AreEqual("kg/m^3", density.Units);
        Assert.IsTrue(density.IsInput);
        Assert.IsFalse(density.IsConstant);
        CollectionAssert.AreEqual(new[] { "D" }, density.Aliases.ToArray());
    }

    [TestMethod]
    public void An_input_is_a_property_that_defines_a_state_together_with_another_one()
    {
        Property[] all = Enum.GetValues<Property>();

        foreach (Property property in all)
        {
            Assert.AreEqual(
                all.Any(other => InputPairs.CanDefineState(property, other)),
                PropertyCatalogue.Describe(property).IsInput,
                property.ToString());
        }
    }

    /// <summary>
    /// The original states "-". But B is the limit of (Z - 1)/rho at low density, and Z has no units, so B has the
    /// units of 1/rho. C is the next term of the same series, in 1/rho².
    /// </summary>
    [TestMethod]
    [DataRow("Bvirial", "m^3/mol")]
    [DataRow("Cvirial", "m^6/mol^2")]
    [DataRow("dBvirial_dT", "m^3/mol/K")]
    [DataRow("dCvirial_dT", "m^6/mol^2/K")]
    public void Virial_coefficients_have_units(string name, string units)
    {
        Assert.AreEqual(units, PropertyCatalogue.Describe(name).Units);
    }

    [TestMethod]
    public void An_unknown_name_is_repeated_in_the_message()
    {
        var error = Assert.ThrowsException<UnknownPropertyException>(() => PropertyCatalogue.Describe("hmass"));

        StringAssert.Contains(error.Message, "'hmass'");
    }
}
