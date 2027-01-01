using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Mixtures.SurfaceTension;

/// <summary>The surface tension between the liquid and the vapour of a mixture, from the parachors of its components.</summary>
/// <remarks>
/// <para>
/// A. Metallinou Log, V. Diky and M. L. Huber, Int. J. Thermophys. 44 (2023) 110:
/// sigma = (P_L·rho_L - P_V·rho_V)^3.87 with the molar densities of liquid and vapour. The parachor of a phase is
/// P = sum_i sum_j x_i·x_j·P_ij with P_ij = (1 - delta_ij)·(P_i + P_j)/2.
/// </para>
/// <para>
/// CoolProp has no equation for this. The authors compared the model with 8205 measurements of 154 pairs. Below 0.9 times the
/// critical temperature, a pure component has exactly the surface tension of its own equation.
/// </para>
/// </remarks>
/// <param name="components">All components of the mixture.</param>
internal sealed class MixtureSurfaceTension(ImmutableArray<ComponentParachor> components)
{
    private const string Water = "7732-18-5";
    private const string HeavyWater = "7789-20-0";

    /// <summary>
    /// In units of the reducing density. If the lighter phase is denser than this, it is a second liquid and not a vapour. Next to
    /// a critical point a vapour is almost as dense as the reducing density.
    /// </summary>
    private const double DensestVapour = 1.5;

    /// <summary>The model for the fluids of a mixture.</summary>
    /// <param name="fluids">Their data. The densities come from these equations of state.</param>
    /// <param name="curves">The data of the same fluids with their surface tensions.</param>
    public static MixtureSurfaceTension Create(IEnumerable<FluidData> fluids, IEnumerable<FluidData> curves)
    {
        // A component is mostly evaluated at the temperature of a mixture that it could not have itself as a liquid.
        PureFluidOptions options = PureFluidOptions.Default with { CheckLimits = false };
        return new MixtureSurfaceTension(
            [.. fluids.Zip(curves, (fluid, curve) => new ComponentParachor(
                fluid.Identity,
                new Lazy<PureFluidEquations>(() => new PureFluidEquations(fluid, options)),
                curve.SurfaceTension))]);
    }

    /// <summary>Returns the surface tension in N/m.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="liquid">The boiling liquid and its density in mol/m³.</param>
    /// <param name="vapour">The vapour in equilibrium with it, and its density in mol/m³.</param>
    /// <exception cref="PropertyNotAvailableException">
    /// The model does not describe this mixture, a component has no surface tension curve, or both phases are liquids.
    /// </exception>
    public double At(
        double temperature,
        (IMixtureAtComposition Mixture, double Density) liquid,
        (IMixtureAtComposition Mixture, double Density) vapour)
    {
        ThrowIfWithWater(liquid.Mixture.Composition);
        if (vapour.Density > DensestVapour * vapour.Mixture.Equation.ReducingDensity)
        {
            throw new PropertyNotAvailableException(
                "The mixture separates into two liquids. The equation only describes the surface between a liquid and its vapour.");
        }

        ParachorPairs pairs = ParachorPairs.Published;
        double[] parachors = [.. components.Select(
            (component, i) => liquid.Mixture.Composition[i] == 0 && vapour.Mixture.Composition[i] == 0
                ? 0
                : component.At(temperature, pairs.Exponent))];
        double difference = ParachorOf(liquid.Mixture.Composition, parachors) * liquid.Density
            - ParachorOf(vapour.Mixture.Composition, parachors) * vapour.Density;
        return difference >= 0
            ? Math.Pow(difference, pairs.Exponent)
            : throw new PropertyNotAvailableException(
                $"The equation for the surface tension of a mixture has no solution at {temperature} K.");
    }

    /// <summary>P = sum_i sum_j x_i·x_j·P_ij of one phase.</summary>
    private double ParachorOf(Composition composition, double[] parachors)
    {
        double sum = 0;
        for (int i = 0; i < parachors.Length; i++)
        {
            sum += composition[i] * composition[i] * parachors[i];
            for (int j = 0; j < i; j++)
            {
                double delta = ParachorPairs.Published.DeltaOf(components[i].CasNumber, components[j].CasNumber);
                sum += composition[i] * composition[j] * (1 - delta) * (parachors[i] + parachors[j]);
            }
        }

        return sum;
    }

    private void ThrowIfWithWater(Composition composition)
    {
        for (int i = 0; i < composition.Count; i++)
        {
            if (components[i].CasNumber is Water or HeavyWater && composition[i] is > 0 and < 1)
            {
                throw new PropertyNotAvailableException(
                    $"There is no equation for the surface tension of a mixture with {components[i].Name}. The authors of the "
                    + $"model for mixtures found it unsuitable for water with organic fluids, and did not test other mixtures with "
                    + $"water.");
            }
        }
    }
}
