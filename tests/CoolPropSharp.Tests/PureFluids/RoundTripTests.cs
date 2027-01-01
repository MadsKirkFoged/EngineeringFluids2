using System.Collections.Concurrent;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Takes states on a grid, for all fluids, and asks for a state with two of their properties. The answer must have
/// these two properties. This needs no reference values, and it also holds where several states have both.
/// </summary>
[TestClass]
public class RoundTripTests
{
    /// <summary>Allowed error, relative or as a part of the typical size of an energy.</summary>
    private const double Tolerance = 1e-7;

    private static readonly (Property, Property)[] s_pairs =
    [
        (T, P), (T, Rho), (T, H), (T, S), (T, U),
        (P, Rho), (P, H), (P, S), (P, U),
        (Rho, H), (Rho, S), (Rho, U),
        (H, S),
    ];

    /// <summary>T and P do not tell how much of a boiling fluid is liquid.</summary>
    private static readonly (Property, Property)[] s_pairsForBoiling = [.. s_pairs.Where(pair => pair is not (T, P))];

    private static readonly string[] s_blends = ["Air", "R404A", "R407C", "R410A", "R507A", "SES36"];

    [TestMethod]
    public void Every_pair_leads_to_a_uniform_state_with_both_properties() => ForAllFluids((fluid, failures) =>
    {
        double critical = fluid.Constant(Property.CriticalTemperature);
        double lowest = LowestTemperature(fluid);
        double hot = Math.Min(1.05 * critical, fluid.Constant(Property.MaximumTemperature));
        foreach (double temperature in new[] { lowest + 0.3 * (critical - lowest), 0.95 * critical, hot })
        {
            foreach (double reducedPressure in new[] { 0.01, 0.5, 1.3, 5 })
            {
                CheckPairs(fluid, Uniform(fluid, temperature, reducedPressure), s_pairs, failures);
            }
        }
    });

    [TestMethod]
    public void Every_pair_leads_to_a_boiling_state_with_both_properties() => ForAllFluids((fluid, failures) =>
    {
        foreach (double reducedPressure in new[] { 0.01, 0.5, 0.95 })
        {
            foreach (double quality in new[] { 0.001, 0.4, 0.999 })
            {
                CheckPairs(fluid, Boiling(fluid, reducedPressure, quality), s_pairsForBoiling, failures);
            }
        }
    });

    [TestMethod]
    public void Every_pair_leads_to_a_state_with_both_properties_just_below_the_critical_point() =>
        ForAllFluids((fluid, failures) =>
        {
            foreach (double reducedPressure in new[] { 0.9992, 0.9998 })
            {
                CheckPairs(fluid, Boiling(fluid, reducedPressure, 0.4), s_pairsForBoiling, failures);
            }
        });

    [TestMethod]
    public void Density_and_an_energy_lead_to_a_state_with_both_for_an_extremely_dense_or_thin_fluid() =>
        ForAllFluids((fluid, failures) =>
        {
            double temperature = Math.Min(
                1.5 * fluid.Constant(Property.CriticalTemperature), fluid.Constant(Property.MaximumTemperature));
            double critical = fluid.Constant(Property.CriticalMolarDensity);
            foreach (double density in new[] { 1e-9 * critical, 2.5 * critical })
            {
                PureFluidState State() => fluid.StateAt(T, temperature, Rho, density);
                CheckPairs(fluid, State, [(T, S), (Rho, H), (Rho, S), (Rho, U)], failures);
            }
        });

    [TestMethod]
    public void An_imposed_phase_that_is_true_does_not_change_the_state() => ForAllFluids((fluid, failures) =>
    {
        double temperature = 0.9 * fluid.Constant(Property.CriticalTemperature);
        foreach ((Phase phase, double reducedPressure) in new[] { (Phase.Gas, 0.05), (Phase.Liquid, 0.9) })
        {
            CheckPairs(fluid, Uniform(fluid, temperature, reducedPressure), s_pairs, failures, phase);
        }
    });

    [TestMethod]
    public void The_two_ends_of_the_boiling_range_of_a_blend_are_found_from_every_property()
    {
        foreach (string name in s_blends)
        {
            PureFluidModel blend = Fluid.LoadPure(name);
            foreach (double reducedPressure in new[] { 0.01, 0.5, 0.9, 0.99 })
            {
                foreach (int quality in new[] { 0, 1 })
                {
                    PureFluidState state = Boiling(blend, reducedPressure, quality)();
                    var guess = new StartingGuess(Temperature: state.Temperature);
                    foreach (Property property in new[] { T, P, Rho, H, S })
                    {
                        PureFluidState again = blend.StateNear(guess, property, state[property], Q, quality);

                        Assert.IsTrue(
                            Error(blend, property, again, state) < Tolerance, $"{name}, {property}, {reducedPressure}");
                    }
                }
            }
        }
    }

    [TestMethod]
    [DataRow("Water")]
    [DataRow("R134a")]
    [DataRow("Air")]
    public void A_density_that_no_fluid_can_have_is_refused(string name)
    {
        const double Impossible = 1e30;
        PureFluidModel fluid = Fluid.LoadPure(name);

        Assert.ThrowsException<OutOfRangeException>(() => fluid.StateAt(P, 6619200, Rho, Impossible));
        foreach (Property energy in new[] { H, S, U })
        {
            Assert.ThrowsException<OutOfRangeException>(() => fluid.StateAt(Rho, Impossible, energy, 1e4));
        }
    }

    private static Func<PureFluidState> Uniform(PureFluidModel fluid, double temperature, double reducedPressure) =>
        () => fluid.StateAt(T, temperature, P, reducedPressure * fluid.Constant(Property.CriticalPressure));

    private static Func<PureFluidState> Boiling(PureFluidModel fluid, double reducedPressure, double quality) =>
        () => fluid.StateAt(P, reducedPressure * fluid.Constant(Property.CriticalPressure), Q, quality);

    private static double LowestTemperature(PureFluidModel fluid) => Math.Max(
        fluid.Constant(Property.TriplePointTemperature), fluid.Constant(Property.MinimumTemperature));

    private static void ForAllFluids(Action<PureFluidModel, ConcurrentBag<string>> check)
    {
        var failures = new ConcurrentBag<string>();
        Parallel.ForEach(Fluid.Names, name => check(Fluid.LoadPure(name), failures));
        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures.Order().Take(30)));
    }

    /// <summary>
    /// Goes back from two properties of a state to a state. A state that does not exist, for example ice, is left out.
    /// </summary>
    private static void CheckPairs(
        PureFluidModel fluid,
        Func<PureFluidState> stateOrRefusal,
        (Property, Property)[] pairs,
        ConcurrentBag<string> failures,
        Phase? phase = null)
    {
        PureFluidState state;
        try
        {
            state = stateOrRefusal();
        }
        catch (OutOfRangeException)
        {
            return;
        }

        if (state.Temperature < LowestTemperature(fluid))
        {
            // The saturation curve goes on below the triple point, but only temperature and pressure lead there.
            return;
        }

        foreach ((Property first, Property second) in pairs)
        {
            string what = $"{fluid.Name}: {first} = {state[first]:R}, {second} = {state[second]:R}, {phase}";
            try
            {
                PureFluidState again = fluid.StateAt(first, state[first], second, state[second], phase);
                double error = Math.Max(Error(fluid, first, again, state), Error(fluid, second, again, state));
                if (!(error < Tolerance))
                {
                    failures.Add($"{what}: error {error:E1}");
                }
            }
            catch (Exception exception)
            {
                failures.Add($"{what}: {exception.Message}");
            }
        }
    }

    private static double Error(PureFluidModel fluid, Property property, PureFluidState actual, PureFluidState expected)
    {
        double gasConstant = fluid.Constant(Property.GasConstant);
        double size = property switch
        {
            Property.MolarEntropy => gasConstant,
            Property.MolarEnthalpy or Property.MolarInternalEnergy =>
                gasConstant * fluid.Constant(Property.CriticalTemperature),
            _ => Math.Abs(expected[property]),
        };
        return Math.Abs(actual[property] - expected[property]) / size;
    }
}
