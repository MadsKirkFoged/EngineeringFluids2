using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// Proves the deviations from the original that docs/DIFFERENCES.md lists for phase equilibria. The numbers of the original
/// are recorded from the CoolProp 8.1.0 DLL.
/// </summary>
[TestClass]
public sealed class CorrectedEquilibriumDefectTests
{
    [TestMethod]
    [DataRow("Methane 0.94316 n-Decane 0.05684", 145.51, 1.9016e6)]
    [DataRow("n-Propane 0.94369 R134a 0.05631", 169.915, 2.276e6)]
    public void Defect_M1_A_mixture_that_the_original_calls_uniform_splits_into_two_phases(
        string mixture, double temperature, double pressure)
    {
        MixtureModel model = SampleMixtures.Parse(mixture);
        MixtureState uniform = model.StateAt(
            Property.Temperature, temperature, Property.Pressure, pressure, Phase.Liquid);

        MixtureState state = model.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        EquilibriumAssert.IsEquilibrium(state);
        Assert.IsTrue(state[Property.MolarGibbsEnergy] < uniform[Property.MolarGibbsEnergy]);
    }

    /// <summary>
    /// At 180 K the equation of water has no liquid, but it has one of water with a fifth of this gas. The distance of that
    /// liquid from the tangent plane is -2.4 at the dew point of the hydrocarbons, 4396 Pa. So there is water below it.
    /// </summary>
    [TestMethod]
    public void Water_that_separates_only_together_with_other_components_is_not_overlooked()
    {
        MixtureModel gas = (MixtureModel)Fluid.Load(
            "GERG2008::Methane[0.727224]&n-Pentane[0.005585]&n-Propane[0.060481]&Nitrogen[0.042655]&Oxygen[0.024829]"
            + "&Water[0.007004]&Argon[0.061900]&CarbonDioxide[0.044074]&CarbonMonoxide[0.026248]");

        Assert.ThrowsException<SolutionNotFoundException>(
            () => gas.StateAt(Property.Temperature, 180.66328719851887, Property.MolarQuality, 1));
    }

    [TestMethod]
    public void Defect_M6_A_second_liquid_is_not_taken_for_the_vapour()
    {
        // The original returns 108.631 K, where the mixture consists of two liquids with this ratio.
        FluidModel mixture = Fluid.Load("SRK::R152A[0.8091]&Nitrogen[0.1909]");

        var state = (MixtureState)mixture.StateAt(
            Property.Pressure, 2703881.090830254, Property.MolarQuality, 0.06702156784494795);

        EquilibriumAssert.IsEquilibrium(state);
        EquilibriumAssert.AreClose(123.94904855158782, state.Temperature, 1e-7);
        Assert.IsTrue(state.Vapour!.MolarDensity < state.Liquid!.MolarDensity / 3);
    }

    [TestMethod]
    public void Defect_M2_No_phase_has_a_density_at_which_the_equation_has_no_meaning()
    {
        // The original returns a "vapour" of 6282 mol/m3 for R134a and R143a. The mixture is unstable at this density: its
        // pressure falls when it is compressed on the way from the thin gas.
        MixtureState state = SampleMixtures.Parse("R134a 0.84047 R143a 0.15953")
            .StateAt(Property.Temperature, 306.898, Property.Pressure, 14.392e6);

        Assert.AreEqual(Phase.Liquid, state.Phase);
        EquilibriumAssert.IsStable(state);
    }

    /// <summary>
    /// In the cold, the pressure of nonane falls when it is compressed at the density of the "liquid" that the original
    /// returns. Such a liquid would collapse. The real one is denser, more than 4 times as dense as at the critical point.
    /// </summary>
    [TestMethod]
    [DataRow("HEOS::Helium[0.9999724431621532]&n-Nonane[2.7556837846855333E-05]", 61, 13862.68, 5773.45, 7332.57)]
    [DataRow("GERG2008::Helium[0.759674]&n-Decane[0.240326]", 73.6238, 11359460, 5143.4738, 6622.57)]
    public void Defect_M2_A_liquid_that_would_collapse_is_replaced_by_a_denser_one(
        string mixture, double temperature, double pressure, double densityOfOriginal, double density)
    {
        MixtureState state = (MixtureState)Fluid.Load(mixture).StateAt(
            Property.Temperature, temperature, Property.Pressure, pressure);
        MixtureState liquid = state.Liquid!;
        MixtureState liquidOfOriginal = liquid.Model.StateAt(
            Property.Temperature, temperature, Property.MolarDensity, densityOfOriginal, Phase.Liquid);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        EquilibriumAssert.IsStable(state.Vapour!);
        Assert.AreEqual(density, liquid.MolarDensity, 0.01);
        Assert.IsTrue(StiffnessOf(liquid) > 5e5);
        Assert.IsTrue(StiffnessOf(liquidOfOriginal) < -3e6);

        static double StiffnessOf(MixtureState phase) =>
            phase.PartialDerivative(Property.Pressure, Property.MolarDensity, Property.Temperature);
    }

    /// <summary>
    /// Two densities of liquid ethane have this pressure at 61 K. The original takes the one at which ethane would collapse, so
    /// its enthalpy of the mixture is 2.1 J/mol lower.
    /// </summary>
    [TestMethod]
    public void Defect_M2_A_trace_of_liquid_has_the_density_with_the_lower_Gibbs_energy()
    {
        MixtureState state = (MixtureState)Fluid.Load("HEOS::Ethane[0.027109]&Hydrogen[0.972891]").StateAt(
            Property.Temperature, 61, Property.Pressure, 19595.5119856782);
        MixtureState liquid = state.Liquid!;
        MixtureState liquidOfOriginal = liquid.Model.StateAt(
            Property.Temperature, 61, Property.MolarDensity, 22459.4332, Phase.Liquid);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        Assert.AreEqual(22817.78, liquid.MolarDensity, 0.05);
        Assert.IsTrue(liquid[Property.MolarGibbsEnergy] < liquidOfOriginal[Property.MolarGibbsEnergy] - 4);
        Assert.IsTrue(
            liquidOfOriginal.PartialDerivative(Property.Pressure, Property.MolarDensity, Property.Temperature) < 0);
    }

    [TestMethod]
    public void Defect_M3_A_critical_point_satisfies_both_conditions()
    {
        // The original adds a second "stable" critical point at 265.6287 K and 2.47924 MPa. There only the last part of the
        // direction in which the mixture decays is zero. At a true critical point, liquid and vapour become equal, but at
        // 265.6 K the two phases of this mixture are clearly different.
        MixtureModel model = SampleMixtures.Parse("R41 0.7112 R14 0.2888");

        CriticalPoint stable = model.FindCriticalPoints().Single(point => point.IsStable);

        PhaseEnvelope envelope = model.CalculatePhaseEnvelope();
        Assert.IsTrue(envelope.Points.Any(point => Math.Abs(point.Temperature / stable.Temperature - 1) < 1e-3));
        Assert.IsTrue(Math.Abs(stable.Temperature - 265.6287) > 1);
        foreach (PhaseEnvelopePoint point in envelope.FindPoints(Property.Temperature, 265.6287))
        {
            Assert.IsTrue(Math.Abs(Math.Log(point.MolarDensity / point.IncipientMolarDensity)) > 0.5);
        }
    }

    [TestMethod]
    public void Defect_M4_The_critical_point_of_a_natural_gas_with_traces_lies_on_its_envelope()
    {
        // The original returns 200.0427 K for this gas, where the mixture is already inside the unstable region.
        MixtureModel gas = SampleMixtures.Parse(
            "Methane 0.95123 Nitrogen 0.00089 CarbonDioxide 0.02555 Ethane 0.01835 n-Propane 0.00238 IsoButane 0.0004 "
            + "n-Butane 0.00016 Isopentane 0.00014 n-Pentane 0.00011 n-Hexane 0.00079");

        CriticalPoint critical = gas.FindCriticalPoints().First(point => point.IsStable);

        EquilibriumAssert.AreClose(199.9484, critical.Temperature, 1e-6);
        IReadOnlyList<PhaseEnvelopePoint> points = gas.CalculatePhaseEnvelope().Points;
        int last = points.TakeWhile(point => !point.IsBubblePoint).Count();
        EquilibriumAssert.AreClose(critical.Temperature, (points[last - 1].Temperature + points[last].Temperature) / 2, 1e-4);
    }

    [TestMethod]
    public void Defect_M6_The_quality_falls_to_zero_at_the_bubble_point_also_if_the_vapour_has_more_molecules_per_volume()
    {
        // Compressed methane has more molecules per volume than liquid decane, but it is lighter. The original calls the phase
        // with more molecules the liquid when temperature and pressure are given: its quality rises from 0.269 at 14.06 MPa
        // to 0.842 at 18 MPa and 0.9948 at 22.8 MPa. But it also says that the quality is zero at 22949172.62 Pa.
        MixtureModel mixture = SampleMixtures.Parse("Methane 0.6 n-Decane 0.4");

        MixtureState bubble = mixture.StateAt(Property.Temperature, 300, Property.MolarQuality, 0);

        EquilibriumAssert.AreClose(22949172.622627307, bubble.Pressure, 2e-7);
        double last = 1;
        foreach (double pressure in new[] { 14.06e6, 16e6, 18e6, 20e6, 22e6, 22.8e6, 22.94e6 })
        {
            MixtureState state = mixture.StateAt(Property.Temperature, 300, Property.Pressure, pressure);
            EquilibriumAssert.IsEquilibrium(state);
            Assert.IsTrue(state.VapourQuality < last);
            last = state.VapourQuality!.Value;
        }

        Assert.IsTrue(last < 1e-3);
    }

    /// <summary>
    /// The original returns 11.7375 K for this bubble point. But with this temperature and pressure, it calculates 85 % of vapour
    /// itself.
    /// </summary>
    [TestMethod]
    public void Defect_M7_The_first_vapour_appears_at_the_bubble_point()
    {
        const double Pressure = 962073.5873649296;
        FluidModel mixture = Fluid.Load("HEOS::Hydrogen[0.153150]&Helium[0.846850]");

        double bubblePoint = mixture.StateAt(Property.Pressure, Pressure, Property.MolarQuality, 0).Temperature;

        Assert.AreEqual(1.198665, bubblePoint, 1e-6);
        Assert.AreEqual(Phase.Liquid, At(bubblePoint - 1e-4).Phase);
        Assert.AreEqual(4e-4, At(bubblePoint + 1.35e-4)[Property.MolarQuality], 1e-4);
        Assert.AreEqual(0.853126, At(11.737549817205274)[Property.MolarQuality], 1e-6);

        FluidState At(double temperature) =>
            mixture.StateAt(Property.Temperature, temperature, Property.Pressure, Pressure);
    }

    [TestMethod]
    public void Defect_M7_Phases_with_a_given_quality_have_equal_fugacities_and_add_up_to_the_mixture()
    {
        // The original returns 523.607 Pa. That is its state at 254.3198 K, not at the given temperature.
        MixtureState state = SampleMixtures.Parse("Ethane 0.7342941 Water 0.2657059")
            .StateAt(Property.Temperature, 254.31307, Property.MolarQuality, 0.99891);

        EquilibriumAssert.IsEquilibrium(state);
        EquilibriumAssert.IsStable(state.Vapour!);
        Assert.IsTrue(Math.Abs(state.Pressure / 523.607 - 1) > 5e-4);
    }

    [TestMethod]
    [DataRow("Isohexane 0.108819 Methanol 0.891181", Property.Temperature, 397.0450402505581, 1.0)]
    [DataRow("n-Nonane 0.684989 Water 0.315011", Property.Pressure, 399791.1440876376, 0.34552498581369795)]
    public void Defect_M8_Existing_states_are_found(string mixture, Property known, double value, double quality)
    {
        // The original refuses them, because it finds no density or no temperature on the way.
        MixtureState state = SampleMixtures.Parse(mixture).StateAt(known, value, Property.MolarQuality, quality);

        EquilibriumAssert.IsEquilibrium(state);
        EquilibriumAssert.IsStable(state.Vapour!);
        Assert.AreEqual(quality, state.VapourQuality!.Value, 1e-10);
    }

    [DataTestMethod]
    [DataRow(5700)]
    [DataRow(5771.9745302488545)]
    [DataRow(5900)]
    public void Defect_M13_The_state_has_the_given_enthalpy(double enthalpy)
    {
        // The original returns 190.4327 K for all of them, where it calculates 4979.18 J/mol itself.
        const double Entropy = 33.26292402544879;
        var mixture = (MixtureModel)Fluid.Load("HEOS::R433B.mix");

        MixtureState state = mixture.StateAt(Property.MolarEnthalpy, enthalpy, Property.MolarEntropy, Entropy);

        MixtureState same = mixture.StateAt(
            Property.Temperature, state.Temperature, Property.Pressure, state.Pressure);
        Assert.AreEqual(enthalpy, same[Property.MolarEnthalpy], 1e-3);
        Assert.AreEqual(Entropy, same[Property.MolarEntropy], 1e-5);
        Assert.AreEqual(243.5, state.Temperature, 1);
    }

    /// <summary>
    /// The original finds this state, but its liquid contains -5.4e-15 of helium, so it has no entropy. Entropy has no other
    /// source here, but at constant pressure dh = T ds.
    /// </summary>
    [TestMethod]
    public void Defect_M15_A_mixture_has_an_entropy_although_a_phase_contains_hardly_any_helium()
    {
        const double Temperature = 258.53932567521247;
        const double SmallStep = 0.01;
        MixtureModel mixture = (MixtureModel)Fluid.Load(
            "HEOS::Methane[0.672537]&Helium[0.032952]&Hydrogen[0.016466]&HydrogenSulfide[0.067234]&IsoButane[0.050749]"
            + "&Isopentane[0.034264]&n-Butane[0.017778]&n-Decane[0.001293]&n-Heptane[0.052061]&n-Hexane[0.035576]"
            + "&n-Nonane[0.019090]");
        MixtureState StateAt(double temperature) =>
            mixture.StateAt(Property.Temperature, temperature, Property.Pressure, 10827.93228373423);

        MixtureState state = StateAt(Temperature);
        (MixtureState colder, MixtureState warmer) = (StateAt(Temperature - SmallStep), StateAt(Temperature + SmallStep));

        EquilibriumAssert.IsEquilibrium(state);
        Assert.AreEqual(8.14e-19, state.Liquid!.Model.Composition[1], 0.01e-19);
        double heat = warmer[Property.MolarEnthalpy] - colder[Property.MolarEnthalpy];
        double change = warmer[Property.MolarEntropy] - colder[Property.MolarEntropy];
        EquilibriumAssert.AreClose(heat / Temperature, change, 1e-5);
        EquilibriumAssert.AreClose(
            (warmer[Property.MolarEntropy] + colder[Property.MolarEntropy]) / 2, state[Property.MolarEntropy], 1e-7);
    }

    [TestMethod]
    public void Defect_M9_Two_equal_phases_are_no_bubble_point()
    {
        // The original returns 796.3 K. Both phases have the composition of the mixture and 450.01 mol/m3 there.
        MixtureModel mixture = SampleMixtures.Parse("Isopentane 0.136396 Helium 0.863604");

        Assert.ThrowsException<SolutionNotFoundException>(
            () => mixture.StateAt(Property.Pressure, 3006406.9677300802, Property.MolarQuality, 0));
        MixtureState there = mixture.StateAt(Property.Temperature, 796.3, Property.Pressure, 3006406.9677300802);
        Assert.IsNull(there.VapourQuality);
    }

    [TestMethod]
    public void Defect_M10_A_gas_with_much_water_at_90_K_is_not_preferred_to_a_warmer_state_with_liquid_water()
    {
        // Below about 235 K, the equation has no liquid water, so nothing shows that the gas is not stable. The original
        // returns 89.9 K for this enthalpy.
        MixtureModel mixture = GergModel.Create(
            GergEdition.Gerg2008, ["helium", "water"], new Composition(0.63346, 0.36654));
        MixtureState known = mixture.StateAt(Property.Temperature, 312, Property.Pressure, 25604.91285596604);

        MixtureState state = mixture.StateAt(
            Property.MolarEnthalpy, known[Property.MolarEnthalpy], Property.Pressure, 25604.91285596604);

        EquilibriumAssert.IsEquilibrium(state);
        EquilibriumAssert.AreClose(312, state.Temperature, 1e-8);
    }

    [TestMethod]
    public void Defect_M5_Searches_with_two_phases_work_for_GERG()
    {
        // In the original, they fail because the pressure at the triple point is infinite.
        MixtureState known = SampleMixtures.LightGasOfGerg.StateAt(Property.Pressure, 2e6, Property.MolarQuality, 0.5);

        MixtureState state = SampleMixtures.LightGasOfGerg.StateAt(
            Property.Temperature, known.Temperature, Property.MolarEntropy, known[Property.MolarEntropy]);

        EquilibriumAssert.IsEquilibrium(state);
        EquilibriumAssert.AreClose(2e6, state.Pressure, 1e-7);
    }
}
