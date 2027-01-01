using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Incompressible;

[TestClass]
public class ReferenceStateTests
{
    [TestMethod]
    public void Another_reference_state_has_the_chosen_enthalpy_and_entropy()
    {
        IncompressibleModel brine = Liquids.Model("MEG", 0.4).WithReferenceState(273.15, 2e5, 200_000, 1000);

        IncompressibleState state = brine.At(273.15, 2e5);

        Close.AssertAreClose(200_000, state.MassEnthalpy, 1e-13);
        Close.AssertAreClose(1000, state.MassEntropy, 1e-13);
    }

    [TestMethod]
    public void The_reference_state_does_not_change_differences_or_other_properties()
    {
        IncompressibleModel usual = Liquids.Model("MEG", 0.4);
        IncompressibleModel shifted = usual.WithReferenceState(273.15, 2e5, 200_000, 1000);
        (IncompressibleState a, IncompressibleState b) = (usual.At(300, 1e6), usual.At(350, 3e6));
        (IncompressibleState c, IncompressibleState d) = (shifted.At(300, 1e6), shifted.At(350, 3e6));

        Close.AssertAreClose(b.MassEnthalpy - a.MassEnthalpy, d.MassEnthalpy - c.MassEnthalpy, 1e-13);
        Close.AssertAreClose(b.MassEntropy - a.MassEntropy, d.MassEntropy - c.MassEntropy, 1e-13);
        Assert.AreEqual(a.MassDensity, c.MassDensity);
        Assert.AreEqual(0, usual.At(293.15, Liquids.Atmosphere).MassEnthalpy, 1e-9);
    }

    [TestMethod]
    [DataRow(0.0, 1e5)]
    [DataRow(300.0, -1.0)]
    [DataRow(double.NaN, 1e5)]
    public void An_impossible_reference_state_is_refused(double temperature, double pressure) =>
        Assert.ThrowsException<OutOfRangeException>(
            () => Liquids.Model("DowQ").WithReferenceState(temperature, pressure));

    [TestMethod]
    [DataRow(double.NaN, 0.0)]
    [DataRow(0.0, double.PositiveInfinity)]
    public void An_enthalpy_or_entropy_that_is_not_a_number_is_refused(double enthalpy, double entropy) =>
        Assert.ThrowsException<OutOfRangeException>(
            () => Liquids.Model("DowQ").WithReferenceState(300, 1e5, enthalpy, entropy));
}
