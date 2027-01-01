using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Next to its critical point a blend can neither boil nor be denser than the boiling liquid, because its bubble and dew curves do
/// not fit exactly to its equation of state. It is uniform there.
/// </summary>
[TestClass]
public sealed class NearlyCriticalBlendTests
{
    /// <summary>Once, the boiling liquid was returned, although it has another enthalpy, entropy or density.</summary>
    [TestMethod]
    [DataRow("R407C", 359.34, H, 33000)]
    [DataRow("R407C", 359.34, S, 133.65)]
    [DataRow("R407C", 359.34, Rho, 5300)]
    [DataRow("R404A", 345.2699035555101, H, 33608.864134331096)]
    [DataRow("R404A", 345.2699035555101, U, 32855.76538707256)]
    public void Temperature_leads_to_a_uniform_fluid_with_the_wanted_property(
        string name, double temperature, Property property, double value)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);

        PureFluidState state = fluid.StateAt(T, temperature, property, value);

        Assert.IsNull(state.VapourQuality);
        AssertAreClose(value, state[property], 1e-11);
        AssertAreClose(fluid.Equations.Equation.At(temperature, state.MolarDensity).Pressure, state.Pressure, 1e-11);
    }

    /// <summary>Once, these states were refused. The temperatures are those of the DLL of CoolProp 8.1.0.</summary>
    [TestMethod]
    [DataRow("Air", 11950, H, 4497, 132.51920475308327)]
    [DataRow("Air", 11975.670036768513, H, 4493.08416641549, 132.5245061390213)]
    [DataRow("Air", 11887.690487051901, S, 39.680042110720876, 132.53059726679146)]
    [DataRow("R407C", 5648.547298310303, H, 32586.966728735082, 359.19211156398563)]
    public void Density_and_an_energy_lead_to_a_uniform_fluid(
        string fluid, double density, Property energy, double value, double temperature)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(Rho, density, energy, value);

        AssertAreClose(temperature, state.Temperature, 1e-11);
        AssertAreClose(value, state[energy], 1e-11);
    }

    /// <summary>
    /// Once, the enthalpy jumped along the curves, and these mixtures were refused. The temperatures of CoolProp differ by up to
    /// 1e-6, because its density is less exact here. These are the exact ones.
    /// </summary>
    [TestMethod]
    [DataRow("R410A", 26749.55831619094, 110.185975036757, 344.4919789076)]
    [DataRow("R410A", 26930.515150109557, 110.71429242050404, 344.4300680815)]
    [DataRow("R507A", 34125.264453395386, 143.30969311083334, 343.6630430975)]
    [DataRow("R507A", 34073.474027946686, 143.15875609177218, 343.6669548598)]
    [DataRow("R507A", 34021.015114462156, 143.00544820823663, 343.6802588393)]
    [DataRow("R507A", 34047.1773755556, 143.08193292030478, 343.6730124592)]
    [DataRow("R507A", 34072.16861739435, 143.15458324075735, 343.6747824610)]
    [DataRow("R507A", 34034.03368078023, 143.04354830651755, 343.6757860404)]
    [DataRow("R507A", 34044.15517980884, 143.072947152018, 343.6770127101)]
    [DataRow("R410A-PengRobinson", 28359.208055793188, 114.85766632282629, 344.4303298348)]
    [DataRow("R410A-PengRobinson", 28373.140129786418, 114.89811877221926, 344.4310420268)]
    [DataRow("SES36-SRK", 87085.4684437842, 326.500421501395, 450.0620142382)]
    public void Enthalpy_and_entropy_lead_to_the_mixture(string fluid, double enthalpy, double entropy, double temperature)
    {
        FluidState state = Fluid.Load(fluid).StateAt(H, enthalpy, S, entropy);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        AssertAreClose(temperature, state.Temperature, 1e-10);
        AssertAreClose(enthalpy, state[H], 1e-10);
        AssertAreClose(entropy, state[S], 1e-10);
    }

    /// <summary>
    /// According to its curves such a fluid does not boil, and according to its equation it is stable. Once, these inputs were
    /// refused. The densities are those of CoolProp 8.1.0.
    /// </summary>
    [TestMethod]
    [DataRow("SES36", P, 2848996.743601976, H, 85282.22078924834, 2518.4730035804)]
    public void A_stable_fluid_between_its_curves_and_its_equation_is_found(
        string fluid, Property first, double firstValue, Property second, double secondValue, double density)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(first, firstValue, second, secondValue);

        AssertAreClose(density, state.MolarDensity, 1e-9);
        AssertAreClose(firstValue, state[first], 1e-11);
        AssertAreClose(secondValue, state[second], 1e-11);
    }

    /// <summary>
    /// CoolProp returns fluids of 2816.6, 6312.9 and 4928.6 mol/m³, which are unstable according to their equation. See 03-12.5 in
    /// docs/DIFFERENCES.md. The density with any other property leads to them, and enthalpy with entropy.
    /// </summary>
    [TestMethod]
    [DataRow("SES36", T, 450.5552540618681, S, 320.4567152478105)]
    [DataRow("SES36", T, 450.5552540618681, U, 83331.76718074868)]
    [DataRow("R410A", T, 344.424642593484, S, 110.23212158130642)]
    [DataRow("R507A", T, 343.66594066030177, S, 142.01608358522353)]
    public void An_unstable_fluid_is_refused(string fluid, Property first, double firstValue, Property second, double secondValue) =>
        Assert.ThrowsException<OutOfRangeException>(
            () => Fluid.LoadPure(fluid).StateAt(first, firstValue, second, secondValue));

    /// <summary>
    /// A little above the critical pressure, the density of SES36 still jumps when it is heated. These densities lie within the
    /// jump. At 2853149 Pa two of them have the wanted enthalpy. CoolProp returns the other one, 2707.5 mol/m³.
    /// </summary>
    [TestMethod]
    [DataRow(2853478.543297976, H, 84728.41162321036, 2696.9671655898)]
    [DataRow(2853149.441583508, H, 84111.64221198893, 2902.7388548584)]
    [DataRow(2853695.201583996, U, 83657.89670805683, 2701.9874749994)]
    [DataRow(2853947.2183511215, U, 83713.90969982011, 2681.9562608013)]
    public void A_density_within_a_jump_is_found_from_pressure_and_energy(
        double pressure, Property energy, double value, double density)
    {
        PureFluidState state = Fluid.LoadPure("SES36").StateAt(P, pressure, energy, value);

        AssertAreClose(density, state.MolarDensity, 1e-10);
        AssertAreClose(value, state[energy], 1e-11);
    }
}
