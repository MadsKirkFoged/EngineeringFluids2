using System.Collections.Immutable;
using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures;

/// <summary>
/// An equation of state for mixtures of certain components with any composition. This is all that the solvers in
/// <c>Mixtures/Equilibrium</c> know about an equation.
/// </summary>
/// <remarks>
/// <para>
/// <b>Convention for derivatives with respect to mole fractions.</b> Everywhere, all N mole fractions are varied
/// independently, as if their sum did not have to be 1. The alternative replaces the last fraction by 1 minus the others.
/// </para>
/// <para>
/// The independent form is used because it treats all components alike, is the simplest to derive for every equation, and is
/// what most of the solvers need: sums such as <c>dF/dx_i - sum_k x_k dF/dx_k</c> turn it into derivatives with respect to
/// amounts. Where a Newton method has only N - 1 unknown fractions, <c>dF/dx_i - dF/dx_N</c> gives the other form.
/// </para>
/// <para>An equation never changes and can be shared between threads.</para>
/// </remarks>
internal interface IMixtureEquation
{
    ImmutableArray<MixtureComponent> Components { get; }

    /// <summary>
    /// Returns the equation for one composition. Everything that depends on the composition alone is calculated here once,
    /// so keep the result while temperature and density are iterated.
    /// </summary>
    /// <param name="composition">
    /// One fraction per component. Zeros are allowed up to first derivatives. The second and third derivatives can be infinite or
    /// have no limit where a component is absent, so absent components must be left out before.
    /// </param>
    IMixtureAtComposition At(Composition composition);

    /// <summary>
    /// Returns the equation of some of the components. With it, absent components are left out before a solver starts.
    /// </summary>
    /// <param name="components">The indices of the components to be kept, in ascending order.</param>
    IMixtureEquation Among(IReadOnlyList<int> components);
}

/// <summary>A mixture equation for one fixed composition.</summary>
internal interface IMixtureAtComposition
{
    Composition Composition { get; }

    /// <summary>
    /// The same mixture as if it were a single fluid. It gives pressure, enthalpy and all other properties that need no
    /// derivative with respect to mole fractions, in the same way as for a pure fluid.
    /// </summary>
    EquationOfState Equation { get; }

    MixtureLimits Limits { get; }

    /// <summary>Density in mol/m³ above which a search for a density finds nothing useful.</summary>
    double HighestDensity { get; }

    /// <summary>
    /// Density in mol/m³ up to which the equation gives a pressure with a meaning. It is higher than
    /// <see cref="HighestDensity"/> if the searches do not use the whole range.
    /// </summary>
    double HighestPossibleDensity => HighestDensity;

    /// <summary>
    /// Density in mol/m³ that divides liquid from gas in the name of a phase. For a mixture this is only a name: nothing
    /// is decided by it.
    /// </summary>
    double DensityBetweenGasAndLiquid { get; }

    /// <summary>Where a search for critical points starts.</summary>
    SpinodalStart SpinodalStart { get; }

    /// <summary>Returns the reducing state with its derivatives up to the requested order.</summary>
    ReducingState ReducingStateWith(CompositionOrder order);

    /// <summary>Returns the residual Helmholtz energy with its derivatives up to the requested order.</summary>
    /// <param name="tau">T_r / T, positive.</param>
    /// <param name="delta">rho / rho_r, positive.</param>
    /// <param name="order">The highest order with respect to mole fractions.</param>
    MixtureResidual ResidualAt(double tau, double delta, CompositionOrder order);

    /// <summary>
    /// Returns the share of one component in the ideal-gas part, (R_i/R)·(alpha0_i + ln x_i). The sum over all components,
    /// weighted with their mole fractions, is alpha0 of the mixture. The chemical potential is calculated from it.
    /// </summary>
    /// <param name="component">Index of a component that is present.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³, of the whole mixture.</param>
    double IdealGasShareOf(int component, double temperature, double density);

    /// <summary>
    /// Returns every density in mol/m³ that belongs to a temperature and a pressure, in ascending order, if the equation can
    /// be solved directly. Returns null if the density has to be searched. Stability is not checked.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    ImmutableArray<double>? SolveForDensities(double temperature, double pressure);
}
