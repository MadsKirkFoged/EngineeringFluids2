using CoolPropSharp.Numerics;

namespace CoolPropSharp;

/// <summary>
/// The largest flow that a pressure difference can drive through an ideal nozzle. The fluid flows with the speed of sound in the throat
/// then, and a lower pressure behind the nozzle changes nothing. The flow is also called choked.
/// </summary>
/// <remarks>
/// <code>
/// FluidState vessel = Fluid.Load("Nitrogen").StateAt(Property.Pressure, 5e6, Property.Temperature, 300);
/// CriticalFlow flow = CriticalFlow.From(vessel);
/// double massPerSecond = flow.MassFlux * areaOfThroat;   // kg/s
/// </code>
/// <para>
/// The flow is steady, without friction and without heat, so entropy and total enthalpy are the same in the vessel and in the throat. Real
/// nozzles need a discharge coefficient.
/// </para>
/// <para>
/// <b>Only one phase.</b> If the fluid begins to condense or to boil before it is as fast as sound, it is refused. The throat would be
/// in the two-phase region, and the flow there depends on how fast droplets or bubbles form, which no equation of state knows. So a
/// liquid is refused, unless it is so far above its critical pressure that it does not boil on the way. Droplets behind the
/// throat do not matter.
/// </para>
/// </remarks>
public sealed class CriticalFlow
{
    private CriticalFlow(FluidState stagnation, Section throat)
    {
        Stagnation = stagnation;
        Throat = throat.State;
        Speed = throat.Speed;
        MassFlux = throat.MassFlux;
        double specificGasConstant = stagnation.Model.Constant(Property.GasConstant) / stagnation.Model.MolarMass;
        CriticalFlowFactor = MassFlux * Math.Sqrt(specificGasConstant * stagnation.Temperature) / stagnation.Pressure;
    }

    /// <summary>Calculates the flow out of a large vessel.</summary>
    /// <param name="stagnation">The fluid in the vessel, where it is at rest. It must be a single phase.</param>
    /// <exception cref="OutOfRangeException">
    /// The fluid in the vessel is boiling or has no positive pressure, or a second phase appears before the throat is reached.
    /// </exception>
    /// <exception cref="PropertyNotAvailableException">The model has no entropy or no speed of sound.</exception>
    /// <exception cref="UnsupportedInputException">The model finds no states from pressure and entropy.</exception>
    /// <exception cref="SolutionNotFoundException">
    /// The expansion could not be followed to the throat, for example because the fluid would become colder than the equations allow.
    /// </exception>
    public static CriticalFlow From(FluidState stagnation)
    {
        ArgumentNullException.ThrowIfNull(stagnation);
        if (!(stagnation.Pressure > 0) || HasTwoPhases(stagnation))
        {
            throw new OutOfRangeException(
                $"A critical flow starts from a single phase with a positive pressure, not from {stagnation}. A saturated vapour is "
                + $"refused as well, because its expansion begins with droplets or next to them.");
        }

        return new CriticalFlow(stagnation, new Expansion(stagnation).FindThroat());
    }

    /// <summary>The fluid at rest.</summary>
    public FluidState Stagnation { get; }

    /// <summary>The fluid in the throat, with its pressure, temperature and density.</summary>
    public FluidState Throat { get; }

    /// <summary>Speed of the fluid in the throat in m/s. It is the speed of sound there.</summary>
    public double Speed { get; }

    /// <summary>
    /// Mass flow divided by the area of the throat in kg/(m²·s). No other pressure at the same entropy gives a higher one.
    /// </summary>
    public double MassFlux { get; }

    /// <summary>
    /// C* = G·sqrt(R·T0/M) / p0 without a unit, with the mass flux G, and temperature and pressure of the fluid at rest. This number is
    /// used for sonic nozzles. For an ideal gas it only depends on the ratio of the heat capacities, and is 0.685 for a diatomic gas.
    /// </summary>
    public double CriticalFlowFactor { get; }

    /// <summary>Also a saturated phase counts: it is at the edge of the two-phase region.</summary>
    private static bool HasTwoPhases(FluidState state) => state.VapourQuality is not null || state.Phase == Phase.TwoPhase;

    /// <summary>The fluid at one pressure on its way through the nozzle.</summary>
    /// <param name="State">The state.</param>
    /// <param name="Speed">In m/s.</param>
    private readonly record struct Section(FluidState State, double Speed)
    {
        public double MassFlux => State.MassDensity * Speed;

        /// <summary>How much faster than sound the fluid is, in m/s. It is zero in the throat.</summary>
        public double Excess => Speed - State.SpeedOfSound;
    }

    /// <summary>The expansion from a state at rest with constant entropy.</summary>
    /// <remarks>
    /// Along it, d(ln G)/dp = (1/w² - 1/c²)/rho, with the mass flux G, the speed c and the speed of sound w. So the flux has a maximum
    /// where the fluid becomes faster than sound. The pressure is lowered in steps until this happens. Some heavy vapours can become
    /// slower than sound again and have a second maximum, so the search goes on until the flux is clearly smaller, and takes the
    /// largest one. A few droplets that appear and disappear again within one step are not noticed. This is only possible in heavy
    /// vapours close to the critical point. The result is still right if these droplets stay in equilibrium with the vapour.
    /// </remarks>
    private sealed class Expansion(FluidState stagnation)
    {
        private readonly double _enthalpy = stagnation.MassEnthalpy;
        private readonly double _entropy = stagnation.MassEntropy;

        public Section FindThroat()
        {
            const double StepRatio = 0.95;
            const double ClearlySmaller = 0.8;
            Section? best = null;
            var before = new Section(stagnation, 0);
            while (best is null || before.MassFlux > ClearlySmaller * best.Value.MassFlux)
            {
                double pressure = StepRatio * before.State.Pressure;
                Section? next = best is null ? At(pressure) : TryAt(pressure);
                bool isEnd = next is null || HasTwoPhases(next.Value.State);
                if (next is { } reached)
                {
                    Section after = isEnd ? LastSinglePhase(before, reached) : reached;
                    if (before.Excess < 0 && after.Excess >= 0 && ThroatBetween(before, after) is var throat
                        && !(throat.MassFlux <= best?.MassFlux))
                    {
                        best = throat;
                    }

                    if (isEnd && best is null)
                    {
                        throw SecondPhaseAppears(after);
                    }

                    before = after;
                }

                if (isEnd)
                {
                    break;
                }
            }

            return best!.Value;
        }

        private Section ThroatBetween(Section slower, Section faster)
        {
            const double Precision = 1e-12;
            double throat = BracketedRoot.Brent(
                logPressure => At(Math.Exp(logPressure)).Excess,
                new CurvePoint(Math.Log(slower.State.Pressure), slower.Excess),
                new CurvePoint(Math.Log(faster.State.Pressure), faster.Excess),
                Precision).Require("the pressure in the throat");
            return At(Math.Exp(throat));
        }

        /// <summary>The last state before the second phase appears.</summary>
        private Section LastSinglePhase(Section single, Section twoPhases)
        {
            const double Precision = 1e-10;
            double boiling = twoPhases.State.Pressure;
            while (single.State.Pressure / boiling - 1 > Precision)
            {
                Section middle = At(Math.Sqrt(single.State.Pressure * boiling));
                if (HasTwoPhases(middle.State))
                {
                    boiling = middle.State.Pressure;
                }
                else
                {
                    single = middle;
                }
            }

            return single;
        }

        /// <exception cref="SolutionNotFoundException">There is no such state.</exception>
        private Section At(double pressure)
        {
            try
            {
                FluidState state = stagnation.Model.StateAt(Property.Pressure, pressure, Property.MassEntropy, _entropy);
                return new Section(state, Math.Sqrt(Math.Max(0, 2 * (_enthalpy - state.MassEnthalpy))));
            }
            catch (FluidPropertyException reason) when (reason is OutOfRangeException or SolutionNotFoundException)
            {
                throw new SolutionNotFoundException(
                    $"The expansion of {stagnation} could not be followed to the throat of the nozzle. It failed at {pressure} Pa: "
                    + $"{reason.Message}",
                    reason);
            }
        }

        private Section? TryAt(double pressure)
        {
            try
            {
                return At(pressure);
            }
            catch (SolutionNotFoundException)
            {
                return null;
            }
        }

        private OutOfRangeException SecondPhaseAppears(Section last) => new(
            $"The flow from {stagnation} would have two phases in the throat: at {last.State.Pressure} Pa and {last.State.Temperature} K "
            + $"the fluid begins to condense or to boil, but it is still slower than sound ({last.Speed} m/s). Such a flow is not in "
            + $"equilibrium, and is not calculated.");
    }
}
