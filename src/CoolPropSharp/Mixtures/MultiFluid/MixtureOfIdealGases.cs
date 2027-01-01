using System.Collections.Immutable;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.IdealGas;

namespace CoolPropSharp.Mixtures.MultiFluid;

/// <summary>
/// The ideal-gas part of a mixture: alpha0 = sum_i x_i·(R_i/R)·(alpha0_i(T, rho) + ln x_i). The logarithms are the entropy of
/// mixing.
/// </summary>
/// <remarks>
/// Hundreds of compositions are tried on the way to an equilibrium, and none of them needs this part, because it is the same in
/// all phases. So nothing is calculated before a caloric property is asked for.
/// </remarks>
internal sealed class MixtureOfIdealGases : IHelmholtzTerm
{
    private readonly ImmutableArray<MultiFluidComponent> _components;
    private readonly Composition _x;
    private readonly double _reducingTemperature;
    private readonly double _reducingDensity;
    private readonly double _gasConstant;
    private HelmholtzEnergy? _terms;

    private MixtureOfIdealGases(
        ImmutableArray<MultiFluidComponent> components,
        Composition x,
        double reducingTemperature,
        double reducingDensity,
        double gasConstant)
    {
        _components = components;
        _x = x;
        _reducingTemperature = reducingTemperature;
        _reducingDensity = reducingDensity;
        _gasConstant = gasConstant;
    }

    /// <summary>Returns alpha0 as a function of the reduced variables of the mixture.</summary>
    /// <param name="components">The equations of the pure components.</param>
    /// <param name="x">Their mole fractions.</param>
    /// <param name="reducingTemperature">That of the mixture in K.</param>
    /// <param name="reducingDensity">That of the mixture in mol/m³.</param>
    /// <param name="gasConstant">R of the mixture in J/(mol·K).</param>
    public static HelmholtzEnergy Create(
        ImmutableArray<MultiFluidComponent> components,
        Composition x,
        double reducingTemperature,
        double reducingDensity,
        double gasConstant) =>
        new([new MixtureOfIdealGases(components, x, reducingTemperature, reducingDensity, gasConstant)]);

    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        // Two threads can calculate the terms at the same time. They get the same ones, so it does not matter which are kept.
        _terms ??= new HelmholtzEnergy(CreateTerms());
        _terms.AddTo(ref sum, tau, delta);
    }

    private ImmutableArray<IHelmholtzTerm> CreateTerms()
    {
        var terms = ImmutableArray.CreateBuilder<IHelmholtzTerm>();
        double mixing = 0;
        foreach (int i in _x.PresentComponents())
        {
            MultiFluidComponent component = _components[i];
            double share = _x[i] * component.GasConstant / _gasConstant;
            mixing += share * Math.Log(_x[i]);
            terms.Add(new RescaledTerm(
                component.IdealGas,
                share,
                component.ReducingTemperature / _reducingTemperature,
                _reducingDensity / component.ReducingDensity));
        }

        terms.Add(new OffsetTerm(mixing, 0));
        return terms.ToImmutable();
    }

    /// <summary>(R_i/R)·(alpha0_i(T, rho) + ln x_i), what one component contributes for each mole of it.</summary>
    /// <param name="component">The equation of the pure component.</param>
    /// <param name="fraction">Its mole fraction.</param>
    /// <param name="gasConstant">R of the mixture in J/(mol·K).</param>
    /// <param name="temperature">In K.</param>
    /// <param name="density">That of the mixture in mol/m³.</param>
    public static double ShareOf(
        MultiFluidComponent component, double fraction, double gasConstant, double temperature, double density)
    {
        double alpha = component.IdealGas
            .At(component.ReducingTemperature / temperature, density / component.ReducingDensity).Value;
        return component.GasConstant / gasConstant * (alpha + Math.Log(fraction));
    }
}
