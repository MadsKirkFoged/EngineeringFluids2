using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Surfaces;

/// <summary>
/// Some models of viscosity are refused in a part of the range. A table would invent values there, so it leaves them out.
/// </summary>
[TestClass]
public sealed class SurfaceTransportTests
{
    [TestMethod]
    [DataRow("MM", 400, false, false, DisplayName = "MM: no viscosity in a dense vapour, and the conductivity needs it")]
    [DataRow("R1243zf", 300, false, true, DisplayName = "R1243zf: no viscosity in a very cold liquid")]
    [DataRow("Propyne", 300, true, true, DisplayName = "Propyne: both are known everywhere")]
    public void A_table_contains_only_what_is_known_everywhere(
        string name, double temperature, bool hasViscosity, bool hasConductivity)
    {
        SurfaceModel tables = SampleSurfaces.Create(name, SampleSurfaces.TinyGrid);

        SurfaceState liquid = tables.StateAt(Property.Temperature, temperature, Property.Pressure, 2e6);

        PureFluidState exact = Fluid.LoadPure(name).StateAt(
            Property.Temperature, temperature, Property.Pressure, 2e6);
        Close.AssertAreClose(exact.MassDensity, liquid.MassDensity, 0.01);
        AssertHas(hasViscosity, liquid, Property.Viscosity);
        AssertHas(hasConductivity, liquid, Property.ThermalConductivity);
    }

    private static void AssertHas(bool isKnown, SurfaceState state, Property property)
    {
        if (isKnown)
        {
            Assert.IsTrue(state[property] > 0);
        }
        else
        {
            Assert.ThrowsException<PropertyNotAvailableException>(() => state[property]);
        }
    }
}
