using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

[TestClass]
[DoNotParallelize] // The configuration is shared by the whole process.
public class ConfigurationTests
{
    [TestCleanup]
    public void RestoreDefaults() => CoolProp.Configuration = Configuration.Default;

    /// <summary>Expected values: configuration_keys.h of CoolProp 8.1.0.</summary>
    [TestMethod]
    public void The_defaults_are_those_of_the_original()
    {
        Configuration settings = CoolProp.Configuration;

        Assert.IsTrue(settings.CheckPropertyLimits);
        Assert.IsTrue(settings.UseSuperancillaries);
        Assert.IsTrue(settings.TreatNearlyCriticalAsCritical);
        Assert.IsTrue(settings.UseCriticalSplines);
        Assert.IsTrue(settings.PreferChebyshevFits);
        Assert.IsFalse(settings.AllowSurfacesInPropsSI);
        Assert.AreEqual((200, 200), (settings.GridTables.ColumnCount, settings.GridTables.RowCount));
        Assert.IsNull(settings.TableFolder);
        Assert.AreEqual('.', settings.FractionDecimalSeparator);
    }

    [TestMethod]
    public void A_derived_configuration_leaves_the_default_unchanged()
    {
        CoolProp.Configuration = CoolProp.Configuration with { UseSuperancillaries = false };

        Assert.IsFalse(CoolProp.Configuration.UseSuperancillaries);
        Assert.IsTrue(Configuration.Default.UseSuperancillaries);
    }

    [TestMethod]
    public void PropsSI_accepts_SVDSBTL_only_after_permission()
    {
        const string Water = """SVDSBTL&HEOS::Water?{"grid": {"NT": 40, "NR": 60, "rank": 12}, "critical_patch": {"mode": "off"}}""";
        double Density() => CoolProp.PropsSI("D", "P", 1e5, "T", 500, Water);
        Assert.ThrowsException<UnsupportedModelException>(() => Density());

        CoolProp.Configuration = CoolProp.Configuration with { AllowSurfacesInPropsSI = true };

        Assert.AreEqual(CoolProp.PropsSI("D", "P", 1e5, "T", 500, "Water"), Density(), 1e-3);
        Assert.AreEqual("gas", CoolProp.PhaseSI("P", 1e5, "T", 500, Water));
        Assert.AreEqual(647.096, CoolProp.Props1SI(Water, "Tcrit"), 1e-6);
        Assert.ThrowsException<UnsupportedModelException>(
            () => CoolProp.PropsSI("D", "P", 1e5, "T", 500, "BICUBIC&HEOS::Water"));
    }

    [TestMethod]
    public void TryPropsSI_does_not_throw_if_the_folder_for_tables_cannot_be_used()
    {
        string file = Path.GetTempFileName();
        try
        {
            CoolProp.Configuration = CoolProp.Configuration with { AllowSurfacesInPropsSI = true, TableFolder = file };

            Assert.IsFalse(CoolProp.TryPropsSI("D", "P", 1e5, "T", 500, "SVDSBTL&HEOS::Water", out _));
            Assert.ThrowsException<InvalidTableOptionsException>(
                () => CoolProp.PropsSI("D", "P", 1e5, "T", 500, "SVDSBTL&HEOS::Water"));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
