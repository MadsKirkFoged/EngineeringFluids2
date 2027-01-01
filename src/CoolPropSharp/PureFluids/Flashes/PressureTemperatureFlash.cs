using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>Finds the state for a pressure and a temperature.</summary>
internal sealed class PressureTemperatureFlash(PureFluidEquations fluid)
{
    /// <summary>
    /// A state this close to the critical point, as a fraction, is the critical point. No search for the density would
    /// succeed there, because the compressibility is infinite.
    /// </summary>
    private const double CriticalMargin = 1e-10;

    /// <param name="pressure">In Pa.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="imposedPhase">The phase if it is known; it is not checked then.</param>
    /// <param name="densityGuess">A first guess in mol/m³, or null.</param>
    public FlashResult Solve(
        double pressure, double temperature, Phase? imposedPhase = null, double? densityGuess = null)
    {
        FluidLimits limits = fluid.Limits;
        if (Math.Abs(temperature / limits.CriticalTemperature - 1) < CriticalMargin
            && Math.Abs(pressure / limits.CriticalPressure - 1) < CriticalMargin)
        {
            return new FlashResult(temperature, pressure, limits.CriticalDensity, Phase.CriticalPoint);
        }

        if (imposedPhase == Phase.TwoPhase)
        {
            throw new UnsupportedInputException(
                "Pressure and temperature do not determine a mixture of liquid and vapour. "
                + "Give the vapour quality together with one of them.");
        }

        Phase phase = imposedPhase ?? fluid.Phases.PhaseAt(temperature, pressure);
        EquationAtTemperature isotherm = fluid.Equation.AtTemperature(temperature);
        double density = (densityGuess, imposedPhase) switch
        {
            (_, null) => fluid.Densities.SolveStable(isotherm, pressure, phase, densityGuess),
            ({ } guess, _) => fluid.Densities.SolveNear(isotherm, pressure, phase, guess),
            _ => fluid.Densities.Solve(isotherm, pressure, phase),
        };
        return fluid.SinglePhase(isotherm.StateAt(density), pressure, phase);
    }
}
