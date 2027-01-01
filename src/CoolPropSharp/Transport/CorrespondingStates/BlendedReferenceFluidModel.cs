using CoolPropSharp.Data;

namespace CoolPropSharp.Transport.CorrespondingStates;

/// <summary>
/// Finds the corresponding states for coefficients that CoolProp does not have. The results are smooth over all densities, and
/// states where the method fails are refused.
/// </summary>
/// <remarks>
/// The publications define the corresponding state of a liquid exactly: equal compressibility factor and equal residual Helmholtz
/// energy. In a gas both conditions say nearly the same, so their solution is arbitrary or does not exist. A gas follows the simple
/// rule here: equal distance from the critical point. R. Akasaka et al. (2023) print two values for gaseous R1336mzz(E), at 0.02
/// and 0.16 times the critical density. They were calculated with the simple rule, too. Between a gas and a dense fluid the results
/// of the two rules are blended.
/// </remarks>
internal sealed class BlendedReferenceFluidModel : ReferenceFluidModel
{
    /// <summary>Up to this density, divided by the critical one, only the simple rule counts.</summary>
    private const double EndOfGas = 0.2;

    /// <summary>From this density on, divided by the critical one, only the exact conditions count.</summary>
    private const double StartOfDenseFluid = 0.5;

    /// <summary>
    /// Part of the critical density up to which the contribution of the density is about a tenth, as other siloxanes show. See
    /// <see cref="BackgroundBelowLiquid"/>.
    /// </summary>
    private const double DiluteLimit = 0.1;

    /// <summary>
    /// How close the molecules of the reference fluid may be packed, compared with the density at which its viscosity becomes
    /// infinite. As liquids at their triple points, the reference fluids reach 0.89 to 0.96.
    /// </summary>
    private const double DensestPacking = 0.97;

    /// <summary>
    /// Where the search starts, as parts of the temperature of the simple rule. Far below the triple point of the reference fluid
    /// its equation has several solutions, of which only one is stable.
    /// </summary>
    private static readonly double[] s_startingTemperatures = [1, 0.9, 0.8, 0.7];

    /// <summary>
    /// Up to this temperature, divided by the critical one of the reference fluid, only a stable solution is accepted. Above it
    /// the solution next to the simple rule is the right one, stable or not: close to the critical point the reference fluid may
    /// have to be in the narrow range where it would separate into liquid and vapour, but its viscosity is smooth there.
    /// </summary>
    private const double EndOfSeveralSolutions = 0.9;

    private readonly bool _isForLiquidsOnly;
    private readonly Func<TransportState, double>? _packingOf;

    /// <param name="reference">The reference fluid.</param>
    /// <param name="model">Viscosity or conductivity of the reference fluid.</param>
    /// <param name="shapeFactor">The function psi, which corrects the density of the reference fluid.</param>
    /// <param name="packingOf">
    /// Density of the reference fluid divided by the one at which its viscosity becomes infinite, or null when there is no such
    /// density.
    /// </param>
    public BlendedReferenceFluidModel(
        TransportEquations reference,
        SumOfContributions model,
        ShapeFactorData shapeFactor,
        Func<TransportState, double>? packingOf)
        : base(reference, model, shapeFactor)
    {
        _isForLiquidsOnly = shapeFactor.Rows.At(0) <= 0;
        _packingOf = packingOf;
    }

    /// <inheritdoc/>
    /// <exception cref="OutOfRangeException">The method gives no meaningful value for this state.</exception>
    /// <exception cref="SolutionNotFoundException">There is no corresponding state.</exception>
    public override double BackgroundAt(TransportState state)
    {
        double density = state.MolarDensity / state.Fluid.CriticalDensity;
        if (_isForLiquidsOnly && density < 1)
        {
            return BackgroundBelowLiquid(state, density);
        }

        double partOfExact = SmoothStep((density - EndOfGas) / (StartOfDenseFluid - EndOfGas));
        double simple = partOfExact < 1
            ? BackgroundAt(state, ConformalStateSolver.FirstGuess(state, Reference.Fluid))
            : 0;
        double exact = partOfExact > 0 ? BackgroundAt(state, FindConformalState(state)) : 0;
        return (1 - partOfExact) * simple + partOfExact * exact;
    }

    /// <summary>Increases from 0 to 1 while x does, without a kink at the ends.</summary>
    private static double SmoothStep(double x)
    {
        double part = Math.Clamp(x, 0, 1);
        return part * part * (3 - 2 * part);
    }

    /// <summary>
    /// The function psi of the siloxanes MM and D5 was fitted to liquids alone. It is negative in the vapour, which has no meaning,
    /// and still far too small at half the critical density. The publication gives no rule for it. The contribution of the density
    /// is left out in a dilute gas, where it is small. Between a dilute gas and the critical density nothing is known about it.
    /// </summary>
    private static double BackgroundBelowLiquid(TransportState state, double reducedDensity) =>
        reducedDensity < DiluteLimit
            ? 0
            : throw new OutOfRangeException(
                $"The viscosity of {state.Fluid.Name} is known for the dilute gas and for the liquid, but not at a density of "
                + $"{state.MolarDensity} mol/m³, {reducedDensity} times the critical one.");

    /// <summary>
    /// Finds the state with the same compressibility factor and the same residual Helmholtz energy.
    /// </summary>
    private ConformalState FindConformalState(TransportState state)
    {
        ConformalState simpleRule = ConformalStateSolver.FirstGuess(state, Reference.Fluid);
        foreach (double factor in s_startingTemperatures)
        {
            ConformalState start = simpleRule with { Temperature = factor * simpleRule.Temperature };
            if (ConformalStateSolver.Find(state, Reference.Fluid, start) is { } found && IsStableLike(state, found))
            {
                ThrowIfTooDense(state, found);
                return found;
            }
        }

        throw new SolutionNotFoundException(
            $"No state of {Reference.Fluid.Name} corresponds to {state.Fluid.Name} at {state.Temperature} K and "
            + $"{state.MolarDensity} mol/m³.");
    }

    /// <summary>A cold stable liquid corresponds to a stable state of the reference fluid.</summary>
    private bool IsStableLike(TransportState state, ConformalState found) => state.PressurePerDensity <= 0
        || found.Temperature > EndOfSeveralSolutions * Reference.Fluid.CriticalTemperature
        || Reference.StateAt(found.Temperature, found.MolarDensity).PressurePerDensity > 0;

    /// <summary>
    /// Close to the density at which the reference fluid cannot flow any more, the smallest error in the density leads to any
    /// viscosity, and beyond it to a negative one. Some fluids get there as cold liquids, others only under pressure.
    /// </summary>
    private void ThrowIfTooDense(TransportState state, ConformalState found)
    {
        if (_packingOf?.Invoke(StateOfReference(state, found)) > DensestPacking)
        {
            throw new OutOfRangeException(
                $"The viscosity of {state.Fluid.Name} cannot be calculated at {state.Temperature} K and {state.MolarDensity} "
                + $"mol/m³. The liquid is so cold or compressed that the reference fluid {Reference.Fluid.Name} would be solid.");
        }
    }
}
