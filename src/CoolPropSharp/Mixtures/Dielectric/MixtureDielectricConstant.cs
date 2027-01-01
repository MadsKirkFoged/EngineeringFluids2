using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Dielectric;

namespace CoolPropSharp.Mixtures.Dielectric;

/// <summary>The static dielectric constant of a mixture, from those of its components.</summary>
/// <remarks>
/// A. H. Harvey and E. W. Lemmon, Int. J. Thermophys. 26 (2005) 31, equations 9 to 11. The polarizations are added in proportion
/// to the critical volumes, each at the temperature and the reduced density of the mixture. The authors made the rule for natural
/// gases and tested it with light hydrocarbons and nitrogen. For polar fluids they expect that it needs further parameters, so a
/// mixture with water is refused.
/// </remarks>
/// <param name="fluids">All components of the mixture.</param>
internal sealed class MixtureDielectricConstant(ImmutableArray<FluidData> fluids)
{
    private readonly Lazy<ImmutableArray<IDielectricEquation?>> _pure =
        new(() => [.. fluids.Select(DielectricEquations.Find)]);

    private readonly Lazy<ImmutableArray<NonpolarDielectricEquation?>> _mixable =
        new(() => [.. fluids.Select(DielectricEquations.FindNonpolar)]);

    /// <summary>Returns the dielectric constant of a uniform mixture.</summary>
    /// <param name="composition">Mole fractions.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <exception cref="PropertyNotAvailableException">A component has no equation, or none for mixtures.</exception>
    /// <exception cref="OutOfRangeException">The equation of a component has no meaning at this condition.</exception>
    public double At(Composition composition, double temperature, double density)
    {
        int[] present = composition.PresentComponents();
        if (present is [int only])
        {
            IDielectricEquation equation = _pure.Value[only] ?? throw HasNoEquation(only);
            return equation.At(temperature, density);
        }

        double volume = present.Sum(i => composition[i] * CriticalVolume(i));
        double reducedDensity = density * volume;
        double polarization = present.Sum(i =>
        {
            NonpolarDielectricEquation equation = _mixable.Value[i] ?? throw HasNoEquation(i);
            double alone = equation.At(temperature, reducedDensity / CriticalVolume(i));
            return composition[i] * CriticalVolume(i) / volume * Polarization.Kirkwood(alone);
        });
        return Polarization.SolveKirkwood(polarization);
    }

    /// <summary>In m³/mol.</summary>
    private double CriticalVolume(int component) => 1 / fluids[component].Critical.MolarDensity;

    private PropertyNotAvailableException HasNoEquation(int component) => new(
        _pure.Value[component] is null
            ? $"There is no equation for the dielectric constant of {fluids[component].Identity.Name}."
            : $"There is no equation for the dielectric constant of a mixture with {fluids[component].Identity.Name}.");
}
