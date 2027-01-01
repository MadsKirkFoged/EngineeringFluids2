using System.Text.Json.Nodes;
using CoolPropSharp.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

/// <summary>Tests that the public functions reach the equations of the fluids.</summary>
[TestClass]
[DoNotParallelize] // Reference states and added fluids are shared by the whole process.
public class RealFluidTests
{
    [TestMethod]
    public void The_one_line_call_and_the_object_give_the_same_value()
    {
        FluidState water = Fluid.Load("Water").StateAt(Property.Pressure, 101_325, Property.Temperature, 300);

        Assert.AreEqual(water.MassDensity, CoolProp.PropsSI("Dmass", "P", 101_325, "T", 300, "Water"));
        Assert.AreEqual(water.MassDensity, CoolProp.PropsSI("Dmass", "P", 101_325, "T", 300, "HEOS::H2O"));

        // W. Wagner and A. Pruss, J. Phys. Chem. Ref. Data 31 (2002) 387, table 13.2.
        Assert.AreEqual(996.556, water.MassDensity, 1e-3);
    }

    [TestMethod]
    public void The_phase_and_constants_are_available_by_name()
    {
        Assert.AreEqual("liquid", CoolProp.PhaseSI("T", 300, "P", 101_325, "Water"));
        Assert.AreEqual("gas", CoolProp.PhaseSI("T", 400, "P", 101_325, "Water"));
        Assert.AreEqual("twophase", CoolProp.PhaseSI("T", 300, "Q", 0.5, "Water"));

        // The critical temperature is that of the superancillary functions, which are fits.
        Assert.AreEqual(647.096, CoolProp.Props1SI("Water", "Tcrit"), 1e-9);
    }

    [TestMethod]
    public void A_phase_can_be_imposed_in_the_text()
    {
        // At 1 bar and 372 K water is a liquid, but steam can be colder than its boiling point for a while.
        Assert.IsTrue(CoolProp.PropsSI("Dmass", "T", 372, "P", 1e5, "Water") > 900);
        Assert.IsTrue(CoolProp.PropsSI("Dmass", "T|gas", 372, "P", 1e5, "Water") < 1);
    }

    [TestMethod]
    public void A_changed_reference_state_holds_until_it_is_removed()
    {
        // Values of the original: docs/behaviour/05-high-level-api.md, B3. Its RESET does nothing: it still returns the
        // value of NBP then.
        static double Enthalpy() => CoolProp.PropsSI("Hmass", "T", 300, "P", 1e5, "n-Propane");
        PureFluidModel existing = Fluid.LoadPure("n-Propane");
        try
        {
            Assert.AreEqual(633496.262, Enthalpy(), 1e-3);

            CoolProp.SetReferenceState("n-Propane", "NBP");
            Assert.AreEqual(533139.969, Enthalpy(), 1e-3);

            FluidState unaffected = existing.StateAt(Property.Temperature, 300, Property.Pressure, 1e5);
            Assert.AreEqual(633496.262, unaffected.MassEnthalpy, 1e-3);

            CoolProp.SetReferenceState("n-Propane", "RESET");
            Assert.AreEqual(633496.262, Enthalpy(), 1e-3);
        }
        finally
        {
            CoolProp.SetReferenceState("n-Propane", "DEF");
        }
    }

    [TestMethod]
    public void An_unknown_reference_state_is_refused()
    {
        var error = Assert.ThrowsException<ArgumentException>(() => CoolProp.SetReferenceState("Water", "IRI"));

        StringAssert.Contains(error.Message, "'IRI'");
        Assert.ThrowsException<UnknownFluidException>(() => CoolProp.SetReferenceState("Watr", "IIR"));
    }

    [TestMethod]
    public void An_added_fluid_can_be_used_by_name()
    {
        JsonNode copy = JsonNode.Parse(DataArchive.ReadText("fluids/Nitrogen.json"))!;
        copy["INFO"]!["NAME"] = "NitrogenForTest";
        copy["INFO"]!["CAS"] = "0-0-77";
        copy["INFO"]!["ALIASES"] = new JsonArray();

        CoolProp.AddFluids(copy.ToJsonString(), replaceExisting: true);

        Assert.AreEqual(
            CoolProp.PropsSI("Dmass", "T", 300, "P", 1e6, "Nitrogen"),
            CoolProp.PropsSI("Dmass", "T", 300, "P", 1e6, "NitrogenForTest"));
    }

    [TestMethod]
    public void Ancillary_equations_are_close_to_the_equation_of_state()
    {
        double pressure = CoolProp.PropsSI("P", "T", 400, "Q", 0, "Water");

        Assert.AreEqual(pressure, CoolProp.SaturationAncillary("Water", "P", 0, "T", 400), 1e-3 * pressure);
        Assert.AreEqual(400, CoolProp.SaturationAncillary("Water", "T", 0, "P", pressure), 0.1);
    }

    [TestMethod]
    public void Temperature_scales_are_converted()
    {
        Assert.AreEqual(212, CoolProp.KelvinToFahrenheit(373.15), 1e-10);
        Assert.AreEqual(273.15, CoolProp.FahrenheitToKelvin(32), 1e-10);
    }

    [TestMethod]
    public void An_unknown_fluid_is_refused_with_similar_names()
    {
        var error = Assert.ThrowsException<UnknownFluidException>(
            () => CoolProp.PropsSI("D", "T", 300, "P", 1e5, "Nitrogn"));

        StringAssert.Contains(error.Message, "'nitrogen'");
    }
}
