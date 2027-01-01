using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Documentation;

/// <summary>Examples of the chapters about reference states, settings, own fluids, errors and speed.</summary>
[TestClass]
[DoNotParallelize] // Settings, reference states and added fluids are shared by the whole process.
public class SettingExamples
{
    [TestCleanup]
    public void RestoreDefaults()
    {
        CoolProp.Configuration = Configuration.Default;
        CoolProp.SetReferenceState("Propane", ReferenceState.Default);
    }

    [TestMethod]
    public void ReferenceStates()
    {
        #region ReferenceStates
        PureFluidModel propane = Fluid.LoadPure("Propane");
        double usual = propane.StateAt(Property.Temperature, 273.15, Property.MolarQuality, 0).MassEnthalpy; // 200000 J/kg

        // One model with another zero:
        PureFluidModel ashrae = propane.WithReferenceState(ReferenceState.Ashrae);
        double other = ashrae.StateAt(Property.Temperature, 273.15, Property.MolarQuality, 0).MassEnthalpy; // 94877 J/kg

        // For all later calls of PropsSI in the whole program:
        CoolProp.SetReferenceState("Propane", "ASHRAE");
        double same = CoolProp.PropsSI("H", "T", 273.15, "Q", 0, "Propane"); // 94877 J/kg
        CoolProp.SetReferenceState("Propane", "DEF");
        #endregion

        DocumentedExample.Check([usual, other, same]);
    }

    [TestMethod]
    public void Settings()
    {
        #region Settings
        var newest = new Configuration
        {
            UseNewerTransportModels = true,
            Mixtures = new MixtureOptions { UseNewerInteractions = true },
        };

        // For one model:
        FluidModel ethanol = Fluid.Load("Ethanol", newest);
        double viscosity = ethanol.StateAt(Property.Temperature, 300, Property.Pressure, 1e5).Viscosity; // 1.0513e-3 Pa s

        // For PropsSI in the whole program. Do this once at the start.
        CoolProp.Configuration = newest;
        double same = CoolProp.PropsSI("viscosity", "T", 300, "P", 1e5, "Ethanol"); // 1.0513e-3 Pa s
        CoolProp.Configuration = Configuration.Default;
        double usual = CoolProp.PropsSI("viscosity", "T", 300, "P", 1e5, "Ethanol"); // 1.0445e-3 Pa s
        #endregion

        DocumentedExample.Check([viscosity, same, usual]);
    }

    [TestMethod]
    public void OwnFluid()
    {
        #region OwnFluid
        // Start from the file of an existing fluid. JsonNode is in System.Text.Json.Nodes.
        JsonNode file = JsonNode.Parse(Fluid.DataFileOf("Propane"))!;
        file["INFO"]!["NAME"] = "MyPropane";
        file["INFO"]!["CAS"] = "MyPropane";
        file["INFO"]!["ALIASES"] = new JsonArray();
        file["INFO"]!["REFPROP_NAME"] = "N/A";

        CoolProp.AddFluids(file.ToJsonString());
        double density = CoolProp.PropsSI("D", "T", 300, "P", 1e5, "MyPropane"); // 1.7960 kg/m3
        FluidModel mine = CoolProp.LoadModel("MyPropane");
        #endregion

        Assert.AreEqual("MyPropane", mine.Name);
        DocumentedExample.Check([density]);
    }

    [TestMethod]
    public void Errors()
    {
        var output = new StringWriter();
        TextWriter usual = Console.Out;
        Console.SetOut(output);
        try
        {
            #region Errors
            FluidModel water = Fluid.Load("Water");
            try
            {
                water.StateAt(Property.Temperature, 250, Property.Pressure, 1e5);
            }
            catch (FluidPropertyException error)
            {
                // An OutOfRangeException, because water would freeze at this temperature.
                Console.WriteLine(error.Message);
            }

            // Without exceptions:
            bool found = CoolProp.TryPropsSI("D", "T", 250, "P", 1e5, "Water", out double density); // false
            #endregion

            Assert.AreEqual(0, density);
            DocumentedExample.Check([found]);
        }
        finally
        {
            Console.SetOut(usual);
        }

        StringAssert.Contains(output.ToString(), "250");
    }

    [TestMethod]
    public void ManyStates()
    {
        #region ManyStates
        // Load once. All threads can use the same model.
        FluidModel r134a = Fluid.Load("R134a");
        double[] enthalpies = [.. Enumerable.Range(0, 100_000).Select(i => 250_000 + 1.5 * i)];
        var temperatures = new double[enthalpies.Length];

        Parallel.For(0, enthalpies.Length, i =>
            temperatures[i] = r134a.StateAt(Property.Pressure, 1e6, Property.MassEnthalpy, enthalpies[i]).Temperature);
        #endregion

        Assert.AreEqual(CoolProp.PropsSI("T", "P", 1e6, "H", enthalpies[^1], "R134a"), temperatures[^1]);
    }
}
