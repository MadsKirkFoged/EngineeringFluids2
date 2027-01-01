using System.Text.Json.Nodes;
using CoolPropSharp.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

/// <summary>
/// Tests that fluid strings with a backend in front reach the incompressible liquids and the special models of water.
/// </summary>
[TestClass]
[DoNotParallelize] // Settings and added liquids are shared by the whole process.
public class OtherBackendTests
{
    [TestCleanup]
    public void RestoreDefaults() => CoolProp.Configuration = Configuration.Default;

    /// <summary>
    /// Values of the original: docs/behaviour/05-high-level-api.md, table of recorded values at the end.
    /// </summary>
    [TestMethod]
    [DataRow("INCOMP::Water", 320, 5e4, 991.4835952316247)]
    [DataRow("INCOMP::MEG-50%", 300, 1e5, 1061.1793077190548)]
    [DataRow("INCOMP::MEG[0.5]", 300, 1e5, 1061.1793077190548)]
    [DataRow("IF97::Water", 320, 5e4, 989.4156882763292)]
    [DataRow("BOLLENGIER::Water", 300, 1e8, 1037.17875)]
    public void The_text_in_front_of_the_name_selects_the_equations(
        string fluid, double temperature, double pressure, double expected)
    {
        double density = CoolProp.PropsSI("D", "T", temperature, "P", pressure, fluid);

        Assert.AreEqual(expected, density, 1e-8 * expected);
        Assert.AreEqual(density, CoolProp.PropsSI("D", "P", pressure, "T", temperature, fluid));
        Assert.AreEqual(
            density,
            Fluid.Load(fluid).StateAt(Property.Temperature, temperature, Property.Pressure, pressure).MassDensity);
    }

    [TestMethod]
    public void The_freezing_point_of_a_solution_is_a_constant()
    {
        // Value of the original: docs/behaviour/05-high-level-api.md.
        Assert.AreEqual(258.57422213921586, CoolProp.Props1SI("INCOMP::MEG[0.3]", "T_freeze"), 1e-9);
    }

    [TestMethod]
    public void Every_listed_liquid_can_be_loaded_by_its_name()
    {
        Assert.AreEqual(127, Fluid.IncompressibleNames.Count);
        CollectionAssert.AreEqual(
            IncompressibleLiquid.All.Select(liquid => liquid.Name).ToArray(), Fluid.IncompressibleNames.ToArray());

        foreach (string name in Fluid.IncompressibleNames)
        {
            Assert.AreEqual(name, CoolProp.DescribeFluid($"INCOMP::{name}").Name);
        }
    }

    [TestMethod]
    public void A_solution_without_a_concentration_has_limits_but_no_states()
    {
        Assert.IsTrue(CoolProp.IsValidFluid("INCOMP::MEG"));
        Assert.AreEqual(0.6, CoolProp.Props1SI("INCOMP::MEG", "fraction_max"));

        Assert.ThrowsException<OutOfRangeException>(
            () => CoolProp.PropsSI("D", "T", 300, "P", 1e5, "INCOMP::MEG"));
    }

    [TestMethod]
    [DataRow("INCOMP::NoSuchLiquid")]
    [DataRow("INCOMP::water", DisplayName = "upper and lower case matter")]
    [DataRow("IF97::Ammonia")]
    [DataRow("BOLLENGIER::Ammonia")]
    public void A_backend_refuses_fluids_that_it_does_not_know(string fluid)
    {
        Assert.IsFalse(CoolProp.IsValidFluid(fluid));
        Assert.ThrowsException<UnknownFluidException>(() => CoolProp.PropsSI("D", "T", 300, "P", 1e5, fluid));
    }

    [TestMethod]
    public void The_older_fits_of_liquids_can_be_selected()
    {
        static double Density() => CoolProp.PropsSI("D", "T", 280, "P", 1e6, "INCOMP::MCA[0.15]");
        double usual = Density();

        CoolProp.Configuration = CoolProp.Configuration with { PreferChebyshevFits = false };

        IncompressibleModel older = IncompressibleLiquid.Find("MCA")
            .CreateModel(0.15, new IncompressibleOptions { PreferChebyshevFits = false });
        double expected = older.StateAt(Property.Temperature, 280, Property.Pressure, 1e6).MassDensity;
        Assert.AreEqual(expected, Density());
        Assert.AreNotEqual(usual, Density());
    }

    [TestMethod]
    public void An_added_liquid_can_be_used_by_name_and_survives_other_changes()
    {
        JsonNode copy = JsonNode.Parse(DataArchive.ReadText("incompressible/MEG.json"))!;
        copy["name"] = "BrineForTest";
        CoolProp.AddIncompressibleLiquids(copy.ToJsonString());

        CoolProp.SetReferenceState("Water", "DEF");
        CoolProp.Configuration = CoolProp.Configuration with { UseCriticalSplines = false };

        Assert.AreEqual(
            CoolProp.PropsSI("D", "T", 300, "P", 1e5, "INCOMP::MEG[0.3]"),
            CoolProp.PropsSI("D", "T", 300, "P", 1e5, "INCOMP::BrineForTest[0.3]"));
    }

    [TestMethod]
    [DataRow("INCOMP::Water")]
    [DataRow("IF97::Water")]
    public void Functions_for_pure_fluids_say_that_they_need_a_Helmholtz_equation(string fluid)
    {
        var error = Assert.ThrowsException<UnsupportedModelException>(() => CoolProp.SetReferenceState(fluid, "IIR"));

        StringAssert.Contains(error.Message, "Helmholtz");
        Assert.ThrowsException<UnsupportedModelException>(
            () => CoolProp.SaturationAncillary(fluid, "P", 0, "T", 300));
    }
}
