using CoolPropSharp.Data;

namespace CoolPropSharp.Helmholtz;

/// <summary>
/// A term that does not come from a data file, but was created by the library itself. It takes the place of the residual
/// terms of a fluid that is described by a cubic equation.
/// </summary>
/// <param name="Term">The term as a function of the tau and delta of the fluid.</param>
/// <param name="HighestDelta">The term has no value at or above this delta.</param>
/// <param name="HasTwoTransitions">
/// Whether there can be two transitions between gas and liquid close to the critical point, one after the other.
/// </param>
internal sealed record ReadyTermData(IHelmholtzTerm Term, double HighestDelta, bool HasTwoTransitions = false)
    : HelmholtzTermData
{
    /// <summary>
    /// At the density of closest packing the pressure of a cubic equation is infinite. Far below its freezing point, a liquid
    /// at low pressure can come within 1.5 % of this density.
    /// </summary>
    private const double JustBelow = 0.999;

    /// <summary>
    /// The highest density for which an equation of state gives a usable pressure, as a multiple of the reducing density. It
    /// is infinite for equations that have a value for every density.
    /// </summary>
    public static double HighestReducedDensityOf(EquationOfStateData equation) =>
        equation.ResidualTerms is [ReadyTermData term] ? JustBelow * term.HighestDelta : double.PositiveInfinity;
}
