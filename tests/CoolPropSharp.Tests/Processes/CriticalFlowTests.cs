using CoolPropSharp.Tests.Mixtures.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Processes;

/// <summary>Checks <see cref="CriticalFlow"/>.</summary>
[TestClass]
public sealed class CriticalFlowTests
{
    [TestMethod]
    [DataRow("Argon", 150.0)]
    [DataRow("Argon", 300.0)]
    [DataRow("Helium", 300.0)]
    [DataRow("Neon", 600.0)]
    public void A_thin_gas_of_single_atoms_follows_the_closed_formula(string fluid, double temperature)
    {
        const double Pressure = 10;
        FluidModel model = Fluid.Load(fluid);

        CriticalFlow flow = CriticalFlow.From(StateOf(model, Pressure, temperature));

        const double Ratio = 5.0 / 3;
        double factor = Math.Sqrt(Ratio) * Math.Pow(2 / (Ratio + 1), (Ratio + 1) / (2 * (Ratio - 1)));
        double specificGasConstant = model.Constant(Property.GasConstant) / model.MolarMass;
        EquilibriumAssert.AreClose(factor, flow.CriticalFlowFactor, 1e-6);
        EquilibriumAssert.AreClose(factor * Pressure / Math.Sqrt(specificGasConstant * temperature), flow.MassFlux, 1e-6);
        EquilibriumAssert.AreClose(temperature * 2 / (Ratio + 1), flow.Throat.Temperature, 1e-6);
        EquilibriumAssert.AreClose(Pressure * Math.Pow(2 / (Ratio + 1), Ratio / (Ratio - 1)), flow.Throat.Pressure, 1e-6);
    }

    [TestMethod]
    [DataRow("CarbonDioxide", 400.0)]
    [DataRow("CarbonDioxide", 1000.0)]
    [DataRow("Methane", 500.0)]
    [DataRow("n-Propane", 400.0)]
    [DataRow("Nitrogen", 1500.0)]
    public void A_thin_gas_with_a_changing_heat_capacity_follows_the_equations_of_an_ideal_gas(string fluid, double temperature)
    {
        const double Pressure = 10;
        const int Intervals = 2000;
        FluidModel model = Fluid.Load(fluid);
        double specificGasConstant = model.Constant(Property.GasConstant) / model.MolarMass;
        double HeatCapacity(double at) => StateOf(model, Pressure, at).MassIsobaricHeatCapacity;

        // The gas cools down until the lost enthalpy, the integral of cp, is half the square of the speed of sound. The lost entropy, the
        // integral of cp/T, gives the pressure. The last interval is interpolated.
        double step = temperature / 4 / Intervals;
        (double enthalpy, double entropy, double now, double excess) = (0, 0, temperature, double.NegativeInfinity);
        while (true)
        {
            double middle = HeatCapacity(now - step / 2);
            double next = now - step;
            double capacity = HeatCapacity(next);
            double nextEnthalpy = enthalpy + step * middle;
            double nextEntropy = entropy + middle * Math.Log(now / next);
            double sound = capacity / (capacity - specificGasConstant) * specificGasConstant * next;
            double nextExcess = 2 * nextEnthalpy - sound;
            if (nextExcess >= 0)
            {
                double share = excess / (excess - nextExcess);
                (enthalpy, entropy, now) = (
                    enthalpy + share * (nextEnthalpy - enthalpy), entropy + share * (nextEntropy - entropy), now - share * step);
                break;
            }

            (enthalpy, entropy, now, excess) = (nextEnthalpy, nextEntropy, next, nextExcess);
        }

        double throat = Pressure * Math.Exp(-entropy / specificGasConstant);
        double speed = Math.Sqrt(2 * enthalpy);

        CriticalFlow flow = CriticalFlow.From(StateOf(model, Pressure, temperature));

        EquilibriumAssert.AreClose(now, flow.Throat.Temperature, 1e-5);
        EquilibriumAssert.AreClose(throat, flow.Throat.Pressure, 1e-5);
        EquilibriumAssert.AreClose(speed, flow.Speed, 1e-5);
        EquilibriumAssert.AreClose(throat / (specificGasConstant * now) * speed, flow.MassFlux, 1e-5);
    }

    [TestMethod]
    [DataRow("Nitrogen", 1e7, 300.0)]
    [DataRow("Nitrogen", 5e7, 200.0)]
    [DataRow("CarbonDioxide", 1e6, 330.0)]
    [DataRow("CarbonDioxide", 1.2e7, 450.0)]
    [DataRow("Water", 1e7, 900.0)]
    [DataRow("Hydrogen", 2e7, 300.0)]
    [DataRow("R134a", 3e6, 420.0)]
    [DataRow("D6", 9e5, 645.0)]
    [DataRow("MDM", 1.3e6, 566.0)]
    [DataRow("Methane[0.9]&Ethane[0.1]", 5e6, 300.0)]
    [DataRow("GERG2008::Methane[0.9]&Ethane[0.06]&Nitrogen[0.04]", 6e6, 290.0)]
    [DataRow("Ammonia[0.5]&Water[0.5]", 1e6, 500.0)]
    [DataRow("PR::Methane[0.7]&Propane[0.3]", 3e6, 350.0)]
    public void No_other_pressure_gives_a_larger_flow(string fluid, double pressure, double temperature)
    {
        FluidModel model = Fluid.Load(fluid);
        FluidState vessel = StateOf(model, pressure, temperature);

        CriticalFlow flow = CriticalFlow.From(vessel);

        (double best, double largest) = LargestFluxOf(vessel);
        EquilibriumAssert.AreClose(largest, flow.MassFlux, 1e-10);
        EquilibriumAssert.AreClose(best, flow.Throat.Pressure, 1e-4);
    }

    [TestMethod]
    [DataRow("Air", 5e6, 290.0, 1e-9)]
    [DataRow("Methane", 7e6, 300.0, 1e-9)]
    [DataRow("IF97::Water", 1e7, 900.0, 1e-6)]
    [DataRow("SRK::Propane", 1e6, 350.0, 1e-9)]
    [DataRow("R410A.mix", 1e6, 330.0, 1e-9)]
    public void Energy_and_entropy_are_kept_and_the_speed_is_that_of_sound(
        string fluid, double pressure, double temperature, double precisionOfEntropy)
    {
        // IF97 calculates the temperature from the entropy with a separate equation, which fits only roughly.
        FluidState vessel = StateOf(Fluid.Load(fluid), pressure, temperature);

        CriticalFlow flow = CriticalFlow.From(vessel);

        Assert.AreSame(vessel, flow.Stagnation);
        FluidState throat = flow.Throat;
        EquilibriumAssert.AreClose(throat.SpeedOfSound, flow.Speed, 1e-9);
        EquilibriumAssert.AreClose(vessel.MassEntropy, throat.MassEntropy, precisionOfEntropy);
        EquilibriumAssert.AreClose(vessel.MassEnthalpy, throat.MassEnthalpy + flow.Speed * flow.Speed / 2, 1e-9);
        EquilibriumAssert.AreClose(throat.MassDensity * flow.Speed, flow.MassFlux, 1e-14);
    }

    [TestMethod]
    [DataRow("CarbonDioxide", 5e6, 300.0)]
    [DataRow("CarbonDioxide", 1.2e7, 320.0)]
    [DataRow("Water", 1e6, 453.1)]
    [DataRow("Water", 1e7, 300.0)]
    [DataRow("Methane[0.9]&Ethane[0.1]", 5e6, 230.0)]
    public void A_flow_that_condenses_or_boils_before_the_throat_is_refused(string fluid, double pressure, double temperature)
    {
        FluidState vessel = StateOf(Fluid.Load(fluid), pressure, temperature);

        OutOfRangeException refusal = Assert.ThrowsException<OutOfRangeException>(() => CriticalFlow.From(vessel));

        StringAssert.Contains(refusal.Message, "two phases in the throat");
    }

    [TestMethod]
    public void Droplets_behind_the_throat_do_not_matter()
    {
        // At 40 % of the pressure this steam is wet, but the throat has 55 %.
        FluidModel water = Fluid.Load("Water");
        FluidState vessel = StateOf(water, 1e6, 500);
        FluidState behind = water.StateAt(Property.Pressure, 4e5, Property.MassEntropy, vessel.MassEntropy);

        CriticalFlow flow = CriticalFlow.From(vessel);

        Assert.AreEqual(Phase.TwoPhase, behind.Phase);
        Assert.AreNotEqual(Phase.TwoPhase, flow.Throat.Phase);
        EquilibriumAssert.AreClose(flow.Throat.SpeedOfSound, flow.Speed, 1e-9);
    }

    [TestMethod]
    public void A_vessel_with_two_phases_is_refused()
    {
        FluidModel water = Fluid.Load("Water");

        Assert.ThrowsException<OutOfRangeException>(
            () => CriticalFlow.From(water.StateAt(Property.Pressure, 1e6, Property.MassQuality, 0.5)));
        Assert.ThrowsException<OutOfRangeException>(
            () => CriticalFlow.From(water.StateAt(Property.Pressure, 1e6, Property.MassQuality, 1)));
        Assert.ThrowsException<ArgumentNullException>(() => CriticalFlow.From(null!));
    }

    [TestMethod]
    public void A_model_without_a_speed_of_sound_is_refused()
    {
        FluidState oil = StateOf(Fluid.Load("INCOMP::DowJ"), 1e6, 300);

        Assert.ThrowsException<PropertyNotAvailableException>(() => CriticalFlow.From(oil));
    }

    [TestMethod]
    public void A_model_that_finds_no_states_from_pressure_and_entropy_is_refused()
    {
        FluidState water = StateOf(Fluid.Load("BOLLENGIER::Water"), 2e8, 350);

        Assert.ThrowsException<UnsupportedInputException>(() => CriticalFlow.From(water));
    }

    /// <summary>
    /// The largest density times speed on the line of constant entropy, and its pressure. Only densities and enthalpies are used. First,
    /// a dense grid is searched, then the interval around its best point is divided by the golden ratio.
    /// </summary>
    private static (double Pressure, double Flux) LargestFluxOf(FluidState vessel)
    {
        const int Steps = 60;
        const double Lowest = 0.2;
        double GridPressure(int i) => vessel.Pressure * Math.Pow(Lowest, (double)i / Steps);
        int best = Enumerable.Range(1, Steps - 1).MaxBy(i => FluxAt(GridPressure(i)));

        double golden = (Math.Sqrt(5) - 1) / 2;
        (double low, double high) = (GridPressure(best + 1), GridPressure(best - 1));
        for (int i = 0; i < 40; i++)
        {
            double lower = high - golden * (high - low);
            double upper = low + golden * (high - low);
            (low, high) = FluxAt(lower) > FluxAt(upper) ? (low, upper) : (lower, high);
        }

        double pressure = (low + high) / 2;
        return (pressure, FluxAt(pressure));

        double FluxAt(double at)
        {
            FluidState state = vessel.Model.StateAt(Property.Pressure, at, Property.MassEntropy, vessel.MassEntropy);
            return state.Phase == Phase.TwoPhase
                ? 0
                : state.MassDensity * Math.Sqrt(Math.Max(0, 2 * (vessel.MassEnthalpy - state.MassEnthalpy)));
        }
    }

    private static FluidState StateOf(FluidModel model, double pressure, double temperature) =>
        model.StateAt(Property.Pressure, pressure, Property.Temperature, temperature);
}
