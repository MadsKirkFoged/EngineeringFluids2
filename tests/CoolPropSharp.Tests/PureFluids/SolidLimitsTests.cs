using CoolPropSharp.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>Tests the question whether a substance is solid.</summary>
[TestClass]
public class SolidLimitsTests
{
    [TestMethod]
    [DataRow("Water", 260, 1e5, true, DisplayName = "ice at ordinary pressure")]
    [DataRow("Water", 260, 200, true, DisplayName = "ice just above the sublimation pressure of 196 Pa")]
    [DataRow("Water", 260, 190, false, DisplayName = "vapour just below the sublimation pressure")]
    [DataRow("Water", 260, 200e6, false, DisplayName = "liquid water under pressure")]
    [DataRow("Water", 300, 1e5, false, DisplayName = "liquid water")]
    [DataRow("Water", 300, 1.5e9, true, DisplayName = "ice VI")]
    [DataRow("CO2", 194, 101325, true, DisplayName = "dry ice")]
    [DataRow("CO2", 195.5, 101325, false, DisplayName = "gas over dry ice")]
    [DataRow("CO2", 80, 1e5, true, DisplayName = "dry ice below the range of the sublimation line")]
    [DataRow("CO2", 220, 20e6, true, DisplayName = "carbon dioxide beyond the melting line")]
    [DataRow("CO2-2026", 220, 10e6, false, DisplayName = "liquid carbon dioxide")]
    [DataRow("SF6", 225, 5e6, true, DisplayName = "sulfur hexafluoride beyond the melting line")]
    [DataRow("SF6", 230, 5e6, false, DisplayName = "liquid sulfur hexafluoride")]
    [DataRow("SF6", 220, 1e6, true, DisplayName = "cold sulfur hexafluoride")]
    [DataRow("Ammonia", 190, 1e5, true, DisplayName = "solid ammonia")]
    [DataRow("Ammonia", 200, 1e5, false, DisplayName = "liquid ammonia at a pressure below the start of the melting line")]
    [DataRow("HydrogenSulfide", 180, 1e5, true, DisplayName = "solid hydrogen sulfide, whose melting line is not known")]
    [DataRow("HydrogenSulfide", 300, 1e6, false, DisplayName = "warm hydrogen sulfide")]
    [DataRow("Helium", 1, 1e5, false, DisplayName = "helium, which stays liquid")]
    [DataRow("Helium", 3, 20e6, true, DisplayName = "solid helium")]
    [DataRow("R134a", 300, 1e6, false, DisplayName = "a fluid without any line, warm")]
    public void The_lines_tell_whether_a_substance_is_solid(string fluid, double temperature, double pressure, bool expected) =>
        Assert.AreEqual(expected, CoolProp.IsSolid(fluid, temperature, pressure));

    [TestMethod]
    public void A_question_that_the_known_lines_cannot_answer_is_refused()
    {
        // Below its lowest temperature a fluid without lines can be solid, or its equation just ends there.
        var error = Assert.ThrowsException<PropertyNotAvailableException>(() => CoolProp.IsSolid("R134a", 160, 1e6));
        StringAssert.Contains(error.Message, "R134a");

        // The melting line of hydrogen sulfide is not known, and one of sulfur hexafluoride ends at 77 MPa.
        Assert.ThrowsException<PropertyNotAvailableException>(() => CoolProp.IsSolid("HydrogenSulfide", 190, 50e6));
        Assert.ThrowsException<OutOfRangeException>(() => CoolProp.IsSolid("SF6", 260, 100e6));

        // Sulfur hexafluoride has no sublimation line.
        Assert.ThrowsException<PropertyNotAvailableException>(() => CoolProp.IsSolid("SF6", 200, 1e4));
    }

    [TestMethod]
    [DataRow(double.NaN, 1e5)]
    [DataRow(300, double.NaN)]
    [DataRow(-1, 1e5)]
    [DataRow(300, 0)]
    public void A_state_that_does_not_exist_is_refused(double temperature, double pressure) =>
        Assert.ThrowsException<OutOfRangeException>(() => CoolProp.IsSolid("Water", temperature, pressure));

    /// <summary>Where the slope of the melting line is not known, the answer relies on a lowest value for it.</summary>
    [TestMethod]
    public void All_known_melting_lines_are_steeper_than_the_limit_used_for_unknown_ones()
    {
        foreach (PureFluidModel fluid in Fluid.Names.Select(name => Fluid.LoadPure(name)).Where(fluid => fluid.HasMeltingLine))
        {
            double triple = fluid.Constant(Property.TriplePointTemperature);
            foreach (double pressure in new[] { 1e6, 3e6, 1e7, 3e7 })
            {
                double melting;
                try
                {
                    melting = fluid.MeltingTemperatureAt(pressure);
                }
                catch (OutOfRangeException)
                {
                    continue; // The line begins at a higher pressure.
                }

                // The line of deuterium begins 1 K above the triple point of its equation.
                double allowed = fluid.Name.Contains("Deuterium") ? 1 : 0;
                Assert.IsTrue(melting - triple < pressure / 1e6 + allowed, $"{fluid.Name} at {pressure} Pa");
            }
        }
    }

    [TestMethod]
    public void The_sources_of_the_lines_are_known()
    {
        FluidReferences carbonDioxide = Fluid.LoadPure("CO2").Description.References;
        Assert.AreEqual("Lemmon-NISTIR-8608", carbonDioxide.SublimationLine);
        Assert.AreEqual("Harvey-JPCRD-2017", Fluid.LoadPure("SF6").Description.References.MeltingLine);
        Assert.IsNull(Fluid.LoadPure("R134a").Description.References.SublimationLine);
    }

    /// <summary>A fluid added by the user has only what its own data say.</summary>
    [TestMethod]
    public void A_fluid_of_the_user_has_no_added_lines()
    {
        FluidLibrary library = FluidLibrary.Shipped.With(Fluid.DataFileOf("Ammonia"), replaceExisting: true);
        var ofUser = new PureFluidModel(library.Find("Ammonia"), PureFluidOptions.Default, library);

        Assert.IsTrue(Fluid.LoadPure("Ammonia").HasMeltingLine && Fluid.LoadPure("Ammonia").HasSublimationLine);
        Assert.IsFalse(ofUser.HasMeltingLine || ofUser.HasSublimationLine);
    }
}
