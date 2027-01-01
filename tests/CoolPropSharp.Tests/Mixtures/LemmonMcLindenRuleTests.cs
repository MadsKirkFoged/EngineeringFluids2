using System.Text.Json;
using System.Text.RegularExpressions;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Mixtures.Interactions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>
/// Checks the estimate of E. W. Lemmon and M. O. McLinden: its formula, what it refuses, and how close it comes to fitted
/// parameters.
/// </summary>
[TestClass]
public sealed partial class LemmonMcLindenRuleTests
{
    private static readonly MixtureOptions s_estimate = new()
    {
        EstimateForUnknownPairs = InteractionEstimate.LemmonMcLinden,
    };

    public TestContext TestContext { get; set; } = null!;

    /// <summary>Propane has the smaller dipole moment, so it is fluid 1 in eq. (4), wherever it stands in the mixture.</summary>
    [TestMethod]
    [DataRow("n-Propane", "R32")]
    [DataRow("R32", "n-Propane")]
    public void The_reducing_temperature_follows_from_the_printed_formula(string first, string second)
    {
        PureFluidModel propane = Fluid.LoadPure("n-Propane");
        PureFluidModel r32 = Fluid.LoadPure("R32");
        double ratio = propane.Constant(Property.CriticalTemperature) / r32.Constant(Property.CriticalTemperature);
        double exponent = ratio * r32.Constant(Property.CriticalPressure) * r32.Constant(Property.AcentricFactor)
            / (propane.Constant(Property.CriticalPressure) * propane.Constant(Property.AcentricFactor));
        double zeta = (40.4 - 25.03 * Math.Pow(2, exponent)) / ratio;

        BinaryInteraction pair = Estimate(first, second, InteractionEstimate.LemmonMcLinden);

        Assert.AreEqual(-106, zeta, 1);
        Assert.AreEqual(1, pair.TemperatureBeta);
        Assert.AreEqual(1, pair.VolumeBeta);
        Assert.AreEqual(0, pair.DepartureFactor);
        (double t1, double t2) = (ReducingTemperature(first), ReducingTemperature(second));
        double expected = (t1 + t2) / 2 + zeta / 4;
        Assert.AreEqual(expected, AtHalf(pair, t1, t2), 1e-10 * expected);
        Assert.AreEqual(
            Estimate(first, second, InteractionEstimate.Linear).VolumeGamma, pair.VolumeGamma, 1e-6, "The volume is linear.");
    }

    [TestMethod]
    [DataRow("R218", "R22", "dipole moment of R218")]
    [DataRow("Argon", "R14", "same dipole moment")]
    [DataRow("Xenon", "R41", "too different")]
    [DataRow("Methane", "R40", "too different")]
    [DataRow("Nitrogen", "R22", "too different")]
    [DataRow("CarbonMonoxide", "R134a", "too different")]
    [DataRow("Hydrogen", "Ethanol", "too different")]
    public void It_is_refused_where_it_cannot_be_used(string first, string second, string reason)
    {
        var error = Assert.ThrowsException<UnknownFluidException>(
            () => Estimate(first, second, InteractionEstimate.LemmonMcLinden));

        StringAssert.Contains(error.Message, reason);
        StringAssert.Contains(error.Message, "InteractionEstimate.Linear");
    }

    [TestMethod]
    public void Without_an_option_the_refusal_names_it()
    {
        var error = Assert.ThrowsException<UnknownFluidException>(
            () => MultiFluidModel.Create(["R22", "n-Butane"], new Composition(0.5, 0.5)));

        StringAssert.Contains(error.Message, "R22");
        StringAssert.Contains(error.Message, "MixtureOptions.EstimateForUnknownPairs");
        StringAssert.Contains(error.Message, "InteractionEstimate.LemmonMcLinden");
    }

    [TestMethod]
    public void Every_dipole_moment_belongs_to_a_fluid_and_names_a_described_source()
    {
        DataNode file = DataNode.ParseAll(
            DataArchive.ReadText("mixtures/dipole-moments.json"), "dipole-moments.json").Single();

        DataNode[] entries = [.. file.Children("fluids")];
        foreach (DataNode entry in entries)
        {
            FluidData fluid = FluidLibrary.Shipped.Find(entry.Text("name"));
            Assert.AreEqual(entry.Text("cas_number"), fluid.Identity.CasNumber);
            Assert.AreEqual(entry.Number("dipole_moment"), DipoleMoments.Find(fluid));
            Assert.IsTrue(DipoleMoments.Find(fluid) is >= 0 and < 3, fluid.Identity.Name);
            Assert.IsTrue(file.Child("sources").Has(entry.Text("source")), fluid.Identity.Name);
        }

        Assert.AreEqual(93, entries.Length);
    }

    [TestMethod]
    public void A_model_tells_which_of_its_pairs_are_estimated()
    {
        MultiFluidModel model = MultiFluidModel.Create(
            ["R32", "R134a", "R22", "n-Butane"], new Composition(0.2, 0.3, 0.4, 0.1), s_estimate);

        CollectionAssert.AreEqual((List<(int, int)>)[(2, 3)], model.EstimatedPairs.ToList());
        Assert.AreEqual(InteractionEstimate.LemmonMcLinden, model.InteractionBetween(3, 2).Estimate);
        Assert.IsNull(model.InteractionBetween(0, 1).Estimate);
        Assert.AreEqual(1, model.WithComposition(new Composition(0.1, 0.1, 0.1, 0.7)).EstimatedPairs.Count);

        MultiFluidModel changed = model.WithInteraction(2, 3, model.InteractionBetween(2, 3) with { TemperatureGamma = 0.95 });
        Assert.AreEqual(0, changed.EstimatedPairs.Count, "The user's own parameters are not an estimate.");
    }

    /// <summary>
    /// The deviation of the reducing temperature of a mixture with equal amounts from that with fitted parameters, on average. The
    /// limits are the measured values, rounded up. The added pairs whose parameters are known to be less exact are left out, because
    /// they are no good measure for a rule.
    /// </summary>
    [TestMethod]
    public void It_is_better_than_the_linear_rule_for_hydrocarbons_with_refrigerants_and_not_for_other_kinds()
    {
        Dictionary<string, Comparison[]> kinds = Comparisons().Where(one => !one.IsLessExact)
            .GroupBy(one => one.Kind).ToDictionary(kind => kind.Key, kind => kind.ToArray());
        foreach ((string kind, Comparison[] pairs) in kinds)
        {
            TestContext.WriteLine(
                $"{kind}: {pairs.Length} pairs, estimate {Mean(pairs, one => one.Estimate):F2} %, linear "
                + $"{Mean(pairs, one => one.Linear):F2} %, better for {pairs.Count(one => one.Estimate < one.Linear)}");
        }

        Comparison[] withHydrocarbon = kinds["hydrocarbon + refrigerant"];
        Assert.IsTrue(withHydrocarbon.Length > 70);
        Assert.IsTrue(Mean(withHydrocarbon, one => one.Estimate) < 1.7);
        Assert.IsTrue(Mean(withHydrocarbon, one => one.Linear) > 3.5);

        Comparison[] refrigerants = kinds["refrigerant + refrigerant"];
        Assert.IsTrue(Mean(refrigerants, one => one.Estimate) < 1);
        Assert.IsTrue(Mean(refrigerants, one => one.Linear) > 1.4);

        // For carbon dioxide there is no difference that matters.
        Assert.AreEqual(Mean(kinds["CO2 + any"], one => one.Linear), Mean(kinds["CO2 + any"], one => one.Estimate), 0.1);

        Comparison[] hydrocarbons = kinds["hydrocarbon + hydrocarbon"];
        Assert.IsTrue(Mean(hydrocarbons, one => one.Estimate) > Mean(hydrocarbons, one => one.Linear));
        Assert.IsTrue(Mean(kinds["others"], one => one.Estimate) > Mean(kinds["others"], one => one.Linear));
    }

    /// <summary>Hydrogen chloride with methanol, which is refused, would be wrong by 32 %.</summary>
    [TestMethod]
    public void Where_it_is_not_refused_it_is_never_far_from_the_fitted_parameters() =>
        Assert.IsTrue(Comparisons().Max(one => one.Estimate) < 18.1);

    private sealed record Comparison(string Kind, double Estimate, double Linear, bool IsLessExact);

    /// <summary>The names of the pairs with a "tier" in the file of added pairs, in the order of the file.</summary>
    private static HashSet<(string, string)> LessExactPairs()
    {
        using JsonDocument file = JsonDocument.Parse(DataArchive.ReadText("mixtures/added_binary_pairs.json"));
        return [.. file.RootElement.EnumerateArray().Where(pair => pair.TryGetProperty("tier", out _)).Select(
            pair => (pair.GetProperty("Name1").GetString()!, pair.GetProperty("Name2").GetString()!))];
    }

    private static double Mean(Comparison[] pairs, Func<Comparison, double> value) => pairs.Average(value);

    private static IEnumerable<Comparison> Comparisons()
    {
        HashSet<(string, string)> lessExact = LessExactPairs();
        FluidData[] fluids = [.. Fluid.Names.Select(FluidLibrary.Shipped.Find)];
        foreach (FluidData first in fluids)
        {
            foreach (FluidData second in fluids.TakeWhile(fluid => fluid != first))
            {
                BinaryInteraction? fitted = BinaryPairLibrary.Shipped.Find(first, second);
                if (fitted is null or { TemperatureGamma: 1, TemperatureBeta: 1 }) // Not fitted, but set to 1.
                {
                    continue;
                }

                BinaryInteraction estimate;
                try
                {
                    estimate = EstimatedInteraction.Of(first, second, InteractionEstimate.LemmonMcLinden);
                }
                catch (UnknownFluidException)
                {
                    continue;
                }

                BinaryInteraction linear = EstimatedInteraction.Of(first, second, InteractionEstimate.Linear);
                (string a, string b) = (first.Identity.Name, second.Identity.Name);
                yield return new Comparison(
                    KindOf(first, second), Percent(estimate), Percent(linear), lessExact.Contains((a, b)) || lessExact.Contains((b, a)));

                double Percent(BinaryInteraction pair)
                {
                    double t1 = first.EquationOfState.Reducing.Temperature;
                    double t2 = second.EquationOfState.Reducing.Temperature;
                    return 100 * Math.Abs(AtHalf(pair, t1, t2) / AtHalf(fitted, t1, t2) - 1);
                }
            }
        }
    }

    private static string KindOf(FluidData first, FluidData second)
    {
        string[] kinds = [.. new[] { KindOf(first), KindOf(second) }.Order(StringComparer.Ordinal)];
        return kinds.Contains("CO2") ? "CO2 + any" : kinds.Contains("other") ? "others" : string.Join(" + ", kinds);
    }

    private static string KindOf(FluidData fluid) => fluid.Identity.Name switch
    {
        "CarbonDioxide" => "CO2",
        "SulfurHexafluoride" or "RC318" => "refrigerant",
        var name when RefrigerantNumber().IsMatch(name) => "refrigerant",
        _ => Hydrocarbon().IsMatch(fluid.Identity.Formula) ? "hydrocarbon" : "other",
    };

    [GeneratedRegex("^R[0-9]")]
    private static partial Regex RefrigerantNumber();

    [GeneratedRegex("^C_\\{[0-9]+\\}H_\\{[0-9]+\\}$")]
    private static partial Regex Hydrocarbon();

    private static double ReducingTemperature(string fluid) =>
        FluidLibrary.Shipped.Find(fluid).EquationOfState.Reducing.Temperature;

    /// <summary>The reducing temperature in K for equal amounts of both fluids.</summary>
    private static double AtHalf(BinaryInteraction pair, double first, double second)
    {
        double beta = pair.TemperatureBeta;
        return (first + second) / 4 + beta * pair.TemperatureGamma / (beta * beta + 1) * Math.Sqrt(first * second);
    }

    private static BinaryInteraction Estimate(string first, string second, InteractionEstimate rule) =>
        EstimatedInteraction.Of(FluidLibrary.Shipped.Find(first), FluidLibrary.Shipped.Find(second), rule);
}
