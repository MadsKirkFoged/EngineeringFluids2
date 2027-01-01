using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Transport.CorrespondingStates;

/// <summary>Finds a <see cref="ConformalState"/> with Newton's method.</summary>
/// <remarks>
/// The two conditions are equal residual Helmholtz energy, alphar, and equal compressibility factor, Z. In a dilute gas
/// both say the same, because alphar and Z - 1 are both equal to B·rho. Then many states fulfil them within the
/// tolerance, or none does. The result there depends on the path of the iteration, so start, steps and tolerance are
/// those of the original.
/// </remarks>
internal static class ConformalStateSolver
{
    /// <summary>Largest accepted difference in alphar and Z together.</summary>
    private const double Tolerance = 1e-9;

    private const int MaximumSteps = 50;

    /// <summary>
    /// The two equations of a Newton step count as one when their determinant is smaller than this part of the squared
    /// derivatives with respect to density. It is the relative rounding error of a number, 2^-52, divided by the square
    /// root of 2, the limit of the solver that the original uses.
    /// </summary>
    private const double SmallestDeterminant = DoublePrecision.MachineEpsilon / 1.4142135623730951;

    /// <summary>A step that must be shortened more than this leads nowhere.</summary>
    private const double SmallestFractionOfStep = 0.001;

    /// <summary>
    /// The first guess: the state with the same temperature and density relative to those of the critical point.
    /// </summary>
    public static ConformalState FirstGuess(TransportState state, TransportFluid reference) => new(
        state.Temperature / state.Fluid.CriticalTemperature * reference.CriticalTemperature,
        state.MolarDensity / state.Fluid.CriticalDensity * reference.CriticalDensity);

    /// <summary>Returns the state of the reference fluid, or null when none is found.</summary>
    /// <param name="state">State of the fluid of interest.</param>
    /// <param name="reference">The reference fluid.</param>
    /// <param name="guess">Where the search starts.</param>
    public static ConformalState? Find(TransportState state, TransportFluid reference, ConformalState guess)
    {
        HelmholtzDerivatives target = state.Uniform.UsualResidual;
        var point = new Trial(reference, guess, target);
        for (int step = 0; step < MaximumSteps; step++)
        {
            if (FindBetter(point, reference, target) is not { } better)
            {
                return null;
            }

            if (better.Error <= Tolerance)
            {
                return better.State;
            }

            point = better;
        }

        return null;
    }

    /// <summary>Makes a Newton step and halves it until the error does not become larger.</summary>
    private static Trial? FindBetter(Trial point, TransportFluid reference, HelmholtzDerivatives target)
    {
        (double temperatureStep, double densityStep) = point.NewtonStep(reference);
        for (double fraction = 1; fraction > SmallestFractionOfStep; fraction /= 2)
        {
            var next = new ConformalState(
                point.State.Temperature + fraction * temperatureStep,
                point.State.MolarDensity + fraction * densityStep);
            if (next is { Temperature: > 0, MolarDensity: >= 0 })
            {
                var trial = new Trial(reference, next, target);
                if (trial.Error <= point.Error)
                {
                    return trial;
                }
            }
        }

        return null;
    }

    /// <summary>A state of the reference fluid and how well it fits.</summary>
    private sealed class Trial
    {
        /// <summary>Residual Helmholtz energy with derivatives multiplied by powers of tau and delta.</summary>
        private readonly HelmholtzDerivatives _alpha;

        private readonly double _energyError;
        private readonly double _compressibilityError;

        public Trial(TransportFluid reference, ConformalState state, HelmholtzDerivatives target)
        {
            State = state;
            _alpha = reference.Equation.AtTemperature(state.Temperature).ResidualAt(state.MolarDensity);
            _energyError = _alpha.Value - target.Value;
            _compressibilityError = _alpha.Delta - target.Delta;
            Error = Math.Sqrt(_energyError * _energyError + _compressibilityError * _compressibilityError);
        }

        public ConformalState State { get; }

        /// <summary>Distance from the solution.</summary>
        public double Error { get; }

        /// <summary>Returns the changes of temperature and density that would lead to the solution.</summary>
        /// <remarks>
        /// The derivatives are those with respect to Tc/T and rho/rho_c. For most fluids the critical point is the
        /// point that reduces the equation of state; for the others the steps are slightly too long or too short.
        /// </remarks>
        public (double Temperature, double Density) NewtonStep(TransportFluid reference)
        {
            double tauScale = reference.CriticalTemperature / reference.Equation.ReducingTemperature;
            double deltaScale = reference.Equation.ReducingDensity / reference.CriticalDensity;
            double perTemperature = -tauScale / State.Temperature;
            double perDensity = deltaScale / State.MolarDensity;

            double energyPerTemperature = _alpha.Tau * perTemperature;
            double energyPerDensity = _alpha.Delta * perDensity;
            double compressibilityPerTemperature = _alpha.DeltaTau * perTemperature;
            double compressibilityPerDensity = (_alpha.DeltaDelta + _alpha.Delta) * perDensity;

            double determinant = energyPerTemperature * compressibilityPerDensity
                - energyPerDensity * compressibilityPerTemperature;
            double densitySquared = energyPerDensity * energyPerDensity
                + compressibilityPerDensity * compressibilityPerDensity;
            if (Math.Abs(determinant) < SmallestDeterminant * densitySquared)
            {
                // Both conditions say the same. Keep the temperature and fulfil them with the density alone.
                return (0, -(energyPerDensity * _energyError + compressibilityPerDensity * _compressibilityError)
                    / densitySquared);
            }

            return (
                (energyPerDensity * _compressibilityError - compressibilityPerDensity * _energyError) / determinant,
                (compressibilityPerTemperature * _energyError - energyPerTemperature * _compressibilityError)
                    / determinant);
        }
    }
}
