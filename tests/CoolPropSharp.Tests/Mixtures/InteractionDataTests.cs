using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.Interactions;
using CoolPropSharp.Mixtures.MultiFluid;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>Checks the data for pairs of fluids: how they are read, found, added and estimated.</summary>
[TestClass]
public sealed class InteractionDataTests
{
    private const string NewPair = """
        [{"BibTeX": "none", "CAS1": "7732-18-5", "CAS2": "7440-01-9", "Name1": "Water", "Name2": "Neon", "F": 0,
          "betaT": 0.9, "gammaT": 1.1, "betaV": 0.8, "gammaV": 1.2}]
        """;

    private static FluidData Find(string name) => FluidLibrary.Shipped.Find(name);

    [TestMethod]
    public void There_are_888_different_pairs_of_CoolProp_and_151_more()
    {
        // The file of CoolProp has 892 records, but four pairs are in it twice. The others are in a file of their own.
        Assert.AreEqual(888 + 151, BinaryPairLibrary.Shipped.Pairs.Count());
    }

    /// <summary>
    /// The term beside the pure components is evaluated here as it is printed in table 5 of Neumann et al., Int. J. Thermophys. 44
    /// (2023) 178, with the reducing state that belongs to the parameters in table 4. The order of the fluids must not matter.
    /// </summary>
    [TestMethod]
    [DataRow(450, 2_000)]
    [DataRow(320, 45_000)]
    [DataRow(600, 20_000)]
    public void Ammonia_and_water_have_the_published_departure(double temperature, double density)
    {
        const double X = 0.3;
        StatePoint ammonia = Find("Ammonia").EquationOfState.Reducing;
        StatePoint water = Find("Water").EquationOfState.Reducing;
        double reducingTemperature = Mix(
            0.933585, 1.015826, ammonia.Temperature, water.Temperature, Math.Sqrt(ammonia.Temperature * water.Temperature));
        double reducingVolume = Mix(
            1.044759, 1.189754, 1 / ammonia.MolarDensity, 1 / water.MolarDensity,
            Math.Pow(Math.Cbrt(1 / ammonia.MolarDensity) + Math.Cbrt(1 / water.MolarDensity), 3) / 8);
        double tau = reducingTemperature / temperature;
        double delta = density * reducingVolume;

        double departure =
            -2.00211 * delta * Math.Pow(tau, 0.25) * Math.Exp(-delta * delta)
            + 3.0813 * delta * Math.Pow(tau, 2) * Math.Exp(-delta)
            - 1.75352 * delta * Math.Pow(tau, 0.5) * Bell(0, 0, 0.27, 2.8)
            + 2.9816 * delta * Math.Pow(tau, 2) * Bell(0.746, 2, 0.86, 1.8)
            - 3.82588 * delta * tau * Bell(4.25, -0.25, 3, 1.5)
            - 1.7385 * delta * Math.Pow(tau, 4) * Bell(0.7, 1.85, 0.5, 0.8)
            + 0.42008 * Math.Pow(delta, 3) * Math.Pow(tau, 4) * Bell(3, 0.3, 4, 1.3);
        double expected = X * MultiFluidComponent.Create(Find("Ammonia")).Residual.At(tau, delta).Value
            + (1 - X) * MultiFluidComponent.Create(Find("Water")).Residual.At(tau, delta).Value
            + X * (1 - X) * departure;

        Assert.AreEqual(expected, ResidualOf(["Ammonia", "Water"], X, 1 - X), 1e-12);
        Assert.AreEqual(expected, ResidualOf(["Water", "Ammonia"], 1 - X, X), 1e-12);

        double Bell(double eta, double epsilon, double beta, double gamma) =>
            Math.Exp(-eta * Math.Pow(delta - epsilon, 2) - beta * Math.Pow(tau - gamma, 2));

        static double Mix(double beta, double gamma, double first, double second, double mean) =>
            X * X * first + (1 - X) * (1 - X) * second
            + 2 * X * (1 - X) * beta * gamma / (beta * beta * X + 1 - X) * mean;

        double ResidualOf(string[] names, params double[] fractions)
        {
            MultiFluidAtComposition mixture = MixtureFactory.EquationOf(names, fractions);
            EquationOfState equation = mixture.Equation;
            Assert.AreEqual(reducingTemperature, equation.ReducingTemperature, 1e-12 * reducingTemperature);
            Assert.AreEqual(1 / reducingVolume, equation.ReducingDensity, 1e-12 / reducingVolume);
            return mixture.ResidualAt(tau, delta, CompositionOrder.None).Total.Value;
        }
    }

    [TestMethod]
    public void Every_departure_function_that_a_pair_names_exists_and_can_be_evaluated()
    {
        foreach (string? name in BinaryPairLibrary.Shipped.Pairs
            .Select(pair => pair.DepartureFunction).Where(name => name is not null))
        {
            HelmholtzEnergy function = DepartureFunctionLibrary.Shipped.Find(name!);
            Assert.IsTrue(double.IsFinite(function.At(1.2, 0.8).Value), name);
        }
    }

    [TestMethod]
    public void The_order_of_two_fluids_only_inverts_the_betas()
    {
        BinaryInteraction forward = BinaryPairLibrary.Shipped.Find(Find("Methane"), Find("Ethane"))!;
        BinaryInteraction backward = BinaryPairLibrary.Shipped.Find(Find("Ethane"), Find("Methane"))!;

        Assert.AreEqual(1, forward.TemperatureBeta * backward.TemperatureBeta, 1e-15);
        Assert.AreEqual(1, forward.VolumeBeta * backward.VolumeBeta, 1e-15);
        Assert.AreEqual(forward.TemperatureGamma, backward.TemperatureGamma);
        Assert.AreEqual(forward.DepartureFactor, backward.DepartureFactor);
        Assert.AreEqual("Methane-Ethane", forward.DepartureFunction);
    }

    [TestMethod]
    public void Shifts_of_the_mean_give_the_same_reducing_state_as_their_own_formula()
    {
        // R32 and R125 have xi = 28.95 K and zeta = -6.008e-6 m³/mol in the data file.
        const double X = 0.3;
        MultiFluidModel mixture = MultiFluidModel.Create(["R32", "R125"], new Composition(X, 1 - X));
        StatePoint first = Find("R32").EquationOfState.Reducing;
        StatePoint second = Find("R125").EquationOfState.Reducing;

        double temperature = X * first.Temperature + (1 - X) * second.Temperature + X * (1 - X) * 28.95;
        double volume = X / first.MolarDensity + (1 - X) / second.MolarDensity - X * (1 - X) * 6.008e-6;

        Assert.AreEqual(temperature, mixture.Constant(Property.ReducingTemperature), 1e-12 * temperature);
        Assert.AreEqual(1 / volume, mixture.Constant(Property.ReducingMolarDensity), 1e-12 / volume);
    }

    [TestMethod]
    public void Pairs_can_be_added_and_replaced_without_changing_the_old_library()
    {
        BinaryPairLibrary library = BinaryPairLibrary.Shipped.With(NewPair);

        Assert.IsNull(BinaryPairLibrary.Shipped.Find(Find("Water"), Find("Neon")));
        Assert.AreEqual(1.1, library.Find(Find("Neon"), Find("Water"))!.TemperatureGamma);
        Assert.ThrowsException<InvalidFluidDataException>(() => library.With(NewPair));

        BinaryPairLibrary replaced = library.With(NewPair.Replace("1.1", "1.3"), replaceExisting: true);
        Assert.AreEqual(1.3, replaced.Find(Find("Neon"), Find("Water"))!.TemperatureGamma);
    }

    [TestMethod]
    public void Incomplete_parameters_are_refused_with_the_name_of_the_missing_one()
    {
        var error = Assert.ThrowsException<InvalidFluidDataException>(
            () => BinaryPairLibrary.Shipped.With(NewPair.Replace("gammaV", "gamma_V")));

        StringAssert.Contains(error.Message, "gammaV");
    }

    [TestMethod]
    public void Departure_functions_can_be_added_once()
    {
        const string Function = """
            [{"Name": "New", "aliases": ["Newer"], "type": "Exponential", "BibTeX": "none",
              "n": [0.5], "d": [2], "t": [1], "l": [0]}]
            """;

        DepartureFunctionLibrary library = DepartureFunctionLibrary.Shipped.With(Function);

        // 0.5·delta²·tau
        Assert.AreEqual(0.5 * 9 * 2, library.Find("Newer").At(tau: 2, delta: 3).Value, 1e-14);
        Assert.ThrowsException<InvalidFluidDataException>(() => library.With(Function));
        Assert.ThrowsException<ArgumentException>(() => DepartureFunctionLibrary.Shipped.Find("New"));
        Assert.ThrowsException<InvalidFluidDataException>(
            () => library.With(Function.Replace("Exponential", "Cubic"), replaceExisting: true));
    }

    [TestMethod]
    public void A_pair_without_parameters_is_refused_unless_an_estimate_is_allowed()
    {
        var composition = new Composition(0.4, 0.6);
        var linear = new MixtureOptions { EstimateForUnknownPairs = InteractionEstimate.Linear };

        Assert.ThrowsException<UnknownFluidException>(() => MultiFluidModel.Create(["Water", "Neon"], composition));

        MultiFluidModel estimated = MultiFluidModel.Create(["Water", "Neon"], composition, linear);
        double expected = 0.4 * Fluid.LoadPure("Water").Constant(Property.ReducingTemperature)
            + 0.6 * Fluid.LoadPure("Neon").Constant(Property.ReducingTemperature);
        Assert.AreEqual(expected, estimated.Constant(Property.ReducingTemperature), 1e-3 * expected);
    }

    [TestMethod]
    public void The_rule_of_Lorentz_and_Berthelot_leaves_all_parameters_at_1()
    {
        var options = new MixtureOptions { EstimateForUnknownPairs = InteractionEstimate.LorentzBerthelot };

        BinaryInteraction pair = MultiFluidModel
            .Create(["Water", "Neon"], new Composition(0.4, 0.6), options)
            .InteractionBetween(0, 1);

        Assert.AreEqual((1.0, 1.0, 1.0, 1.0), (
            pair.TemperatureBeta, pair.TemperatureGamma, pair.VolumeBeta, pair.VolumeGamma));
        Assert.AreEqual(0, pair.DepartureFactor);
    }

    [TestMethod]
    public void Predefined_mixtures_are_found_with_their_ending_as_in_the_list_or_in_capitals()
    {
        // The file of CoolProp has 154 entries. Seven of them are in it twice. Another file has 36 more blends.
        Assert.AreEqual(147 + 36, PredefinedMixtures.All.Count());
        Assert.IsNotNull(PredefinedMixtures.Find("R410A.mix"));
        Assert.IsNotNull(PredefinedMixtures.Find("R410A.MIX"));
        Assert.IsNull(PredefinedMixtures.Find("r410a.mix"));
        Assert.IsNull(PredefinedMixtures.Find("R410A"));
        CollectionAssert.AreEqual(
            (string[])["R32", "R125"], PredefinedMixtures.Find("R410A.mix")!.Fluids.ToArray());
    }

    [TestMethod]
    public void Most_predefined_mixtures_have_parameters_for_all_their_pairs()
    {
        // 31 of the others belong to CoolProp, which refuses them as well. 11 are blends that CoolProp does not know.
        int complete = PredefinedMixtures.All.Count(mixture =>
        {
            try
            {
                MultiFluidModel.Create(mixture.Fluids, mixture.Composition);
                return true;
            }
            catch (UnknownFluidException)
            {
                return false;
            }
        });

        Assert.AreEqual(116 + 25, complete);
    }
}
