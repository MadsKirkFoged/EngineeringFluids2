using CoolPropSharp.Data;

namespace CoolPropSharp.Transport.CorrespondingStates;

/// <summary>Finds the corresponding states as CoolProp does. This is the method for the coefficients in its files.</summary>
/// <param name="reference">The reference fluid.</param>
/// <param name="model">Viscosity or conductivity of the reference fluid.</param>
/// <param name="shapeFactor">The function psi, which corrects the density of the reference fluid.</param>
/// <param name="estimate">When to use a simple rule for dilute gases.</param>
internal sealed class OriginalReferenceFluidModel(
    TransportEquations reference, SumOfContributions model, ShapeFactorData shapeFactor, DiluteGasEstimate estimate)
    : ReferenceFluidModel(reference, model, shapeFactor)
{
    /// <summary>
    /// Part of the critical density below which a gas counts as dilute. See <see cref="FindConformalState"/>.
    /// </summary>
    private const double DiluteLimit = 0.1;

    /// <inheritdoc/>
    public override double BackgroundAt(TransportState state) => BackgroundAt(state, FindConformalState(state));

    /// <summary>
    /// Finds the corresponding state. For many dilute gases there is none, which is an error in the original
    /// (04-16.5 in docs/DIFFERENCES.md). The simple rule of corresponding states is good enough there, because the
    /// density contributes very little.
    /// </summary>
    private ConformalState FindConformalState(TransportState state)
    {
        ConformalState simpleRule = ConformalStateSolver.FirstGuess(state, Reference.Fluid);
        if (estimate != DiluteGasEstimate.Always
            && ConformalStateSolver.Find(state, Reference.Fluid, simpleRule) is { } solution)
        {
            return solution;
        }

        bool isDilute = state.MolarDensity < DiluteLimit * state.Fluid.CriticalDensity;
        return isDilute && estimate != DiluteGasEstimate.Never
            ? simpleRule
            : throw new SolutionNotFoundException(
                $"No state of {Reference.Fluid.Name} corresponds to {state.Fluid.Name} at {state.Temperature} K and "
                + $"{state.MolarDensity} mol/m³.");
    }
}
