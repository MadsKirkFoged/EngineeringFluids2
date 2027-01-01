using CoolPropSharp.Mixtures.MultiFluid;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>Proves the deviations from the original that docs/DIFFERENCES.md lists for mixtures.</summary>
[TestClass]
public sealed class CorrectedMixtureDefectTests
{
    [TestMethod]
    [DataRow("Methane", "Ethane", 0.5)]
    [DataRow("Nitrogen", "Argon", 0.4)]
    [DataRow("R32", "R134a", 0.3)]
    public void Defect_08_14_1_The_chemical_potentials_add_up_to_the_Gibbs_energy(string first, string second, double x)
    {
        // Recorded from the CoolProp 8.1.0 DLL for this state: the sum is 4.8e-5·R·T too large for methane and ethane, and
        // 1.4e-4·R·T for nitrogen and argon.
        MultiFluidModel mixture = MultiFluidModel.Create([first, second], new Composition(x, 1 - x));
        MixtureState state = mixture.StateAt(Property.Temperature, 400, Property.MolarDensity, 0.5, Phase.Gas);
        double rt = mixture.Constant(Property.GasConstant) * 400;

        double sum = mixture.Composition.Average(state.ChemicalPotentialOf);

        Assert.AreEqual(state[Property.MolarGibbsEnergy] / rt, sum / rt, 1e-13);
    }

    [TestMethod]
    [DataRow("R134a")]
    [DataRow("Methanol")]
    [DataRow("Helium")]
    public void Defect_08_5_An_ideal_mixture_has_the_average_properties_of_its_components(string name)
    {
        // The ideal part of a pure equation is written with its reducing constants. The original uses the critical constants
        // in a mixture. For these fluids the two differ.
        string[] names = [name, "Methane"];
        var composition = new Composition(0.4, 0.6);
        var estimate = new MixtureOptions { EstimateForUnknownPairs = InteractionEstimate.Linear };
        MixtureState mixture = MultiFluidModel.Create(names, composition, estimate)
            .StateAt(Property.Temperature, 320, Property.MolarDensity, 1e-3, Phase.Gas);
        PureFluidState[] pure = [.. names.Select(fluid => Fluid.LoadPure(fluid)
            .StateAt(Property.Temperature, 320, Property.MolarDensity, 1e-3, Phase.Gas))];
        double AverageOf(Property property) => composition.Average(i => pure[i][property]);

        AssertRelative(
            AverageOf(Property.IdealGasMolarIsobaricHeatCapacity)
                + UniversalMinusAverageGasConstant(names, composition),
            mixture[Property.IdealGasMolarIsobaricHeatCapacity],
            1e-12);
        AssertRelative(
            AverageOf(Property.IdealGasMolarInternalEnergy), mixture[Property.IdealGasMolarInternalEnergy], 1e-12);

        // The entropy of mixing is -sum x_i·R_i·ln x_i.
        double mixing = composition.Average(i => pure[i].Model.Constant(Property.GasConstant) * Math.Log(composition[i]));
        AssertRelative(
            AverageOf(Property.IdealGasMolarEntropy) - mixing, mixture[Property.IdealGasMolarEntropy], 1e-12);
    }

    [TestMethod]
    public void Defect_08_5_A_trace_of_another_component_does_not_change_the_properties_of_a_fluid()
    {
        // Recorded from the CoolProp 8.1.0 DLL: with this trace of R32, the enthalpy of R134a rises by 1.36 J/mol and its
        // entropy by 0.057 J/(mol·K).
        MixtureState almostPure = MultiFluidModel.Create(["R134a", "R32"], new Composition(1 - 1e-12, 1e-12))
            .StateAt(Property.Temperature, 320, Property.MolarDensity, 10, Phase.Gas);
        PureFluidState pure = Fluid.LoadPure("R134a")
            .StateAt(Property.Temperature, 320, Property.MolarDensity, 10, Phase.Gas);
        // What remains is the gas constant: 8.314471 J/(mol·K) for pure R134a, but the value of 2018 for a mixture. R·T, a
        // part of the enthalpy, differs by 0.003 J/mol.
        Assert.AreEqual(pure[Property.MolarEnthalpy], almostPure[Property.MolarEnthalpy], 0.004);
        Assert.AreEqual(pure[Property.MolarEntropy], almostPure[Property.MolarEntropy], 1e-5);
    }

    [TestMethod]
    public void Defect_08_14_4_A_pair_of_absent_components_does_not_stop_the_change_of_a_reducing_parameter()
    {
        // The original has a derivative by beta that is zero as soon as any pair is absent. This library has no such
        // derivative, but the reducing state itself must still react to beta.
        double At(double beta) => new ReducingFunction(
            [190, 126, 647, 33],
            [
                ReducingFunction.Pair.Create(0, 1, beta, 1.1, 155),
                ReducingFunction.Pair.Create(2, 3, 1, 1.2, 146),
            ]).ValueAt([0.4, 0.6, 0, 0]);

        Assert.IsTrue(Math.Abs(At(1.01) - At(0.99)) > 0.1);
    }

    /// <summary>
    /// Check values of I. H. Bell, J. Phys. Chem. Ref. Data 51 (2022) 013103, tables III and XI. The original returns 376.4488 K and
    /// -0.46467900.
    /// </summary>
    [TestMethod]
    public void Defect_08_4_1_R1234yf_with_R1234zeE_has_the_published_check_values()
    {
        MixtureState state = NewRefrigerants(0.4).StateAt(
            Property.Temperature, 469, Property.MolarDensity, 3399, Phase.SupercriticalGas);

        AssertRelative(375.3687082354176, state[Property.ReducingTemperature], 1e-14);

        // The equation of pure R1234yf in the data has fewer digits than that of the author, which leaves 6e-9.
        AssertRelative(-0.46059464176252, state[Property.ResidualHelmholtz], 1e-8);
    }

    /// <summary>
    /// Bubble pressures in kPa, measured by S. L. Outcalt and A. J. Rowane (NIST, 2021). The original is 1.6 to 2.4 % too low.
    /// </summary>
    [TestMethod]
    [DataRow(0.3241, 280, 325.4)]
    [DataRow(0.3241, 300, 605.7)]
    [DataRow(0.3241, 320, 1038.6)]
    [DataRow(0.3241, 340, 1669.5)]
    [DataRow(0.6382, 280, 363.5)]
    [DataRow(0.6382, 300, 666.3)]
    [DataRow(0.6382, 320, 1128.8)]
    public void Defect_08_4_1_R1234yf_with_R1234zeE_boils_at_the_measured_pressure(
        double fraction, double temperature, double kilopascal)
    {
        MixtureState boiling = NewRefrigerants(fraction).StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);

        AssertRelative(1000 * kilopascal, boiling.Pressure, 4.5e-3);
    }

    [TestMethod]
    [DataRow("Methane[0.25]&Ethane[0.25]")]
    [DataRow("GERG2008::Methane[0.7]&Ethane[0.7]")]
    public void Defect_10_7_7_Fractions_that_do_not_add_up_to_1_are_refused(string fluid)
    {
        var error = Assert.ThrowsException<OutOfRangeException>(() => Fluid.Load(fluid));

        StringAssert.Contains(error.Message, "add up");
    }

    private static MultiFluidModel NewRefrigerants(double fractionOfR1234yf) =>
        MultiFluidModel.Create(["R1234yf", "R1234ze(E)"], new Composition(fractionOfR1234yf, 1 - fractionOfR1234yf));

    /// <summary>cp = cv + R, and the cv of a mixture of ideal gases is the average.</summary>
    private static double UniversalMinusAverageGasConstant(string[] names, Composition composition) =>
        MixtureOptions.Default.UniversalGasConstant
        - composition.Average(i => Fluid.LoadPure(names[i]).Constant(Property.GasConstant));

    private static void AssertRelative(double expected, double actual, double tolerance) =>
        Assert.AreEqual(expected, actual, tolerance * Math.Abs(expected));
}
