using System.Collections.Immutable;
using CoolPropSharp.Mixtures;

namespace CoolPropSharp.Cubics;

/// <summary>
/// The part of the excess Gibbs energy that comes from the interaction between groups: Aa. Fredenslund, R. L. Jones and J. M.
/// Prausnitz, AIChE J. 21 (1975) 1086.
/// </summary>
/// <remarks>
/// The method is usually written with activity coefficients of the groups. Their weighted sum is the much shorter
/// G/(R·T) = -sum over k of q_k·ln(sum over m of q_m·Psi_mk / sum over m of q_m), where q_k is the surface of all groups k in
/// one mole. This is subtracted for each pure component, because the excess is zero there.
/// </remarks>
internal sealed class UnifacResidual
{
    private readonly ImmutableArray<UnifacComponent> _components;
    private readonly ImmutableArray<UnifacGroup> _groups;
    private readonly UnifacInteraction[,] _interactions;

    /// <param name="library">The parameters.</param>
    /// <param name="components">The components of the mixture.</param>
    /// <exception cref="InvalidFluidDataException">An interaction between two groups is not known.</exception>
    public UnifacResidual(UnifacLibrary library, ImmutableArray<UnifacComponent> components)
    {
        _components = components;
        _groups = [.. components.SelectMany(component => component.GroupCounts.Keys).Distinct().Order().Select(library.Group)];
        _interactions = new UnifacInteraction[_groups.Length, _groups.Length];
        for (int m = 0; m < _groups.Length; m++)
        {
            for (int k = 0; k < _groups.Length; k++)
            {
                _interactions[m, k] = library.InteractionBetween(_groups[m].MainGroup, _groups[k].MainGroup);
            }
        }
    }

    /// <summary>G/(R·T) as a function of tau = 1 K / T.</summary>
    public CompositionSeries At(double tau, ReadOnlySpan<double> fractions, CompositionOrder order)
    {
        PowerSeries[,] psi = InteractionsAt(tau);
        CompositionSeries mixture = NotYetExcess(psi, fractions, order);

        var pure = new PowerSeries[fractions.Length];
        for (int i = 0; i < fractions.Length; i++)
        {
            var onlyThis = new double[fractions.Length];
            onlyThis[i] = 1;
            pure[i] = NotYetExcess(psi, onlyThis, CompositionOrder.None).Value;
        }

        return mixture - CompositionSeries.Linear(fractions, order, i => pure[i]);
    }

    /// <summary>The formula above for one composition, before the values of the pure components are subtracted.</summary>
    private CompositionSeries NotYetExcess(PowerSeries[,] psi, ReadOnlySpan<double> fractions, CompositionOrder order)
    {
        CompositionSeries totalSurface = CompositionSeries.Linear(
            fractions, order, i => PowerSeries.Constant(Enumerable.Range(0, _groups.Length).Sum(k => SurfaceOf(i, k))));
        CompositionSeries logOfTotal = totalSurface.Log();
        CompositionSeries sum = totalSurface * logOfTotal;
        for (int k = 0; k < _groups.Length; k++)
        {
            int group = k;
            CompositionSeries surface = CompositionSeries.Linear(
                fractions, order, i => PowerSeries.Constant(SurfaceOf(i, group)));
            CompositionSeries surroundings = CompositionSeries.Linear(fractions, order, i =>
            {
                var weighted = new PowerSeries();
                for (int m = 0; m < _groups.Length; m++)
                {
                    weighted += SurfaceOf(i, m) * psi[m, group];
                }

                return weighted;
            });
            sum -= surface * surroundings.Log();
        }

        return sum;
    }

    /// <summary>The surface of all groups of one kind in one molecule of a component.</summary>
    private double SurfaceOf(int component, int group) =>
        _components[component].GroupCounts.GetValueOrDefault(_groups[group].Number) * _groups[group].Surface;

    private PowerSeries[,] InteractionsAt(double tau)
    {
        PowerSeries inverseTemperature = 1 / CubicMixtureEquation.ReducingTemperature * PowerSeries.Variable(tau);
        PowerSeries temperature = inverseTemperature.Reciprocal();
        var psi = new PowerSeries[_groups.Length, _groups.Length];
        for (int m = 0; m < _groups.Length; m++)
        {
            for (int k = 0; k < _groups.Length; k++)
            {
                UnifacInteraction interaction = _interactions[m, k];
                PowerSeries exponent =
                    interaction.B + (interaction.A * inverseTemperature + interaction.C * temperature);
                psi[m, k] = (-exponent).Exp();
            }
        }

        return psi;
    }
}
