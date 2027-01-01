using System.Collections.Concurrent;
using CoolPropSharp.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Goes back from two properties of a state to a state, for all fluids, where the fast searches are most likely to go wrong. The
/// answer must have both properties, it must be stable, and a given temperature must come back unchanged.
/// </summary>
/// <remarks>
/// This is stricter than <see cref="RoundTripTests"/>, which allows a tenfold error and does not look at the stability. A fast
/// search that stops between liquid and vapour may reproduce both properties, so only the stability reveals it.
/// </remarks>
[TestClass]
public sealed class DifficultRoundTripTests
{
    /// <summary>Allowed error, relative or as a part of the typical size of an energy.</summary>
    private const double Tolerance = 1.1e-8;

    private static readonly (Property, Property)[] s_pressureAndEnergy = [(P, H), (P, S), (P, U)];

    private static readonly (Property, Property)[] s_temperatureAndEnergy = [(T, H), (T, S), (T, U)];

    private static readonly (Property, Property)[] s_mostPairs =
        [(T, P), .. s_temperatureAndEnergy, .. s_pressureAndEnergy, (P, Rho)];

    [TestMethod]
    public void A_cold_liquid_close_below_the_critical_pressure_is_found() => ForAllFluids(LoadAccurate, (fluid, check) =>
    {
        foreach (double reducedPressure in new[] { 0.97, 0.999, 1 - 1e-4, 1 - 1e-6 })
        {
            foreach (double part in new[] { 0.05, 0.2, 0.4, 0.6, 0.8 })
            {
                check.RoundTrips(TemperatureAt(fluid, part), reducedPressure, s_pressureAndEnergy);
            }
        }
    });

    [TestMethod]
    public void A_nearly_critical_fluid_is_found() => ForAllFluids(LoadAccurate, CheckNearlyCritical);

    [TestMethod]
    public void A_nearly_critical_fluid_is_found_with_SRK() => ForAllFluids(LoadSrk, CheckNearlyCritical);

    [TestMethod]
    public void A_nearly_critical_fluid_is_found_with_Peng_Robinson() =>
        ForAllFluids(LoadPengRobinson, CheckNearlyCritical);

    [TestMethod]
    public void Liquids_and_gases_are_found_with_SRK() => ForAllFluids(LoadSrk, CheckOrdinary);

    [TestMethod]
    public void Liquids_and_gases_are_found_with_Peng_Robinson() => ForAllFluids(LoadPengRobinson, CheckOrdinary);

    [TestMethod]
    public void Enthalpy_and_entropy_lead_to_a_stable_fluid() => ForAllFluids(LoadAccurate, (fluid, check) =>
    {
        double highest = fluid.Equations.Limits.MaximumPressure / fluid.Equations.Limits.CriticalPressure;
        foreach (double part in new[] { 0.02, 0.1, 0.3, 0.45, 0.6, 0.9, 1.1 })
        {
            foreach (double reducedPressure in new[] { 0.3, 0.99, 2, 10, 0.5 * highest, highest })
            {
                check.RoundTrips(TemperatureAt(fluid, part), reducedPressure, [(H, S)]);
            }
        }
    });

    /// <summary>
    /// The saturation curve ends at the triple point or shortly below. Beyond its end a mixture may be refused, but the state at
    /// another temperature is no answer.
    /// </summary>
    [TestMethod]
    public void A_mixture_below_the_triple_point_keeps_its_temperature_or_is_refused() =>
        ForAllFluids(LoadAccurate, (fluid, check) =>
        {
            double triple = fluid.Equations.Limits.TripleTemperature;
            SaturatedEnergies energies = new(fluid, triple);
            foreach (double part in new[] { 0.8, 0.95, 0.999, 1 - 1e-6 })
            {
                foreach (Property energy in new[] { H, S, U })
                {
                    foreach (double quality in new[] { 0.01, 0.5, 0.99 })
                    {
                        check.IsRightOrRefused(part * triple, energy, energies.At(energy, quality));
                    }
                }
            }
        });

    private static void CheckNearlyCritical(PureFluidModel fluid, Checker check)
    {
        double critical = fluid.Equations.Limits.CriticalTemperature;
        foreach (double temperature in new[] { 0.99, 0.9995, 1 + 1e-4, 1.001, 1.02 })
        {
            foreach (double reducedPressure in new[] { 0.99, 1 - 1e-5, 1 + 1e-9, 1.001, 1.03 })
            {
                check.RoundTrips(temperature * critical, reducedPressure, s_mostPairs);
            }
        }
    }

    /// <summary>
    /// The search by entropy once began at a density that no cubic equation can have, so a hot fluid at the highest pressure is
    /// included.
    /// </summary>
    private static void CheckOrdinary(PureFluidModel fluid, Checker check)
    {
        FluidLimits limits = fluid.Equations.Limits;
        double highest = limits.MaximumPressure / limits.CriticalPressure;
        foreach (double part in new[] { 0.1, 0.5, 0.9, 1.1, 1.4 })
        {
            foreach (double reducedPressure in new[] { 0.001, 0.5, 0.999, 3 })
            {
                check.RoundTrips(TemperatureAt(fluid, part), reducedPressure, s_mostPairs);
            }
        }

        check.RoundTrips(TemperatureAt(fluid, 1.4), highest, [(T, P), (T, S), .. s_pressureAndEnergy, (P, Rho)]);
    }

    /// <param name="part">0 for the triple point, 1 for the critical point.</param>
    private static double TemperatureAt(PureFluidModel fluid, double part)
    {
        FluidLimits limits = fluid.Equations.Limits;
        double lowest = Math.Max(limits.TripleTemperature, fluid.Constant(Property.MinimumTemperature));
        return Math.Min(lowest + part * (limits.CriticalTemperature - lowest), limits.MaximumTemperature);
    }

    private static PureFluidModel LoadAccurate(string name) => Fluid.LoadPure(name);

    private static PureFluidModel LoadSrk(string name) => (PureFluidModel)Fluid.Load(name + "-SRK");

    private static PureFluidModel LoadPengRobinson(string name) =>
        Fluid.LoadPure(name).WithEquation(GeneralisedEquation.PengRobinson);

    private static void ForAllFluids(Func<string, PureFluidModel> load, Action<PureFluidModel, Checker> check)
    {
        var failures = new ConcurrentBag<string>();
        int states = 0;
        Parallel.ForEach(Fluid.Names, new ParallelOptions { MaxDegreeOfParallelism = 4 }, name =>
        {
            PureFluidModel fluid = load(name);
            var checker = new Checker(fluid, failures);
            check(fluid, checker);
            Interlocked.Add(ref states, checker.States);
        });

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures.Order().Take(30)));
        Assert.IsTrue(states > 5 * Fluid.Names.Count, $"Only {states} states were checked.");
    }

    /// <summary>Energies of a mixture of the liquid and vapour that are in equilibrium at one temperature.</summary>
    private sealed class SaturatedEnergies(PureFluidModel fluid, double temperature)
    {
        private readonly PureFluidState _liquid = fluid.StateAt(T, temperature, Q, 0);
        private readonly PureFluidState _vapour = fluid.StateAt(T, temperature, Q, 1);

        public double At(Property energy, double quality) =>
            _liquid[energy] + quality * (_vapour[energy] - _liquid[energy]);
    }

    /// <summary>Checks the states of one fluid and notes what is wrong.</summary>
    private sealed class Checker(PureFluidModel fluid, ConcurrentBag<string> failures)
    {
        public int States { get; private set; }

        /// <summary>
        /// A state that does not exist, for example ice, is left out. So is one at which the fluid boils by chance.
        /// </summary>
        public void RoundTrips(double temperature, double reducedPressure, (Property, Property)[] pairs)
        {
            PureFluidState state;
            try
            {
                state = fluid.StateAt(T, temperature, P, reducedPressure * fluid.Equations.Limits.CriticalPressure);
            }
            catch (Exception exception) when (exception is OutOfRangeException or AmbiguousStateException)
            {
                return;
            }

            States++;
            foreach ((Property first, Property second) in pairs)
            {
                Compare(first, state[first], second, state[second], mayBeRefused: false);
            }
        }

        public void IsRightOrRefused(double temperature, Property energy, double value)
        {
            States++;
            Compare(T, temperature, energy, value, mayBeRefused: true);
        }

        private void Compare(Property first, double firstValue, Property second, double secondValue, bool mayBeRefused)
        {
            string what = $"{fluid.Name}: {first} = {firstValue:R}, {second} = {secondValue:R}";
            try
            {
                PureFluidState found = fluid.StateAt(first, firstValue, second, secondValue);
                double error = Math.Max(Error(first, found, firstValue), Error(second, found, secondValue));
                if (!(error < Tolerance))
                {
                    failures.Add($"{what}: error {error:E1}");
                }
                else if (!IsStable(found))
                {
                    failures.Add($"{what}: unstable at {found.Temperature} K and {found.MolarDensity} mol/m³");
                }
            }
            catch (FluidPropertyException) when (mayBeRefused)
            {
                // There is no equilibrium at this temperature.
            }
            catch (Exception exception)
            {
                failures.Add($"{what}: {exception.GetType().Name}: {exception.Message}");
            }
        }

        private bool IsStable(PureFluidState state) =>
            state.VapourQuality is not null
            || fluid.Equations.Equation.At(state.Temperature, state.MolarDensity).IsStable;

        /// <summary>A temperature that differs at all is infinitely wrong.</summary>
        private double Error(Property property, PureFluidState actual, double expected)
        {
            double difference = Math.Abs(actual[property] - expected);
            double gasConstant = fluid.Constant(Property.GasConstant);
            return property switch
            {
                T => difference == 0 ? 0 : double.PositiveInfinity,
                S => difference / gasConstant,
                H or U => difference / (gasConstant * fluid.Equations.Limits.CriticalTemperature),
                _ => difference / Math.Abs(expected),
            };
        }
    }


    /// <summary>
    /// Without limits the saturation curve is continued below the triple point. Where the continued pressure stops falling, the search
    /// once went on for ever.
    /// </summary>
    [TestMethod]
    [Timeout(60_000)]
    public void A_pressure_that_the_continued_saturation_curve_does_not_reach_is_refused() => Assert.ThrowsException<OutOfRangeException>(
        () => Fluid.LoadPure("CarbonDioxide", new PureFluidOptions { CheckLimits = false }).StateAt(P, 20_000, Q, 0));
}
