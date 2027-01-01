using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// Checks pairs of properties that CoolProp does not accept for mixtures: pressure and density, a vapour quality and a density or
/// an energy, and internal energy with enthalpy or entropy. A known state must be found again. If several states have the same
/// two properties, the error must name it.
/// </summary>
[TestClass]
public sealed partial class AdditionalInputsTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property D = Property.MolarDensity;
    private const Property H = Property.MolarEnthalpy;
    private const Property S = Property.MolarEntropy;
    private const Property U = Property.MolarInternalEnergy;
    private const Property Q = Property.MolarQuality;

    private static readonly string[] s_mixtures =
    [
        "R404A.mix", "R407C.mix", "R407F.mix", "R410A.mix", "R448A.mix", "R449A.mix", "R452A.mix", "R454B.mix", "R454C.mix",
        "R455A.mix",
        "R513A.mix", "R32[0.5]&R1234yf[0.5]", "R1234yf[0.3]&R134a[0.7]",
        "CarbonDioxide[0.9]&n-Propane[0.1]", "CarbonDioxide[0.7]&R1234yf[0.3]", "CarbonDioxide[0.5]&Methane[0.5]",
        "Methane[0.9]&Ethane[0.07]&n-Propane[0.03]", "GERG2008::Methane[0.8]&Ethane[0.1]&n-Butane[0.1]",
        "Methane[0.4]&n-Hexane[0.6]", "Hydrogen[0.3]&Methane[0.7]", "Nitrogen[0.7812]&Oxygen[0.2096]&Argon[0.0092]",
        "n-Propane[0.5]&IsoButane[0.5]", "Ammonia[0.1]&Water[0.9]", "Ammonia[0.6]&Water[0.4]", "Ammonia[0.9]&Water[0.1]",
        "PR::n-Propane[0.4]&n-Butane[0.6]", "SRK::Methane[0.7]&n-Butane[0.3]", "Ethanol[0.4]&Water[0.6]",
    ];

    private static IEnumerable<object[]> Mixtures => s_mixtures.Select((name, i) => new object[] { name, i });

    [TestMethod]
    [DynamicData(nameof(Mixtures))]
    public void Every_new_pair_leads_back_to_a_random_state(string fluid, int seed)
    {
        var mixture = (MixtureModel)Fluid.Load(fluid);
        foreach (MixtureState known in RandomStatesOf(mixture, new Random(seed)))
        {
            List<(Property, Property)> pairs = [(P, D), (S, U)];
            if (known.VapourQuality is not null)
            {
                pairs.AddRange([(D, Q), (H, Q), (S, Q), (U, Q)]);
            }

            foreach ((Property first, Property second) in pairs)
            {
                AssertIsFoundAgain(known, first, second);
            }
        }
    }

    [TestMethod]
    [DataRow("R454C.mix", 300.0, 2e5)]
    [DataRow("R454C.mix", 280.0, 6e5)]
    [DataRow("R454C.mix", 280.0, 5e6)]
    [DataRow("Methane[0.5]&Ethane[0.5]", 200.0, 5e5)]
    [DataRow("CarbonDioxide[0.9]&n-Propane[0.1]", 320.0, 9e6)]
    [DataRow("Ammonia[0.6]&Water[0.4]", 380.0, 1e6)]
    public void Enthalpy_and_internal_energy_lead_back_to_the_same_state(string fluid, double temperature, double pressure)
    {
        MixtureState known = ((MixtureModel)Fluid.Load(fluid)).StateAt(T, temperature, P, pressure);

        AssertIsFoundAgain(known, H, U);
    }

    /// <summary>An imposed phase selects one of several states with the same enthalpy and internal energy.</summary>
    [TestMethod]
    [DataRow(300.0, 2e5, Phase.Gas)]
    [DataRow(280.0, 5e6, Phase.Liquid)]
    [DataRow(280.0, 6e5, Phase.TwoPhase)]
    public void A_phase_can_be_imposed_with_every_new_pair(double temperature, double pressure, Phase phase)
    {
        var mixture = (MixtureModel)Fluid.Load("R454C.mix");
        MixtureState known = mixture.StateAt(T, temperature, P, pressure);

        List<(Property, Property)> pairs = [(P, D), (S, U)];
        if (phase != Phase.Liquid)
        {
            pairs.Add((H, U)); // A liquid has the same two energies again at another temperature.
        }

        foreach ((Property first, Property second) in pairs)
        {
            MixtureState state = mixture.StateAt(first, known[first], second, known[second], phase);

            AssertIsSame(known, state, $"{first} and {second}");
        }
    }

    /// <summary>
    /// Many unstable states have the same entropy and internal energy, some with a negative pressure. A stable state with this phase
    /// must be preferred to them, in cold liquids, in hot gases and in very dense ones.
    /// </summary>
    [TestMethod]
    [DataRow("Ethanol[0.1]&Water[0.9]")]
    [DataRow("Methane[0.9]&Ethane[0.1]")]
    [DataRow("R454C.mix")]
    [DataRow("Ammonia[0.01]&Water[0.99]")]
    [DataRow("Ammonia[0.3]&Water[0.7]")]
    [DataRow("PR::R32[0.5]&R134a[0.5]")]
    public void Entropy_and_internal_energy_with_a_phase_lead_back_to_the_stable_state(string fluid)
    {
        const int Count = 7;
        var mixture = (MixtureModel)Fluid.Load(fluid);
        CriticalPoint critical = mixture.FindCriticalPoints().First(point => point.IsStable);
        double coldest = Math.Max(mixture.Constant(Property.MinimumTemperature) + 1, 0.4 * critical.Temperature);
        for (int i = 0; i < Count; i++)
        {
            double temperature = coldest + (1.3 * critical.Temperature - coldest) * i / (Count - 1);
            foreach (double pressure in new[] { 1e4, 1e6, 3e7 })
            {
                MixtureState known = mixture.StateAt(T, temperature, P, pressure);
                if (known.Phase == Phase.TwoPhase)
                {
                    continue;
                }

                // Close to the critical density, either phase would be right.
                Phase phase = known.MolarDensity > critical.MolarDensity ? Phase.Liquid : Phase.Gas;
                AssertIsFoundFromEntropyAndInternalEnergy(known, phase);
            }
        }
    }

    /// <summary>Water is densest at 277 K, and mixtures with a lot of water behave alike.</summary>
    [TestMethod]
    [DataRow("Ammonia[0.01]&Water[0.99]", 273.5)]
    [DataRow("Ammonia[0.01]&Water[0.99]", 275.5)]
    [DataRow("Ammonia[0.03]&Water[0.97]", 273.0)]
    [DataRow("Ethanol[0.001]&Water[0.999]", 279.0)]
    [DataRow("Ethanol[0.001]&Water[0.999]", 281.0)]
    public void A_cold_liquid_with_much_water_is_found(string fluid, double temperature)
    {
        MixtureState known = ((MixtureModel)Fluid.Load(fluid)).StateAt(T, temperature, P, 1e5);

        AssertIsFoundAgain(known, P, D);
        AssertIsFoundFromEntropyAndInternalEnergy(known, phase: null);
    }

    /// <summary>At one temperature, this blend has several densities with the same entropy, some of them without a meaning.</summary>
    [TestMethod]
    public void Entropy_and_internal_energy_of_a_liquid_are_not_mixed_up_with_another_density()
    {
        var mixture = (MixtureModel)Fluid.Load("R410A.mix");
        AssertIsFoundFromEntropyAndInternalEnergy(mixture.StateAt(T, 203.55639290804123, P, 215329.29852403628), phase: null);
    }

    [TestMethod]
    public void The_warmer_one_of_two_liquids_with_the_same_pressure_and_density_is_returned()
    {
        var mixture = (MixtureModel)Fluid.Load("Ammonia[0.001]&Water[0.999]");
        MixtureState cold = mixture.StateAt(T, 274, P, 1e5);

        MixtureState warm = mixture.StateAt(P, 1e5, D, cold.MolarDensity);

        Assert.IsTrue(warm.Temperature > 277, $"{warm.Temperature} K");
        MixtureState again = mixture.StateAt(T, warm.Temperature, P, 1e5);
        EquilibriumAssert.AreClose(cold.MolarDensity, again.MolarDensity, 1e-9);
        AssertIsFoundFromEntropyAndInternalEnergy(cold, phase: null);
    }

    /// <summary>The line of bubble points must end at the critical point, and not go on with liquid and vapour exchanged.</summary>
    [TestMethod]
    public void Bubble_points_are_found_up_to_the_critical_point_of_a_mixture_with_much_carbon_dioxide()
    {
        var mixture = (MixtureModel)Fluid.Load("Nitrogen[0.02]&CarbonDioxide[0.96]&Oxygen[0.01]&Argon[0.01]");
        double critical = mixture.FindCriticalPoints().First(point => point.IsStable).Temperature;
        foreach (double part in new[] { 0.95, 0.98, 0.993, 0.997 })
        {
            MixtureState known = mixture.StateAt(T, part * critical, Q, 0);
            foreach (Property other in new[] { D, H, S, U })
            {
                AssertIsFoundAgain(known, other, Q);
            }
        }
    }

    [TestMethod]
    public void The_mass_quality_can_be_combined_with_a_density_or_an_energy()
    {
        MixtureState known = SampleMixtures.MethaneEthane.StateAt(T, 200, Property.MassQuality, 0.5);
        foreach (Property other in new[] { D, H, S, U, Property.MassDensity, Property.MassEnthalpy, Property.MassInternalEnergy })
        {
            AssertIsFoundAgain(known, other, Property.MassQuality);
        }
    }

    /// <summary>The enthalpy of the saturated vapour rises and then falls towards the critical point.</summary>
    [TestMethod]
    public void All_states_with_the_same_quality_and_enthalpy_are_named()
    {
        MixtureModel mixture = SampleMixtures.MethaneEthane;
        double enthalpy = mixture.StateAt(T, 220, Q, 1)[H];

        var error = Assert.ThrowsException<AmbiguousStateException>(() => mixture.StateAt(H, enthalpy, Q, 1));

        double[] temperatures = TemperaturesIn(error);
        Assert.AreEqual(2, temperatures.Length, error.Message);
        EquilibriumAssert.AreClose(220, temperatures[0], 1e-8);
        EquilibriumAssert.AreClose(enthalpy, mixture.StateAt(T, temperatures[1], Q, 1)[H], 1e-8);
        StringAssert.Contains(error.Message, "Give");
    }

    [TestMethod]
    public void A_value_that_no_state_has_is_refused()
    {
        MixtureModel mixture = SampleMixtures.MethaneEthane;

        Assert.ThrowsException<OutOfRangeException>(() => mixture.StateAt(D, 1e6, Q, 0));
        Assert.ThrowsException<OutOfRangeException>(() => mixture.StateAt(H, 1e7, Q, 1));
        Assert.ThrowsException<OutOfRangeException>(() => mixture.StateAt(H, 1000, U, 2000)); // Their difference is p/rho.
    }

    [TestMethod]
    public void A_mixture_with_one_component_that_is_present_is_found_as_well()
    {
        MixtureModel mixture = SampleMixtures.MethaneEthane.WithComposition(new Composition(1, 0));
        MixtureState gas = mixture.StateAt(T, 250, P, 1e6);

        foreach ((Property first, Property second) in new[] { (P, D), (S, U), (H, U) })
        {
            AssertIsFoundAgain(gas, first, second);
        }

        AssertIsFoundAgain(mixture.StateAt(T, 150, Q, 0), D, Q);
    }

    [TestMethod]
    [DataRow("P", "D")]
    [DataRow("P", "Dmolar")]
    [DataRow("D", "Q")]
    [DataRow("Hmass", "Q")]
    [DataRow("S", "Q")]
    [DataRow("Umolar", "Q")]
    [DataRow("U", "S")]
    [DataRow("Smolar", "Umolar")]
    public void PropsSI_accepts_every_new_pair_by_name(string first, string second)
    {
        const string Blend = "R410A.mix";
        double firstValue = CoolProp.PropsSI(first, "T", 280, "Q", 0.4, Blend);
        double secondValue = CoolProp.PropsSI(second, "T", 280, "Q", 0.4, Blend);

        EquilibriumAssert.AreClose(280, CoolProp.PropsSI("T", first, firstValue, second, secondValue, Blend), 1e-7);
        EquilibriumAssert.AreClose(280, CoolProp.PropsSI("T", second, secondValue, first, firstValue, Blend), 1e-7);
    }

    [TestMethod]
    public void PropsSI_accepts_enthalpy_and_internal_energy_by_name()
    {
        const string Blend = "HEOS::R32[0.5]&R1234yf[0.5]";
        double enthalpy = CoolProp.PropsSI("H", "T", 300, "P", 2e5, Blend);
        double energy = CoolProp.PropsSI("U", "T", 300, "P", 2e5, Blend);

        try
        {
            EquilibriumAssert.AreClose(300, CoolProp.PropsSI("T", "H", enthalpy, "U", energy, Blend), 1e-7);
        }
        catch (AmbiguousStateException error)
        {
            Assert.IsTrue(TemperaturesIn(error).Any(value => Math.Abs(value - 300) < 1e-4), error.Message);
        }
    }

    [TestMethod]
    [DataRow(Property.MolarQuality, Property.MassQuality)]
    [DataRow(Property.Temperature, Property.Temperature)]
    [DataRow(Property.MolarEnthalpy, Property.MassEnthalpy)]
    [DataRow(Property.Temperature, Property.SpeedOfSound)]
    public void Two_properties_that_do_not_determine_the_state_are_refused(Property first, Property second)
    {
        var error = Assert.ThrowsException<UnsupportedInputException>(
            () => SampleMixtures.MethaneEthane.StateAt(first, 0.5, second, 0.5));

        StringAssert.Contains(error.Message, "cannot be calculated from");
    }

    /// <summary>One state at any temperature and pressure, and one with a random quality.</summary>
    private static IEnumerable<MixtureState> RandomStatesOf(MixtureModel mixture, Random random)
    {
        CriticalPoint critical = mixture.FindCriticalPoints().First(point => point.IsStable);
        double temperature = critical.Temperature * (0.7 + 0.7 * random.NextDouble());
        double pressure = critical.Pressure * Math.Pow(10, -2 + 2.5 * random.NextDouble());
        yield return mixture.StateAt(T, temperature, P, pressure);
        yield return mixture.StateAt(
            T, critical.Temperature * (0.7 + 0.28 * random.NextDouble()), Q, Math.Round(random.NextDouble(), 1));
    }

    private static void AssertIsFoundAgain(MixtureState known, Property first, Property second)
    {
        string pair = $"{known.Model.Name} from {first} and {second}";
        try
        {
            AssertIsSame(known, known.Model.StateAt(first, known[first], second, known[second]), pair);
        }
        catch (AmbiguousStateException error)
        {
            Assert.IsTrue(
                TemperaturesIn(error).Any(value => Math.Abs(value / known.Temperature - 1) < 1e-6),
                $"{pair}: {known.Temperature} K is not named. {error.Message}");
        }
    }

    /// <summary>
    /// The pressure is not compared: at constant internal energy, the entropy changes by (p/T)·dv. At the low pressure and volume of
    /// a cold liquid that is less than a rounding error, even if the pressure changes by some percent.
    /// </summary>
    private static void AssertIsFoundFromEntropyAndInternalEnergy(MixtureState known, Phase? phase)
    {
        MixtureState state = phase is { } imposed
            ? known.Model.StateAt(S, known[S], U, known[U], imposed)
            : known.Model.StateAt(S, known[S], U, known[U]);

        string where = $"{known.Model.Name} at {known.Temperature} K and {known.Pressure} Pa";
        Assert.AreEqual(known.Temperature, state.Temperature, 1e-6 * known.Temperature, where);
        Assert.AreEqual(known.MolarDensity, state.MolarDensity, 1e-6 * known.MolarDensity, where);
        Assert.IsNull(state.VapourQuality, where);
        Assert.IsTrue(state.Pressure > 0, where);
    }

    private static void AssertIsSame(MixtureState known, MixtureState state, string pair)
    {
        Assert.AreEqual(known.Temperature, state.Temperature, 1e-6 * known.Temperature, pair);
        Assert.AreEqual(known.Pressure, state.Pressure, 1e-5 * known.Pressure, pair);
        Assert.AreEqual(known.MolarDensity, state.MolarDensity, 1e-5 * known.MolarDensity, pair);
        if (state.Phase == Phase.TwoPhase)
        {
            EquilibriumAssert.IsEquilibrium(state, 1e-8);
        }
    }

    private static double[] TemperaturesIn(AmbiguousStateException error) =>
        [.. TemperaturePattern().Matches(error.Message).Select(
            match => double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))];

    [GeneratedRegex(@"([\d.E+-]+) K and")]
    private static partial Regex TemperaturePattern();
}
