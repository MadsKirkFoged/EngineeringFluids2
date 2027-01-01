using CoolPropSharp.Mixtures;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Cubics;

/// <summary>
/// Errors of CoolProp 8.1.0 that are corrected here. The numbers of the original come from its DLL. The proofs are in
/// docs/DIFFERENCES.md under the same references.
/// </summary>
[TestClass]
public sealed class CorrectedCubicDefectTests
{
    [TestMethod]
    public void Defect_09_2_4_an_attraction_that_is_almost_zero_has_derivatives()
    {
        // At 77 times its critical temperature, the function of Twu makes the attraction of helium smaller by 228 powers of ten.
        // The original returns NaN for the enthalpy.
        CubicModel model = CubicModel.Create(
            CubicEquation.SoaveRedlichKwong,
            [
                CubicFluid.Find("Helium") with { Attraction = new TwuAttraction(0.4, 0.87, 1.9) },
                CubicFluid.Find("Propane"),
            ],
            new Composition(0.5, 0.5));
        double ResidualEnthalpyAt(double temperature) =>
            model.AtComposition.Equation.At(temperature, 100)[Property.ResidualMolarEnthalpy];

        // It is a smooth function, so the value in the middle is the average of its neighbours.
        double middle = ResidualEnthalpyAt(400);
        Assert.IsTrue(double.IsFinite(middle));
        Close.AssertAreClose((ResidualEnthalpyAt(399) + ResidualEnthalpyAt(401)) / 2, middle, 1e-5);
    }

    [TestMethod]
    public void Defect_09_2_7a_a_hot_mixture_is_never_denser_than_close_packing()
    {
        // With an imposed liquid the original returns 102323.29 mol/m³.
        CubicModel model = CubicModel.Create(
            CubicEquation.PengRobinson,
            [CubicFluid.Find("n-Octane"), CubicFluid.Find("Water")],
            new Composition(0.5, 0.5));

        double density = model.AtComposition.DensitiesAt(1100, 4e7).Single();

        Close.AssertAreClose(3622.484202636718, density, 1e-12); // Its own gas, the only possible density.
        Assert.IsTrue(density < model.AtComposition.DensityOfClosePacking);
        Assert.IsTrue(102323 > 4 * model.AtComposition.DensityOfClosePacking);
    }

    [TestMethod]
    public void Defect_09_2_9a_a_compressed_liquid_has_the_same_name_for_all_inputs()
    {
        CubicModel water = Pure(CubicEquation.SoaveRedlichKwong, "Water");
        const double Temperature = 511.81493954108225;

        CubicState state = water.StateAt(Property.Temperature, Temperature, Property.MassDensity, 663.2774277644322);
        CubicState same = water.StateAt(Property.Temperature, Temperature, Property.Pressure, state.Pressure);

        Assert.IsTrue(state.Pressure > water.Constant(Property.CriticalPressure));
        Assert.AreEqual(Phase.SupercriticalLiquid, state.Phase); // The original says Liquid here,
        Assert.AreEqual(Phase.SupercriticalLiquid, same.Phase); // and SupercriticalLiquid here.
    }

    [TestMethod]
    [DataRow("Ammonia", 4747.976686886374, Property.MassEnthalpy, 4186325.4043924236, 1135.86, 5923.09)]
    public void Defect_09_2_9b_a_temperature_with_a_negative_heat_capacity_is_not_returned(
        string name, double pressure, Property property, double value, double temperature, double ofOriginal)
    {
        CubicModel model = Pure(CubicEquation.SoaveRedlichKwong, name);

        CubicState state = model.StateAt(Property.Pressure, pressure, property, value);

        Assert.AreEqual(temperature, state.Temperature, 0.01);
        Close.AssertAreClose(value, state[property], 1e-10);
        Assert.IsTrue(state[Property.MolarIsochoricHeatCapacity] > 0);
        CubicState other = model.StateAt(Property.Temperature, ofOriginal, Property.Pressure, pressure);
        Assert.IsTrue(other[Property.MolarIsochoricHeatCapacity] < 0);
    }

    /// <summary>
    /// The heat capacities of the ideal gases are negative at thousands of kelvins, so that a second, meaningless temperature
    /// has the same enthalpy or entropy. The values are recorded from the CoolProp 8.1.0 DLL, which finds the first one here.
    /// </summary>
    [TestMethod]
    [DataRow("SRK::HydrogenChloride[0.605432]&R40[0.394568]", 10805.357966339281, "Smolar", 20.51597927646584, 267.13779647721833)]
    [DataRow("PR::R245ca[0.710868]&Propyne[0.289132]", 70545.22943018563, "Hmolar", 14850.249948165747, 222.25825314329848)]
    [DataRow("SRK::IsoButane[0.300204]&MM[0.195634]&Ethane[0.091064]&R40[0.413098]", 33918.11915748826, "Hmolar", 28884.396269941302, 425.3219361231545)]
    public void Defect_09_2_9b_A_mixture_does_not_get_a_temperature_with_a_negative_heat_capacity(
        string mixture, double pressure, string property, double value, double expected) =>
        Assert.AreEqual(expected, CoolProp.PropsSI("T", "P", pressure, property, value, mixture), 1e-9 * expected);

    [TestMethod]
    public void Defect_09_2_9c_a_negative_pressure_is_refused_together_with_a_density()
    {
        CubicModel model = Pure(CubicEquation.PengRobinson, "MethylPalmitate");

        Assert.ThrowsException<OutOfRangeException>(() => model.StateAt(
            Property.Pressure, -2.3416058419355486E-07, Property.MassDensity, 720.2842548325543));
    }

    [TestMethod]
    public void Defect_09_2_9d_density_with_an_energy_is_enough()
    {
        // The original refuses this and nearly all other states below the critical temperature.
        CubicModel ammonia = Pure(CubicEquation.SoaveRedlichKwong, "Ammonia");
        const double Enthalpy = 1736609.7225511349;

        CubicState state = ammonia.StateAt(
            Property.MassEnthalpy, Enthalpy, Property.MassDensity, 0.002666768617667439);

        Assert.AreEqual(317.505374923385, state.Temperature, 1e-9);
        CubicState back = ammonia.StateAt(Property.Temperature, state.Temperature, Property.Pressure, state.Pressure);
        Close.AssertAreClose(Enthalpy, back[Property.MassEnthalpy], 1e-12);
    }

    [TestMethod]
    public void Defect_09_2_9e_an_imposed_mixture_has_the_pressure_of_saturation()
    {
        // The original returns the pressure of a uniform fluid, 666495.948 Pa, and the quality -1. Without an imposed phase it
        // returns the pressure below.
        CubicModel butene = Pure(CubicEquation.SoaveRedlichKwong, "1-Butene");
        const double Temperature = 322.88698041747796;

        CubicState state = butene.StateAt(
            Property.Temperature, Temperature, Property.MolarDensity, 289.24647036238355, Phase.TwoPhase);

        Close.AssertAreClose(596476.8575154522, state.Pressure, 1e-10);
        Close.AssertAreClose(0.8741217445171927, state[Property.MolarQuality], 1e-10);
        Assert.ThrowsException<OutOfRangeException>(() => butene.StateAt(
            Property.Temperature, Temperature, Property.MolarDensity, 9081, Phase.TwoPhase)); // A compressed liquid.
    }

    [TestMethod]
    public void Defect_09_2_9f_of_two_temperatures_with_the_same_pressure_and_density_the_one_in_range_is_returned()
    {
        // The original returns 8808.045 K, although it names 7820 K as its highest temperature.
        CubicModel oleate = Pure(CubicEquation.PengRobinson, "MethylOleate");
        const double Pressure = 52750775.728196576;
        const double Density = 282.3981947174141;

        CubicState state = oleate.StateAt(Property.Pressure, Pressure, Property.MassDensity, Density);
        CubicState other = oleate.StateAt(
            Property.Temperature, 8808.045173472052, Property.MassDensity, Density);

        Assert.IsTrue(state.Temperature < oleate.Constant(Property.MaximumTemperature));
        Close.AssertAreClose(Pressure, state.Pressure, 1e-12);
        Close.AssertAreClose(Pressure, other.Pressure, 1e-10);
    }

    [TestMethod]
    public void Defect_09_2_9g_a_liquid_is_found_from_pressure_and_enthalpy()
    {
        // The original refuses: "Cubic has three roots, but phase not imposed". With an imposed liquid it finds the temperature
        // below.
        CubicModel stearate = Pure(CubicEquation.SoaveRedlichKwong, "MethylStearate");

        CubicState state = stearate.StateAt(
            Property.Pressure, 1460586.4479391663, Property.MassEnthalpy, -3616.868070645913);

        Assert.AreEqual(630.8823059771253, state.Temperature, 1e-5);
    }

    [TestMethod]
    [DataRow(CubicEquation.SoaveRedlichKwong)]
    [DataRow(CubicEquation.PengRobinson)]
    public void Defect_09_2_7b_a_density_exists_where_the_attraction_vanishes(CubicEquation equation)
    {
        // Soave's function is (1 + m·(1 - √Tr))², so it is zero at one temperature. For SRK::Oxygen this is about 1338 K, and
        // there the original finds "0 physical density roots" at 1338.0292135723616 K and 110.11148956261482 Pa.
        const double VeryLowPressure = 110.11148956261482;
        foreach (CubicFluid fluid in CubicFluid.All)
        {
            CubicModel model = Pure(equation, fluid.Name);
            double vanishing = TemperatureWithoutAttraction(model, fluid.CriticalTemperature);
            for (int i = -200; i <= 200; i++)
            {
                double temperature = vanishing * (1 + 1e-5 * i);
                double thin = model.AtComposition.DensitiesAt(temperature, VeryLowPressure).Single();
                double dense = model.AtComposition.DensitiesAt(temperature, 1e8).Single();
                Close.AssertAreClose(
                    VeryLowPressure, model.AtComposition.Equation.PressureAt(temperature, thin).Pressure, 1e-13);
                Close.AssertAreClose(1e8, model.AtComposition.Equation.PressureAt(temperature, dense).Pressure, 1e-11);
            }
        }
    }

    [TestMethod]
    public void Defect_09_2_11a_derivatives_of_VTPR_by_temperature_are_exact()
    {
        // The original takes central differences with steps of 1 %. It gives -2683.84483, but the five-point formula applied to
        // its own Helmholtz energies gives -2683.8441517, like the formula here.
        CubicModel model = UnifacExample.AcetoneWithPentane(0.3);

        double derivative = model.AtComposition.ResidualAt(1 / 307.0, 8500, CompositionOrder.None).Total.Tau;

        Close.AssertAreClose(-2683.844151697, derivative, 1e-10);
    }

    [TestMethod]
    public void Defect_09_2_11b_VTPR_does_not_pretend_to_know_the_ideal_gas()
    {
        // The original calculates with an ideal gas without any heat capacity: cp of liquid acetone is -103.9 J/(mol·K).
        UnifacLibrary library = UnifacExample.Library;
        CubicModel model = CubicModel.CreateVtpr(library, [library.Find("Acetone")], new Composition(1));

        CubicState liquid = model.StateAt(Property.Temperature, 307, Property.MolarQuality, 0);

        Assert.ThrowsException<PropertyNotAvailableException>(() => liquid[Property.MolarIsobaricHeatCapacity]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => liquid[Property.MolarEnthalpy]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => liquid[Property.JouleThomsonCoefficient]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => liquid[Property.MassSaturationHeatCapacity]);
        Assert.IsTrue(liquid[Property.InternalPressure] > 0);
    }

    [TestMethod]
    [DataRow(0.5, 497.73907480957655, 2909.7935533120417)]
    [DataRow(0.8, 543.7805534939806, 3217.4963925134903)]
    public void Defect_09_S2_the_critical_points_of_the_original_for_VTPR_are_not_critical(
        double acetone, double temperature, double density)
    {
        CubicModel model = UnifacExample.AcetoneWithPentane(acetone);

        Assert.IsTrue(DeterminantOfStability(model, temperature, density) > 0.1);
    }

    [TestMethod]
    [DataRow(0.5, 486.97826047171935, 3179.5454493794787)]
    [DataRow(0.8, 499.1502289369807, 3437.2644949832497)]
    public void The_critical_points_of_the_original_for_Peng_Robinson_are_critical(
        double acetone, double temperature, double density)
    {
        // The counterpart of the test above: it shows that the criterion is the right one.
        CubicModel model = CubicModel.Create(
            CubicEquation.PengRobinson,
            [CubicFluid.Find("Acetone"), CubicFluid.Find("n-Pentane")],
            new Composition(acetone, 1 - acetone));

        Assert.AreEqual(0, DeterminantOfStability(model, temperature, density), 1e-6);
    }

    [TestMethod]
    public void Defect_10_7_4_a_mixture_of_liquid_and_vapour_has_a_mass_quality()
    {
        // The original returns NaN, although it knows the composition of both phases.
        CubicState state = CubicMixtureModelTests.BoilingMethaneWithEthane();
        const double Methane = 0.0160428;
        const double Ethane = 0.03006904;
        double vapour = 0.8755904800795562 * (0.5627937784010876 * Methane + 0.43720622159891237 * Ethane);
        double all = 0.5 * Methane + 0.5 * Ethane;

        Assert.AreEqual(vapour / all, state[Property.MassQuality], 1e-5);
    }

    [TestMethod]
    public void Defect_10_7_5_the_border_between_gas_and_liquid_is_a_typical_critical_density()
    {
        // The original calls every mixture denser than 1 mol/m³ a liquid, for example nitrogen with methane at 300 K and 1 bar.
        CubicModel model = CubicModel.Create(
            CubicEquation.SoaveRedlichKwong,
            [CubicFluid.Find("Nitrogen"), CubicFluid.Find("Methane")],
            new Composition(0.4, 0.6));

        double border = model.AtComposition.DensityBetweenGasAndLiquid;

        Assert.IsTrue(model.AtComposition.DensitiesAt(300, 1e5).Single() is > 1 and var gas && gas < border / 100);
        Assert.IsTrue(border is > 5_000 and < 15_000);
    }

    /// <summary>
    /// The determinant of the derivatives of ln f_i by the amounts n_j at constant volume, times both mole fractions. It is 1
    /// for an ideal gas and 0 where a mixture starts to be unstable, therefore also at a critical point.
    /// </summary>
    private static double DeterminantOfStability(CubicModel model, double temperature, double density)
    {
        const double Step = 1e-4;
        Composition composition = model.Composition;
        double[] Logarithms(int component, double change)
        {
            double[] amounts = [composition[0], composition[1]];
            amounts[component] += change;
            double total = amounts[0] + amounts[1];
            double volumeDensity = density * total;
            CubicModel changed = model.WithComposition(Composition.FromAmounts(amounts));
            MixtureResidual residual =
                changed.AtComposition.ResidualAt(1 / temperature, volumeDensity, CompositionOrder.First);
            double average = changed.Composition.Average(k => residual.First[k].Value);
            return
            [
                .. Enumerable.Range(0, 2).Select(i => Math.Log(changed.Composition[i] * volumeDensity)
                    + residual.Total.Value + volumeDensity * residual.Total.Delta + residual.First[i].Value - average),
            ];
        }

        double[] byFirst = Slopes(0);
        double[] bySecond = Slopes(1);
        return (byFirst[0] * bySecond[1] - byFirst[1] * bySecond[0]) * composition[0] * composition[1];

        double[] Slopes(int component)
        {
            double[] above = Logarithms(component, Step);
            double[] below = Logarithms(component, -Step);
            return [(above[0] - below[0]) / (2 * Step), (above[1] - below[1]) / (2 * Step)];
        }
    }

    /// <summary>The temperature in K at which Soave's attraction is smallest.</summary>
    private static double TemperatureWithoutAttraction(CubicModel model, double criticalTemperature)
    {
        double AttractionAt(double temperature) => -model.AtComposition.Equation.ResidualAt(temperature, 1).Tau;

        // The derivative of alphar by tau changes its sign where the attraction has its minimum.
        (double low, double high) = (criticalTemperature, 1000 * criticalTemperature);
        while (high / low > 1 + 1e-9)
        {
            double middle = Math.Sqrt(low * high);
            (low, high) = AttractionAt(middle) > 0 ? (middle, high) : (low, middle);
        }

        return low;
    }

    private static CubicModel Pure(CubicEquation equation, string name) =>
        CubicModel.Create(equation, CubicFluid.Find(name));
}
