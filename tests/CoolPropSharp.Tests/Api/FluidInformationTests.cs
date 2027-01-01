using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

/// <summary>Tests what can be learned about a fluid without calculating a state.</summary>
[TestClass]
public class FluidInformationTests
{
    [TestMethod]
    public void Every_listed_fluid_can_be_loaded_by_its_name()
    {
        Assert.AreEqual(148, Fluid.Names.Count);
        CollectionAssert.AreEqual(
            Fluid.Names.Order(StringComparer.OrdinalIgnoreCase).ToArray(), Fluid.Names.ToArray());

        foreach (string name in Fluid.Names)
        {
            Assert.AreEqual(name, Fluid.LoadPure(name).Name);
        }
    }

    [TestMethod]
    public void The_data_file_of_a_fluid_is_available_under_all_of_its_names()
    {
        string json = Fluid.DataFileOf("H2O");

        using JsonDocument document = JsonDocument.Parse(json);
        Assert.AreEqual("Water", document.RootElement.GetProperty("INFO").GetProperty("NAME").GetString());
        Assert.AreEqual(json, Fluid.DataFileOf("Water"));
        Assert.ThrowsException<UnknownFluidException>(() => Fluid.DataFileOf("Watr"));
    }

    [TestMethod]
    public void The_literature_behind_a_fluid_is_known()
    {
        FluidReferences water = Fluid.LoadPure("Water").Description.References;

        StringAssert.Contains(water.EquationOfState, "Wagner");
        Assert.IsNotNull(water.Viscosity);
        Assert.IsNotNull(water.ThermalConductivity);
        Assert.IsNotNull(water.SurfaceTension);
    }

    [TestMethod]
    public void The_melting_line_is_available_in_both_directions()
    {
        PureFluidModel argon = Fluid.LoadPure("Argon");
        Assert.IsTrue(argon.HasMeltingLine);

        double temperature = argon.MeltingTemperatureAt(1e8);

        Assert.IsTrue(temperature > argon.Constant(Property.TriplePointTemperature));
        Assert.AreEqual(1e8, argon.MeltingPressureAt(temperature), 1);
    }

    [TestMethod]
    public void A_missing_melting_line_is_reported()
    {
        PureFluidModel fluid = Fluid.LoadPure("R134a");
        Assert.IsFalse(fluid.HasMeltingLine);

        var error = Assert.ThrowsException<PropertyNotAvailableException>(() => fluid.MeltingTemperatureAt(1e8));

        StringAssert.Contains(error.Message, "R134a");
    }

    [TestMethod]
    public void Thirty_five_fluids_have_a_melting_line() =>
        Assert.AreEqual(35, Fluid.Names.Count(name => Fluid.LoadPure(name).HasMeltingLine));
}
