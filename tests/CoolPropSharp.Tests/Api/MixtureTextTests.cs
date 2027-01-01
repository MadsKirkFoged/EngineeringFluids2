using System.Text.Json.Nodes;
using CoolPropSharp.Data;
using CoolPropSharp.Tests.Cubics;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

/// <summary>
/// Tests that every text form for mixtures, cubic equations and PC-SAFT reaches the right equations. Whether these
/// equations are right is tested elsewhere.
/// </summary>
[TestClass]
[DoNotParallelize] // Settings and added fluids are shared by the whole process.
public class MixtureTextTests
{
    [TestCleanup]
    public void RestoreDefaults() => CoolProp.Configuration = Configuration.Default;

    /// <summary>Densities in kg/m³ at 300 K and 1 bar, recorded from <c>PropsSI</c> of CoolProp 8.1.0.</summary>
    [TestMethod]
    [DataRow("Methane[0.5]&Ethane[0.5]", 0.9280627577646429)]
    [DataRow("HEOS::Methane[0.5]&Ethane[0.5]", 0.9280627577646429)]
    [DataRow("HelmholtzEOSMixtureBackend::Methane[0.5]&Ethane[0.5]", 0.9280627577646429)]
    [DataRow("Methane[1]&Ethane[0]", 0.6442542612980717)]
    [DataRow("Methane[0.5]&Ethane[0.5]&NoSuchFluid[0]", 0.9280627577646429, DisplayName = "an absent component is left out")]
    [DataRow("R410A.mix", 2.947322388373633)]
    [DataRow("R410A.MIX", 2.947322388373633)]
    [DataRow("GERG2008::Methane[0.5]&Ethane[0.5]", 0.9280541863688768)]
    [DataRow("GERG2004::Methane[0.5]&Ethane[0.5]", 0.9280541863688768)]
    [DataRow("GERG2008Backend::Methane[0.5]&Ethane[0.5]", 0.9280541863688768)]
    [DataRow("GERG2008::Methane", 0.6442410983715574)]
    [DataRow("SRK::Propane", 1.7951234342198885)]
    [DataRow("SRKBackend::Methane", 0.6442383028178145)]
    [DataRow("PengRobinsonBackend::Methane[0.5]&Ethane[0.5]", 0.9287345924021911)]
    [DataRow("PR::Methane[1]&Ethane[0]", 0.6445685028340015)]
    [DataRow("PR::Methane[0.5]", 0.6445685028340015, DisplayName = "the fraction of a single fluid has no effect")]
    public void The_text_selects_equations_and_composition(string fluid, double expected)
    {
        double density = CoolProp.PropsSI("D", "T", 300, "P", 1e5, fluid);

        Close.AssertAreClose(expected, density, 1e-13);
        Assert.AreEqual(density, CoolProp.PropsSI("D", "P", 1e5, "T", 300, fluid));
        Assert.IsTrue(CoolProp.IsValidFluid(fluid));
    }

    [TestMethod]
    [DataRow("PCSAFT::METHANE")]
    [DataRow("PCSAFTBackend::METHANE")]
    [DataRow("PCSAFT::74-82-8")]
    public void The_text_selects_PC_SAFT(string fluid) => Assert.AreEqual(
        PcSaftModel.Create("METHANE").StateAt(Property.Temperature, 300, Property.Pressure, 1e5).MassDensity,
        CoolProp.PropsSI("D", "T", 300, "P", 1e5, fluid));

    [TestMethod]
    [DataRow("Methane&Ethane", DisplayName = "no fractions")]
    [DataRow("Methane[0.5]&Ethane", DisplayName = "one fraction is missing")]
    [DataRow("Methane[-0.5]&Ethane[1.5]", DisplayName = "negative fraction")]
    [DataRow("Methane[0.5]&Methane[0.5]", DisplayName = "the same fluid twice")]
    [DataRow("PCSAFT::METHANE[0.5]&METHANE[0.5]", DisplayName = "the same fluid twice in PC-SAFT")]
    [DataRow("PCSAFT::METHANE[0.5]&PROPANE[0.5]", DisplayName = "no parameter for a pair in PC-SAFT")]
    [DataRow("Water[0.5]&Helium[0.4]&NoSuchFluid[0.1]", DisplayName = "unknown component")]
    [DataRow("GERG2008::R134a", DisplayName = "no component of GERG-2008")]
    [DataRow("PR::R410A.mix", DisplayName = "predefined mixtures have no cubic equation")]
    [DataRow("R410A.Mix", DisplayName = "upper and lower case matter")]
    public void An_impossible_mixture_is_refused(string fluid)
    {
        Assert.ThrowsException<UnknownFluidException>(() => CoolProp.PropsSI("D", "T", 300, "P", 1e5, fluid));
        Assert.IsFalse(CoolProp.IsValidFluid(fluid));
    }

    [TestMethod]
    [DataRow("Methane[0.5]&Ethane[0.6]")]
    [DataRow("SRK::Methane[0.5]&Ethane[0.6]")]
    [DataRow("GERG2008::Methane[0.5]&Ethane[0.6]")]
    [DataRow("PCSAFT::METHANE[0.5]&TOLUENE[0.6]")]
    public void Fractions_that_do_not_add_up_to_one_are_refused(string fluid)
    {
        Assert.ThrowsException<OutOfRangeException>(() => CoolProp.PropsSI("D", "T", 300, "P", 1e5, fluid));
        Assert.IsFalse(CoolProp.TryPropsSI("D", "T", 300, "P", 1e5, fluid, out _));
    }

    [TestMethod]
    public void A_mixture_can_be_loaded_with_a_list_of_names()
    {
        MixtureModel model = Fluid.LoadMixture(["Methane", "Ethane"], new Composition(0.9, 0.1));

        Assert.AreEqual("Methane[0.9]&Ethane[0.1]", model.Name);
        Assert.AreEqual(
            CoolProp.PropsSI("D", "T", 300, "P", 1e5, model.Name),
            model.StateAt(Property.Temperature, 300, Property.Pressure, 1e5).MassDensity);
    }

    /// <summary>
    /// The file of CoolProp 8.1.0 has 154 entries, but seven mixtures are in it twice. For 31 mixtures it has no
    /// interaction parameters of some pair of fluids. Both libraries refuse these 31. Of the 36 blends that only
    /// this library knows, 11 lack parameters.
    /// </summary>
    [TestMethod]
    public void Every_listed_mixture_is_known_by_its_name()
    {
        Assert.AreEqual(147 + 36, Fluid.PredefinedMixtureNames.Distinct().Count());
        CollectionAssert.Contains(Fluid.PredefinedMixtureNames.ToArray(), "R410A.mix");

        int withoutParameters = 0;
        foreach (string name in Fluid.PredefinedMixtureNames)
        {
            try
            {
                Assert.IsInstanceOfType<MultiFluidModel>(Fluid.Load(name), name);
            }
            catch (UnknownFluidException error)
            {
                StringAssert.Contains(error.Message, "parameters", name);
                withoutParameters++;
            }
        }

        Assert.AreEqual(31 + 11, withoutParameters);
    }

    [TestMethod]
    public void The_limits_of_all_models_can_be_switched_off()
    {
        const string Mixture = "GERG2008::Methane[0.9]&Ethane[0.1]";
        Assert.ThrowsException<OutOfRangeException>(() => CoolProp.PropsSI("D", "T", 800, "P", 1e5, Mixture));

        CoolProp.Configuration = CoolProp.Configuration with { CheckPropertyLimits = false };

        Assert.AreEqual(0.264, CoolProp.PropsSI("D", "T", 800, "P", 1e5, Mixture), 1e-2);
    }

    [TestMethod]
    public void Options_for_mixtures_reach_the_models()
    {
        const double GasConstant = 8.5;
        CoolProp.Configuration = CoolProp.Configuration with
        {
            Mixtures = MixtureOptions.Default with { UniversalGasConstant = GasConstant },
        };

        Assert.AreEqual(GasConstant, CoolProp.Props1SI("PR::Propane", "gas_constant"));
        Assert.AreEqual(GasConstant, CoolProp.Props1SI("Methane[0.5]&Ethane[0.5]", "gas_constant"));
    }

    [TestMethod]
    public void VTPR_reads_its_parameters_from_the_folder_in_the_settings()
    {
        const string Mixture = "VTPR::Acetone[0.4]&n-Pentane[0.6]";
        var error = Assert.ThrowsException<UnsupportedModelException>(() => CoolProp.PropsSI("D", "T", 307, "P", 1e4, Mixture));
        StringAssert.Contains(error.Message, nameof(Configuration.UnifacFolder));

        DirectoryInfo folder = Directory.CreateTempSubdirectory();
        try
        {
            CoolProp.Configuration = CoolProp.Configuration with { UnifacFolder = folder.FullName };
            Assert.ThrowsException<InvalidFluidDataException>(() => CoolProp.PropsSI("D", "T", 307, "P", 1e4, Mixture));

            File.WriteAllText(Path.Combine(folder.FullName, "group_data.json"), UnifacExample.Groups);
            File.WriteAllText(Path.Combine(folder.FullName, "interaction_parameters.json"), UnifacExample.Interactions);
            File.WriteAllText(Path.Combine(folder.FullName, "decompositions.json"), UnifacExample.Components);
            CubicModel expected = CubicModel.CreateVtpr(
                UnifacExample.Published,
                [UnifacExample.Published.Find("Acetone"), UnifacExample.Published.Find("n-Pentane")],
                new Composition(0.4, 0.6));

            Assert.AreEqual(
                expected.StateAt(Property.Temperature, 307, Property.Pressure, 1e4).MassDensity,
                CoolProp.PropsSI("D", "T", 307, "P", 1e4, Mixture));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void Added_fluids_for_cubic_equations_and_PC_SAFT_can_be_used_by_name()
    {
        CoolProp.AddCubicFluids(RenamedCopy("cubics/all_cubic_fluids.json", "PROPANE", "N-PROPANE", "CubicForTest"));
        CoolProp.AddPcSaftSubstances(RenamedCopy("pcsaft/all_pcsaft_fluids.json", "PROPANE", "PROPANE", "SaftForTest"));

        Assert.AreEqual(
            CoolProp.PropsSI("D", "T", 300, "P", 1e5, "SRK::Propane"),
            CoolProp.PropsSI("D", "T", 300, "P", 1e5, "SRK::CubicForTest"));
        Assert.AreEqual(
            CoolProp.PropsSI("D", "T", 300, "P", 1e5, "PCSAFT::PROPANE"),
            CoolProp.PropsSI("D", "T", 300, "P", 1e5, "PCSAFT::SaftForTest"));
    }

    /// <summary>The entry of one fluid in a data file, with a name and a CAS number that do not exist yet.</summary>
    private static string RenamedCopy(string file, string alias, string name, string newName)
    {
        JsonNode copy = JsonNode.Parse(DataArchive.ReadText(file))!.AsArray()
            .Single(node => (string)node!["name"]! == name)!.DeepClone();
        Assert.IsTrue(copy["aliases"]!.AsArray().Any(node => (string)node! == alias));
        copy["name"] = newName;
        copy["CAS"] = $"CAS of {newName}";
        copy["aliases"] = new JsonArray();
        return copy.ToJsonString();
    }
}
