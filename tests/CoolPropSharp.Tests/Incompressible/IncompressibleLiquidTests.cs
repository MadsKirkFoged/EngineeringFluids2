using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Incompressible;

/// <summary>The list of liquids that a user can browse.</summary>
[TestClass]
public class IncompressibleLiquidTests
{
    /// <summary>The numbers are those of the two lists that CoolProp 8.1.0 returns.</summary>
    [TestMethod]
    public void The_library_has_75_pure_liquids_and_52_solutions()
    {
        Assert.AreEqual(75, IncompressibleLiquid.All.Count(liquid => !liquid.IsSolution));
        Assert.AreEqual(52, IncompressibleLiquid.All.Count(liquid => liquid.IsSolution));
    }

    [TestMethod]
    public void The_list_is_sorted_by_name_without_regard_to_case()
    {
        string[] names = [.. IncompressibleLiquid.All.Select(liquid => liquid.Name)];

        CollectionAssert.AreEqual(names.Order(StringComparer.OrdinalIgnoreCase).ToArray(), names);
    }

    [TestMethod]
    public void Every_liquid_tells_what_it_is_and_where_its_data_come_from()
    {
        foreach (IncompressibleLiquid liquid in IncompressibleLiquid.All)
        {
            Assert.AreNotEqual("", liquid.Description, liquid.Name);
            Assert.AreNotEqual("", liquid.Reference, liquid.Name);
            Assert.IsTrue(0 < liquid.MinimumTemperature, liquid.Name);
            Assert.IsTrue(liquid.MinimumTemperature < liquid.MaximumTemperature, liquid.Name);
            Assert.IsTrue(liquid.MinimumFraction <= liquid.MaximumFraction, liquid.Name);
        }
    }

    [TestMethod]
    public void Ethylene_glycol_is_described_as_in_its_data_file()
    {
        IncompressibleLiquid glycol = IncompressibleLiquid.Find("MEG");

        Assert.IsTrue(glycol.IsSolution);
        Assert.AreEqual(CompositionBasis.Mass, glycol.Basis);
        Assert.AreEqual((0, 0.6), (glycol.MinimumFraction, glycol.MaximumFraction));
        Assert.AreEqual((173.15, 373.15), (glycol.MinimumTemperature, glycol.MaximumTemperature));
        Assert.IsTrue(glycol.HasViscosity && glycol.HasThermalConductivity && glycol.HasFreezingTemperature);
        Assert.IsFalse(glycol.HasVapourPressure);
        StringAssert.Contains(glycol.ToString(), "MEG: Ethylene Glycol");
    }

    [TestMethod]
    public void The_source_of_the_data_decides_whether_a_fraction_is_by_mass_or_by_volume()
    {
        Assert.AreEqual(CompositionBasis.Mass, IncompressibleLiquid.Find("MEG").Basis);
        Assert.AreEqual(CompositionBasis.Volume, IncompressibleLiquid.Find("AEG").Basis);
        Assert.IsNull(IncompressibleLiquid.Find("DowQ").Basis);
    }

    [TestMethod]
    public void A_name_in_the_wrong_case_is_refused_with_the_right_one_as_a_hint()
    {
        var error = Assert.ThrowsException<UnknownFluidException>(() => IncompressibleLiquid.Find("meg"));

        StringAssert.Contains(error.Message, "'MEG'");
    }

    [TestMethod]
    public void The_model_of_a_liquid_describes_itself()
    {
        IncompressibleModel brine = Liquids.Model("MEG", 0.3);

        Assert.AreEqual("MEG", brine.Name);
        Assert.AreEqual(0.3, brine.Fraction);
        Assert.AreEqual("MEG with 30 % by mass", brine.ToString());
        Assert.IsFalse(brine.Description.IsPure);
        Assert.AreEqual(brine.Liquid.Reference, brine.Description.References.EquationOfState);
    }

    [TestMethod]
    public void A_pure_liquid_ignores_a_fraction()
    {
        IncompressibleModel oil = Liquids.Model("DowQ", 0.3);

        Assert.IsNull(oil.Fraction);
        Assert.AreEqual(Liquids.Model("DowQ").At(300, 1e5).MassEnthalpy, oil.At(300, 1e5).MassEnthalpy);
    }
}
