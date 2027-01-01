using CoolPropSharp.Tests.Mixtures.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Processes;

/// <summary>Checks <see cref="DeadState"/>.</summary>
[TestClass]
public sealed class DeadStateTests
{
    private const double Ambient = 298.15;
    private const double Atmosphere = 101_325;
    private static readonly double[] s_temperatures = [230, 298.15, 350, 500];
    private static readonly double[] s_pressures = [2e4, 101_325, 3e6, 4e7];

    [TestMethod]
    [DataRow("Water")]
    [DataRow("Nitrogen")]
    [DataRow("R134a")]
    [DataRow("Methane[0.8]&Ethane[0.2]")]
    public void Both_exergies_are_exactly_zero_in_the_dead_state(string fluid)
    {
        FluidState state = Fluid.Load(fluid).StateAt(Property.Temperature, Ambient, Property.Pressure, Atmosphere);
        var environment = new DeadState(state);

        Assert.AreSame(state, environment.State);
        Assert.AreEqual(0, environment.MassFlowExergyOf(state));
        Assert.AreEqual(0, environment.MassClosedExergyOf(state));
        Assert.AreEqual(0, environment.MolarFlowExergyOf(state));
        Assert.AreEqual(0, environment.MolarClosedExergyOf(state));
    }

    [TestMethod]
    [DataRow("Nitrogen")]
    [DataRow("CarbonDioxide")]
    [DataRow("Methane[0.8]&Nitrogen[0.2]")]
    public void The_exergies_fulfil_their_definitions(string fluid)
    {
        (FluidModel model, DeadState environment) = EnvironmentOf(fluid);
        FluidState dead = environment.State;
        foreach (FluidState state in StatesOf(model))
        {
            double flow = environment.MassFlowExergyOf(state);
            double closed = environment.MassClosedExergyOf(state);

            double entropyRise = state.MassEntropy - dead.MassEntropy;
            double rounding = 1e-9 * (Math.Abs(state.MassEnthalpy) + Ambient * Math.Abs(state.MassEntropy) + 1e5);
            Assert.AreEqual(state.MassEnthalpy - dead.MassEnthalpy - Ambient * entropyRise, flow, rounding);
            // The flow also carries the work against the environment: (p - p0)·v.
            Assert.AreEqual((state.Pressure - Atmosphere) / state.MassDensity, flow - closed, rounding);
            Assert.AreEqual(flow * model.MolarMass, environment.MolarFlowExergyOf(state), rounding * model.MolarMass);
            Assert.AreEqual(closed * model.MolarMass, environment.MolarClosedExergyOf(state), rounding * model.MolarMass);
        }
    }

    [TestMethod]
    [DataRow("Water")]
    [DataRow("Nitrogen")]
    [DataRow("CarbonDioxide")]
    [DataRow("R134a")]
    public void The_exergy_of_a_closed_system_is_never_negative(string fluid)
    {
        (FluidModel model, DeadState environment) = EnvironmentOf(fluid);

        foreach (FluidState state in StatesOf(model))
        {
            Assert.IsTrue(environment.MassClosedExergyOf(state) > -1e-6, $"{state}");
        }
    }

    [TestMethod]
    public void The_exergy_of_a_thin_gas_is_that_of_an_ideal_gas()
    {
        FluidModel argon = Fluid.Load("Argon");
        var environment = new DeadState(argon.StateAt(Property.Temperature, 300, Property.Pressure, 100));
        double gasConstant = argon.Constant(Property.GasConstant) / argon.MolarMass;
        FluidState state = argon.StateAt(Property.Temperature, 450, Property.Pressure, 250);

        double flow = environment.MassFlowExergyOf(state);
        double closed = environment.MassClosedExergyOf(state);

        double thermal = 2.5 * gasConstant * (450 - 300 - 300 * Math.Log(450.0 / 300));
        double mechanical = gasConstant * 300 * Math.Log(250.0 / 100);
        EquilibriumAssert.AreClose(thermal + mechanical, flow, 1e-5);
        EquilibriumAssert.AreClose(
            thermal + mechanical - gasConstant * 450 * (1 - 100.0 / 250), closed, 1e-5);
    }

    [TestMethod]
    [DataRow("Nitrogen", 400.0, 2e7)]
    [DataRow("CarbonDioxide", 450.0, 5e6)]
    [DataRow("PR::Methane[0.7]&Propane[0.3]", 400.0, 3e6)]
    public void The_flow_exergy_is_the_work_on_a_reversible_way(string fluid, double temperature, double pressure)
    {
        // Heat leaves at constant pressure through an engine, then the gas expands at the temperature of the environment. This way only
        // needs heat capacities and densities.
        (FluidModel model, DeadState environment) = EnvironmentOf(fluid);
        FluidState StateOf(double at, double under) => model.StateAt(Property.Temperature, at, Property.Pressure, under);
        double ofHeat = Integral(
            at => StateOf(at, pressure).MassIsobaricHeatCapacity * (1 - Ambient / at), Ambient, temperature);
        double ofExpansion = Integral(
            logPressure => Math.Exp(logPressure) / StateOf(Ambient, Math.Exp(logPressure)).MassDensity,
            Math.Log(Atmosphere),
            Math.Log(pressure));

        EquilibriumAssert.AreClose(
            ofHeat + ofExpansion, environment.MassFlowExergyOf(StateOf(temperature, pressure)), 1e-7);
    }

    [TestMethod]
    public void A_reversible_engine_between_two_states_gives_the_difference()
    {
        // Evaporation takes the heat h" - h' at one temperature, of which a Carnot engine makes the share 1 - T0/T.
        (FluidModel water, DeadState environment) = EnvironmentOf("Water");
        FluidState liquid = water.StateAt(Property.Temperature, 450, Property.MolarQuality, 0);
        FluidState vapour = water.StateAt(Property.Temperature, 450, Property.MolarQuality, 1);
        FluidState wet = water.StateAt(Property.Temperature, 450, Property.MassQuality, 0.25);

        double work = environment.MassFlowExergyOf(vapour) - environment.MassFlowExergyOf(liquid);

        EquilibriumAssert.AreClose(
            (vapour.MassEnthalpy - liquid.MassEnthalpy) * (1 - Ambient / 450), work, 1e-8);
        EquilibriumAssert.AreClose(
            environment.MassFlowExergyOf(liquid) + 0.25 * work, environment.MassFlowExergyOf(wet), 1e-10);
    }

    [TestMethod]
    public void The_exergy_does_not_depend_on_the_zero_of_enthalpy()
    {
        double Exergy(ReferenceState reference)
        {
            FluidModel fluid = Fluid.LoadPure("R134a").WithReferenceState(reference);
            var environment = new DeadState(fluid.StateAt(Property.Temperature, Ambient, Property.Pressure, Atmosphere));
            return environment.MassFlowExergyOf(fluid.StateAt(Property.Temperature, 350, Property.Pressure, 1e6));
        }

        EquilibriumAssert.AreClose(Exergy(ReferenceState.Ashrae), Exergy(ReferenceState.Iir), 1e-9);
    }

    [TestMethod]
    public void A_state_of_another_model_is_refused()
    {
        MixtureModel mixture = Fluid.LoadMixture(["Methane", "Ethane"], new Composition(0.5, 0.5));
        FluidState whole = mixture.StateAt(Property.Temperature, 200, Property.Pressure, 1e6);
        var environment = new DeadState(whole);
        FluidState other = Fluid.Load("Nitrogen").StateAt(Property.Temperature, 300, Property.Pressure, 1e5);
        FluidState otherComposition = mixture.WithComposition(new Composition(0.6, 0.4))
            .StateAt(Property.Temperature, 300, Property.Pressure, 1e5);

        AssertIsRefused(other);
        AssertIsRefused(otherComposition);
        AssertIsRefused(((MixtureState)whole).Liquid!);
        Assert.ThrowsException<ArgumentNullException>(() => new DeadState(null!));
        Assert.ThrowsException<ArgumentNullException>(() => environment.MassFlowExergyOf(null!));

        void AssertIsRefused(FluidState state)
        {
            Assert.ThrowsException<ArgumentException>(() => environment.MassFlowExergyOf(state));
            Assert.ThrowsException<ArgumentException>(() => environment.MassClosedExergyOf(state));
            Assert.ThrowsException<ArgumentException>(() => environment.MolarFlowExergyOf(state));
            Assert.ThrowsException<ArgumentException>(() => environment.MolarClosedExergyOf(state));
        }
    }

    [TestMethod]
    public void The_same_fluid_with_another_reference_state_is_refused()
    {
        FluidModel one = Fluid.LoadPure("R134a").WithReferenceState(ReferenceState.Ashrae);
        FluidModel two = Fluid.LoadPure("R134a");
        var environment = new DeadState(one.StateAt(Property.Temperature, 300, Property.Pressure, 1e5));

        ArgumentException refusal = Assert.ThrowsException<ArgumentException>(
            () => environment.MassFlowExergyOf(two.StateAt(Property.Temperature, 350, Property.Pressure, 1e5)));

        StringAssert.Contains(refusal.Message, "another zero");
    }

    /// <summary>The integral of a smooth function by the rule of Simpson.</summary>
    private static double Integral(Func<double, double> function, double from, double to)
    {
        const int Intervals = 200;
        double width = (to - from) / Intervals;
        return width / 6 * Enumerable.Range(0, Intervals)
            .Select(i => from + i * width)
            .Sum(start => function(start) + 4 * function(start + width / 2) + function(start + width));
    }

    private static (FluidModel Model, DeadState Ambient) EnvironmentOf(string fluid)
    {
        FluidModel model = Fluid.Load(fluid);
        return (model, new DeadState(model.StateAt(Property.Temperature, Ambient, Property.Pressure, Atmosphere)));
    }

    private static IEnumerable<FluidState> StatesOf(FluidModel model) =>
        from temperature in s_temperatures
        where temperature >= model.Constant(Property.MinimumTemperature)
        from pressure in s_pressures
        select model.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
}
