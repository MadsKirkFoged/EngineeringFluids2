using CoolPropSharp.Api;
using CoolPropSharp.Mixtures.Interactions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

[TestClass]
[DoNotParallelize] // The configuration and the reference states are shared by the whole process.
public class ModelCacheTests
{
    [TestCleanup]
    public void RestoreDefaults()
    {
        CoolProp.Configuration = Configuration.Default;
        CoolProp.SetReferenceState("Propane", "DEF");
    }

    [TestMethod]
    [DataRow("Propane")]
    [DataRow("R454C.mix")]
    [DataRow("INCOMP::MEG[0.3]")]
    public void A_model_is_created_once(string fluid) => Assert.AreSame(Fluid.Load(fluid), Fluid.Load(fluid));

    /// <summary>
    /// The remembered model must not be changed by a global setting, nor returned where the setting counts.
    /// </summary>
    [TestMethod]
    public void Global_settings_have_no_influence_on_Load()
    {
        static double Enthalpy(FluidModel fluid) =>
            fluid.StateAt(Property.Temperature, 300, Property.Pressure, 1e5).MassEnthalpy;

        double usual = Enthalpy(Fluid.Load("Propane"));

        CoolProp.SetReferenceState("Propane", "NBP");
        CoolProp.Configuration = CoolProp.Configuration with { CheckPropertyLimits = false };

        Assert.AreEqual(usual, Enthalpy(Fluid.Load("Propane")));
        Assert.AreNotEqual(usual, Enthalpy(CoolProp.LoadModel("Propane")));
        Assert.ThrowsException<OutOfRangeException>(
            () => Fluid.Load("Propane").StateAt(Property.Temperature, 10, Property.Pressure, 1e5));
    }

    /// <summary>The tables are large, and the options can come from a file that changes.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Tables_are_not_remembered_by_LoadModel(bool areAllowedInPropsSI)
    {
        CoolProp.Configuration = CoolProp.Configuration with { AllowSurfacesInPropsSI = areAllowedInPropsSI };
        string file = Path.GetTempFileName();
        try
        {
            string fluid = "SVDSBTL&HEOS::Water?@" + file;
            File.WriteAllText(file, """{"grid": {"NT": 10, "NR": 14, "rank": 6}}""");
            FluidModel first = CoolProp.LoadModel(fluid);
            Assert.AreNotSame(first, CoolProp.LoadModel(fluid));

            File.WriteAllText(file, """{"nonsense": 1}""");
            Assert.ThrowsException<InvalidTableOptionsException>(() => CoolProp.LoadModel(fluid));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public void Other_settings_give_another_model()
    {
        FluidModel tolerant = Fluid.Load("Propane", Configuration.Default with { CheckPropertyLimits = false });

        Assert.AreNotSame(Fluid.Load("Propane"), tolerant);
    }

    [TestMethod]
    public void A_library_that_was_not_replaced_is_the_shipped_one()
    {
        FluidLibraries shipped = FluidLibraries.Shipped;
        FluidLibraries changed = shipped with { Fluids = shipped.Fluids.With(shipped.Fluids.Find("Propane")) };

        Assert.AreNotSame(shipped.Fluids, changed.Fluids);
        Assert.AreSame(shipped.Liquids, changed.Liquids);
        Assert.AreSame(shipped.Cubics, changed.Cubics);
        Assert.AreSame(shipped.PcSaft, changed.PcSaft);
    }

    [TestMethod]
    [DataRow("R410A.mix", true)]
    [DataRow("R410A.MIX", true)]
    [DataRow("R410A.Mix", false)]
    [DataRow("R410A", false)]
    public void A_mixture_is_found_by_its_name_with_the_ending(string name, bool isKnown) =>
        Assert.AreEqual(isKnown, PredefinedMixtures.Find(name) is not null);

    [TestMethod]
    public void Every_mixture_is_found_by_its_full_name() =>
        Assert.IsTrue(PredefinedMixtures.All.All(mixture => PredefinedMixtures.Find(mixture.FullName) is not null));
}
