using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>Tests derivatives along the bubble line and the dew line of a mixture with constant composition.</summary>
[TestClass]
public sealed class BoilingLineTests
{
    /// <summary>Recorded from the CoolProp 8.1.0 DLL, whose own derivative has about nine digits.</summary>
    [TestMethod]
    [DataRow("Methane[0.6]&Ethane[0.4]", 188.783491129317, 0, "d(P)/d(T)|sigma", 62366.14049047202)]
    [DataRow("Methane[0.6]&Ethane[0.4]", 188.783491129317, 1, "d(P)/d(T)|sigma", 16619.001837976142)]
    [DataRow("Methane[0.6]&Ethane[0.4]", 188.783491129317, 1, "d(T)/d(P)|sigma", 6.017208552892125e-5)]
    [DataRow("Methane[0.6]&Ethane[0.4]", 188.783491129317, 0, "d(Hmolar)/d(T)|sigma", 71.6221386188099)]
    [DataRow("GERG2008::Methane[0.6]&Ethane[0.4]", 188.783491129317, 0, "d(P)/d(T)|sigma", 62385.41891812173)]
    [DataRow("SRK::Methane[0.6]&Ethane[0.4]", 191, 0, "d(P)/d(T)|sigma", 65195.865863130224)]
    [DataRow("PR::Methane[0.6]&Ethane[0.4]", 191, 1, "d(Hmass)/d(P)|sigma", 0.06845194677372517)]
    [DataRow("R410A.mix", 300, 0, "d(P)/d(T)|sigma", 45776.19264948216)]
    public void The_slopes_are_those_of_the_original(
        string mixture, double temperature, double quality, string output, double expected) =>
        EquilibriumAssert.AreClose(expected, CoolProp.PropsSI(output, "T", temperature, "Q", quality, mixture), 1e-8);

    [TestMethod]
    [DataRow("Methane[0.6]&Ethane[0.4]", 190, 0)]
    [DataRow("Ethanol[0.3]&Water[0.7]", 350, 1)]
    [DataRow("GERG2008::Methane[0.8]&Nitrogen[0.1]&n-Butane[0.1]", 230, 1)]
    [DataRow("PR::Propane[0.3]&n-Hexane[0.7]", 320, 0)]
    public void The_slopes_agree_with_differences_between_neighbouring_states(
        string mixture, double temperature, double quality)
    {
        const double Step = 0.01;
        FluidModel model = Fluid.Load(mixture);
        FluidState StateAt(double t) => model.StateAt(Property.Temperature, t, Property.MolarQuality, quality);
        FluidState state = StateAt(temperature);
        FluidState warmer = StateAt(temperature + Step);
        FluidState colder = StateAt(temperature - Step);

        foreach (Property property in new[]
        {
            Property.Pressure, Property.MolarDensity, Property.MolarEnthalpy, Property.MassInternalEnergy,
        })
        {
            double difference = (warmer[property] - colder[property]) / (2 * Step);
            EquilibriumAssert.AreClose(
                difference, state.SaturationDerivative(property, Property.Temperature), 1e-6);
        }

        // The components of a general mixture keep their own gas constants, so that its entropy does not fit exactly to its
        // other properties: see section 4 of docs/DIFFERENCES.md. That of water is smaller by 1.1e-5.
        double slopeOfEntropy = (warmer[Property.MolarEntropy] - colder[Property.MolarEntropy]) / (2 * Step);
        double sizeOfTerms = model.Constant(Property.GasConstant)
            * state.SaturationDerivative(Property.Pressure, Property.Temperature) / state.Pressure;
        Assert.AreEqual(
            slopeOfEntropy,
            state.SaturationDerivative(Property.MolarEntropy, Property.Temperature),
            (mixture.StartsWith("GERG", StringComparison.Ordinal) ? 1e-7 : 1.1e-5) * sizeOfTerms);
    }

    [TestMethod]
    [DataRow("Methane[0.6]&Ethane[0.4]")]
    [DataRow("SRK::Methane[0.6]&Ethane[0.4]")]
    public void There_are_no_slopes_between_the_two_lines(string mixture)
    {
        FluidModel model = Fluid.Load(mixture);
        FluidState boiling = model.StateAt(Property.Temperature, 190, Property.MolarQuality, 0.4);
        FluidState gas = model.StateAt(Property.Temperature, 300, Property.Pressure, 1e5);
        FluidState bubble = model.StateAt(Property.Temperature, 190, Property.MolarQuality, 0);

        Assert.ThrowsException<PropertyNotAvailableException>(
            () => boiling.SaturationDerivative(Property.Pressure, Property.Temperature));
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => gas.SaturationDerivative(Property.Pressure, Property.Temperature));
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => bubble.SaturationDerivative(Property.Pressure, Property.MolarDensity));
    }
}
