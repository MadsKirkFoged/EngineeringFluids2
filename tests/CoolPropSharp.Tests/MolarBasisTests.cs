using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests;

[TestClass]
public sealed class MolarBasisTests
{
    [TestMethod]
    public void Densities_and_energies_are_converted_in_opposite_directions()
    {
        Assert.AreEqual((Property.MolarDensity, 0.02), MolarBasis.Of(Property.MassDensity, 0.02));
        Assert.AreEqual((Property.MolarEnthalpy, 50), MolarBasis.Of(Property.MassEnthalpy, 0.02));
    }

    [TestMethod]
    public void Properties_without_a_mass_based_form_stay_as_they_are()
    {
        Assert.AreEqual((Property.Temperature, 1), MolarBasis.Of(Property.Temperature, 0.02));
    }

    [TestMethod]
    public void Every_property_per_kilogram_is_covered()
    {
        // The mass quality needs the molar masses of both phases, so it is treated elsewhere.
        IEnumerable<Property> massBased = Enum.GetValues<Property>().Where(property =>
            property.ToString().Contains("Mass", StringComparison.Ordinal)
            && property is not (Property.MolarMass or Property.MassQuality));

        foreach (Property property in massBased)
        {
            Assert.AreNotEqual(property, MolarBasis.Of(property, 0.02).Molar);
        }
    }
}
