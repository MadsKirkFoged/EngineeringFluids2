using CoolPropSharp.Helmholtz;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Proven errors of CoolProp 8.1.0 in the choice between gas, liquid and unstable fluid. docs/DIFFERENCES.md lists them
/// under the same references. Results of the original in the comments were recorded from its DLL.
/// </summary>
[TestClass]
public class CorrectedImposedPhaseDefectTests
{
    [TestMethod]
    public void Defect_03_12_1_a_mixture_of_liquid_and_vapour_needs_more_than_temperature_and_pressure()
    {
        // For this state above the critical point the original returns 10226.7 mol/m³ and says that it is two-phase.
        PureFluidModel water = Fluid.LoadPure("Water");

        Assert.ThrowsException<UnsupportedInputException>(() => water.StateAt(T, 700, P, 3e7, Phase.TwoPhase));
    }

    [TestMethod]
    public void Defect_03_12_1_an_imposed_gas_is_never_a_liquid()
    {
        // At this pressure R142b is a liquid of 7692 mol/m³. The original returns it even when a gas is imposed.
        PureFluidModel fluid = Fluid.LoadPure("R142b");

        Assert.IsTrue(fluid.StateAt(T, 394.957, P, 3.5602e6).MolarDensity > 7000);
        Assert.ThrowsException<SolutionNotFoundException>(() => fluid.StateAt(T, 394.957, P, 3.5602e6, Phase.Gas));
    }

    [TestMethod]
    public void Defect_03_12_1_an_imposed_gas_is_not_a_liquid_with_the_same_entropy()
    {
        // The original returns the liquid of 8583.03 mol/m³ although a gas is imposed. The critical density is 4240.
        PureFluidModel butene = Fluid.LoadPure("1-Butene");
        const double Temperature = 377.36116170504397;
        const double Entropy = 46.15926332878329;

        Assert.ThrowsException<SolutionNotFoundException>(
            () => butene.StateAt(T, Temperature, S, Entropy, Phase.Gas));
        AssertAreClose(8583.0282577740, butene.StateAt(T, Temperature, S, Entropy, Phase.Liquid).MolarDensity, 1e-9);
    }

    [TestMethod]
    public void Defect_03_12_1_a_gas_that_becomes_unstable_on_the_way_is_no_gas()
    {
        // The original returns 861.33 mol/m³, where compression lowers the pressure.
        PureFluidModel blend = Fluid.LoadPure("R410A");
        const double Temperature = 256.47318875441556;
        PureFluidState unstable = blend.StateAt(T, Temperature, Rho, 861.3344299165847, Phase.Gas);

        Assert.IsTrue(unstable.PartialDerivative(P, Rho, T) < 0);
        Assert.ThrowsException<SolutionNotFoundException>(
            () => blend.StateAt(T, Temperature, U, unstable[U], Phase.Gas));
    }

    [TestMethod]
    [DataRow(Phase.Liquid)]
    [DataRow(Phase.Gas)]
    [DataRow(Phase.Supercritical)]
    [DataRow(null)]
    public void Defect_03_12_4_pressure_and_enthalpy_lead_to_the_same_state_for_every_imposed_phase(Phase? phase)
    {
        // The original finds this state above the critical pressure only when no phase is imposed.
        PureFluidModel butene = Fluid.LoadPure("1-Butene");

        PureFluidState state = butene.StateAt(P, 4406296.104456653, H, 15258.663065222003, phase);

        AssertAreClose(377.36116170504, state.Temperature, 1e-10);
        AssertAreClose(8583.0282577740, state.MolarDensity, 1e-9);
    }

    [TestMethod]
    [DataRow("R134a", 152.865, 13715.675466828836, DisplayName = "R134a")]
    [DataRow("Krypton", 104.193, 24142.61292185502, DisplayName = "Krypton")]
    public void Defect_03_12_5_temperature_and_pressure_lead_to_a_stable_liquid(
        string fluid, double temperature, double densityOfOriginal)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);
        double StiffnessAt(double density) =>
            model.StateAt(T, temperature, Rho, density, Phase.Liquid).PartialDerivative(P, Rho, T);

        PureFluidState liquid = model.StateAt(T, temperature, P, 1e5);

        Assert.IsTrue(StiffnessAt(densityOfOriginal) < 0, "The state of the original is unstable.");
        Assert.IsTrue(StiffnessAt(liquid.MolarDensity) > 0);
        Assert.IsTrue(liquid.MolarDensity > model.StateAt(T, temperature, Q, 0).MolarDensity);
        AssertAreClose(1e5, model.StateAt(T, temperature, Rho, liquid.MolarDensity).Pressure, 1e-6);
    }

    /// <summary>The enthalpy of a liquid first falls when it is compressed, and then rises to the same value again.</summary>
    [TestMethod]
    [DataRow("SES36", 450.4007876565482, 84208.24817046708, 2847.2530727135018, DisplayName = "SES36")]
    [DataRow("SulfurHexafluoride", 308.69947, 34236.3558, 6793.421754804773, DisplayName = "Sulfur hexafluoride")]
    public void Defect_03_12_5_temperature_and_enthalpy_lead_to_a_stable_liquid(
        string fluid, double temperature, double enthalpy, double densityOfOriginal)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);
        HomogeneousState StateAt(double density) => model.Equations.Equation.At(temperature, density);

        PureFluidState liquid = model.StateAt(T, temperature, H, enthalpy);

        AssertAreClose(enthalpy, StateAt(densityOfOriginal)[H], 1e-9);
        Assert.IsFalse(StateAt(densityOfOriginal).IsStable, "The state of the original is unstable.");
        AssertAreClose(enthalpy, StateAt(liquid.MolarDensity)[H], 1e-9);
        Assert.IsTrue(StateAt(liquid.MolarDensity).IsStable);
        Assert.IsTrue(liquid.Pressure < model.Constant(Property.MaximumPressure));
    }

    /// <summary>
    /// The only stable liquid with this enthalpy has a pressure above the validated range, but the equation can still be used.
    /// </summary>
    [TestMethod]
    public void Defect_03_12_5_an_imposed_liquid_with_a_negative_pressure_is_replaced_by_the_stable_one()
    {
        const double Temperature = 281.76110705459223;
        const double Enthalpy = 9105.869593501853;
        PureFluidModel model = Fluid.LoadPure("R41");
        HomogeneousState original = model.Equations.Equation.At(Temperature, 14128.524237838825);

        PureFluidState liquid = model.StateAt(T, Temperature, H, Enthalpy, Phase.Liquid);

        AssertAreClose(Enthalpy, original[H], 1e-9);
        Assert.IsFalse(original.IsStable, "The state of the original is unstable.");
        HomogeneousState ours = model.Equations.Equation.At(Temperature, liquid.MolarDensity);
        AssertAreClose(Enthalpy, ours[H], 1e-9);
        Assert.IsTrue(ours.IsStable);
        AssertAreClose(1.153447e8, liquid.Pressure, 1e-6);
        Assert.IsTrue(liquid.Pressure < model.Equations.Limits.SearchPressure);
    }

    /// <summary>
    /// The pressure still rises with density at the solution of the original, but the heat capacity is already negative.
    /// </summary>
    [TestMethod]
    [DataRow(Phase.Liquid)]
    [DataRow(Phase.SupercriticalLiquid)]
    public void Defect_03_12_1_an_imposed_liquid_with_a_negative_heat_capacity_is_refused(Phase imposed)
    {
        const double Temperature = 116.99567992691101;
        const double Pressure = 386017.84135002637;
        PureFluidModel nitrogen = Fluid.LoadPure("Nitrogen");
        HomogeneousState original = nitrogen.Equations.Equation.At(Temperature, 17052.31774876473);

        AssertAreClose(Pressure, original.Pressure, 1e-6);
        Assert.IsTrue(original.IsochoricHeatCapacity < 0);
        Assert.ThrowsException<SolutionNotFoundException>(
            () => nitrogen.StateAt(T, Temperature, P, Pressure, imposed));
    }
    /// <summary>No liquid within the range of the equation has this entropy, because it falls steadily.</summary>
    [TestMethod]
    public void Defect_03_12_5_an_entropy_that_only_an_unstable_fluid_has_is_refused() =>
        Assert.ThrowsException<OutOfRangeException>(
            () => Fluid.LoadPure("SES36").StateAt(T, 450.4007876565482, Property.MolarEntropy, 320.16300543358807));
}
