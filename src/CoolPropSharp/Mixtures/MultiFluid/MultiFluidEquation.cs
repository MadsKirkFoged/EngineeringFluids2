using System.Collections.Immutable;
using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.MultiFluid;

/// <summary>
/// A mixture described by accurate equations of its pure components:
/// <code>
/// alphar(tau, delta, x) = sum_i x_i·alphar_i(tau, delta) + sum_{i &lt; j} x_i·x_j·F_ij·alphar_ij(tau, delta)
/// </code>
/// with tau = T_r(x) / T and delta = rho / rho_r(x).
/// </summary>
/// <remarks>
/// O. Kunz and W. Wagner, J. Chem. Eng. Data 57 (2012) 3032 (GERG-2008). The same form is used with the reference
/// equations of the pure fluids and newer interactions, and with the tables of GERG-2004 and GERG-2008. Only the numbers
/// differ. See <see cref="ReducingFunction"/> for T_r and rho_r.
/// </remarks>
internal sealed class MultiFluidEquation : IMixtureEquation
{
    /// <param name="components">The components.</param>
    /// <param name="interactions">The interaction of every pair of them.</param>
    /// <param name="options">The gas constant and where searches for critical points start.</param>
    public MultiFluidEquation(
        ImmutableArray<MultiFluidComponent> components, InteractionMatrix interactions, MixtureOptions options)
    {
        PureEquations = components;
        HighestReducedDensity = components.Min(component => component.HighestReducedDensity);
        Interactions = interactions;
        Options = options;
        Components = [.. components.Select(component => component.Description)];
        Departures = [.. DeparturesOf(interactions)];
        ResidualParts = new SummandTable(
            components.Select(component => component.Residual).Concat(Departures.Select(pair => pair.Function)));
        ReducingTemperature = CreateReducingFunction(
            component => component.ReducingTemperature,
            (first, second) => Math.Sqrt(first * second),
            pair => (pair.TemperatureBeta, pair.TemperatureGamma));
        ReducingVolume = CreateReducingFunction(
            component => 1 / component.ReducingDensity,
            (first, second) => Math.Pow(Math.Cbrt(first) + Math.Cbrt(second), 3) / 8,
            pair => (pair.VolumeBeta, pair.VolumeGamma));
    }

    /// <inheritdoc/>
    public ImmutableArray<MixtureComponent> Components { get; }

    /// <summary>The equations of the pure components.</summary>
    public ImmutableArray<MultiFluidComponent> PureEquations { get; }

    /// <summary>The highest reduced density up to which the equations of all components are used.</summary>
    public double HighestReducedDensity { get; }

    public InteractionMatrix Interactions { get; }

    /// <summary>The pairs of components that have a departure function F_ij·alphar_ij, each of them once.</summary>
    public ImmutableArray<(int First, int Second, HelmholtzEnergy Function)> Departures { get; }

    /// <summary>
    /// The residual parts of all components, followed by the departure functions in the order of <see cref="Departures"/>.
    /// Their sum, weighted with the mole fractions, is the residual part of the mixture.
    /// </summary>
    public SummandTable ResidualParts { get; }

    public MixtureOptions Options { get; }

    /// <summary>T_r in K as a function of the composition.</summary>
    public ReducingFunction ReducingTemperature { get; }

    /// <summary>1/rho_r in m³/mol as a function of the composition.</summary>
    public ReducingFunction ReducingVolume { get; }

    /// <inheritdoc/>
    public IMixtureAtComposition At(Composition composition) => new MultiFluidAtComposition(this, composition);

    /// <inheritdoc/>
    public IMixtureEquation Among(IReadOnlyList<int> components) => new MultiFluidEquation(
        [.. components.Select(i => PureEquations[i])], Interactions.Among(components), Options);

    /// <summary>Returns the equation with another interaction for two components.</summary>
    public MultiFluidEquation With(int first, int second, PairEquation pair) =>
        new(PureEquations, Interactions.With(first, second, pair), Options);

    /// <summary>Returns the equation with another equation for one component.</summary>
    public MultiFluidEquation With(int component, MultiFluidComponent equation) =>
        new(PureEquations.SetItem(component, equation), Interactions, Options);

    private static IEnumerable<(int First, int Second, HelmholtzEnergy Function)> DeparturesOf(InteractionMatrix interactions)
    {
        for (int i = 0; i < interactions.ComponentCount; i++)
        {
            for (int j = i + 1; j < interactions.ComponentCount; j++)
            {
                if (interactions[i, j].Departure is { } departure)
                {
                    yield return (i, j, departure);
                }
            }
        }
    }

    /// <param name="valueOf">T_r or 1/rho_r of a pure component.</param>
    /// <param name="mean">The mean of two of these values.</param>
    /// <param name="parametersOf">beta and gamma of a pair.</param>
    private ReducingFunction CreateReducingFunction(
        Func<MultiFluidComponent, double> valueOf,
        Func<double, double, double> mean,
        Func<BinaryInteraction, (double Beta, double Gamma)> parametersOf)
    {
        ImmutableArray<double> values = [.. PureEquations.Select(valueOf)];
        var pairs = new List<ReducingFunction.Pair>();
        for (int i = 0; i < values.Length; i++)
        {
            for (int j = i + 1; j < values.Length; j++)
            {
                (double beta, double gamma) = parametersOf(Interactions[i, j].Parameters);
                pairs.Add(ReducingFunction.Pair.Create(i, j, beta, gamma, mean(values[i], values[j])));
            }
        }

        return new ReducingFunction(values, pairs);
    }
}
