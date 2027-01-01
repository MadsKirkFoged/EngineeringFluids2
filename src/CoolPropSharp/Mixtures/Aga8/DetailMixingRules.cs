using System.Collections.Immutable;

namespace CoolPropSharp.Mixtures.Aga8;

/// <summary>How the parameters of a mixture follow from those of its components in the DETAIL equation.</summary>
/// <remarks>
/// All are sums over the pairs of components, or powers of such sums. Only the derivatives by one mole fraction are there,
/// which fugacities need. Those of higher order are for phase equilibria, for which the equation was not made.
/// </remarks>
internal sealed class DetailMixingRules
{
    /// <summary>K³ is the power 0.6 of a sum over products of K^2.5.</summary>
    private const double PowerOfVolume = 0.6;

    /// <summary>U is the power 0.2 of a sum over products of E^2.5.</summary>
    private const double PowerOfEnergy = 0.2;

    private readonly ImmutableArray<DetailComponent> _components;
    private readonly QuadraticForm _volume;
    private readonly QuadraticForm _energy;
    private readonly QuadraticForm _orientation;
    private readonly ImmutableArray<QuadraticForm> _virials;

    /// <param name="components">The components.</param>
    /// <param name="tables">The parameters of the pairs and the terms.</param>
    public DetailMixingRules(ImmutableArray<DetailComponent> components, Aga8Tables tables)
    {
        _components = components;
        int count = components.Length;
        DetailPair PairOf(int i, int j) => i == j ? DetailPair.Ideal : tables.PairOf(components[i].Name, components[j].Name);

        _volume = new QuadraticForm(count, (i, j) =>
            Math.Pow(PairOf(i, j).Size, 5) * Math.Pow(components[i].Size * components[j].Size, 2.5));
        _energy = new QuadraticForm(count, (i, j) =>
            Math.Pow(PairOf(i, j).Energy, 5) * Math.Pow(components[i].Energy * components[j].Energy, 2.5));
        _orientation = new QuadraticForm(count, (i, j) => OrientationOf(components[i], components[j], PairOf(i, j)));
        _virials = [.. tables.Terms.Take(DetailWeights.VirialTermCount).Select(term => new QuadraticForm(
            count, (i, j) => VirialOf(term, components[i], components[j], PairOf(i, j))))];
    }

    /// <summary>Calculates the parameters.</summary>
    /// <param name="x">The mole fractions.</param>
    public DetailParameters At(ReadOnlySpan<double> x)
    {
        double quadrupole = 0;
        double highTemperature = 0;
        for (int i = 0; i < x.Length; i++)
        {
            quadrupole += x[i] * _components[i].Quadrupole;
            highTemperature += x[i] * x[i] * _components[i].HighTemperature;
        }

        var virials = ImmutableArray.CreateBuilder<double>(_virials.Length);
        foreach (QuadraticForm virial in _virials)
        {
            virials.Add(virial.ValueAt(x));
        }

        return new DetailParameters(
            Math.Pow(_volume.ValueAt(x), PowerOfVolume),
            Math.Pow(_energy.ValueAt(x), PowerOfEnergy),
            _orientation.ValueAt(x),
            quadrupole,
            highTemperature,
            virials.MoveToImmutable());
    }

    /// <summary>Calculates the derivatives of all parameters by one mole fraction, while the others stay the same.</summary>
    /// <param name="x">The mole fractions.</param>
    /// <param name="component">Index of the component.</param>
    public DetailParameters DerivativesAt(ReadOnlySpan<double> x, int component)
    {
        double volume = _volume.ValueAt(x);
        double energy = _energy.ValueAt(x);
        var virials = ImmutableArray.CreateBuilder<double>(_virials.Length);
        foreach (QuadraticForm virial in _virials)
        {
            virials.Add(virial.DerivativeAt(x, component));
        }

        return new DetailParameters(
            PowerOfVolume * Math.Pow(volume, PowerOfVolume - 1) * _volume.DerivativeAt(x, component),
            PowerOfEnergy * Math.Pow(energy, PowerOfEnergy - 1) * _energy.DerivativeAt(x, component),
            _orientation.DerivativeAt(x, component),
            _components[component].Quadrupole,
            2 * x[component] * _components[component].HighTemperature,
            virials.MoveToImmutable());
    }

    /// <summary>What two components contribute to a term of the second virial coefficient, without its coefficient.</summary>
    private static double VirialOf(DetailTerm term, DetailComponent a, DetailComponent b, DetailPair pair)
    {
        double factor = term.Factor switch
        {
            DetailFactor.None => 1,
            DetailFactor.Orientation => OrientationOf(a, b, pair),
            DetailFactor.Quadrupole => a.Quadrupole * b.Quadrupole,
            DetailFactor.HighTemperature => a.HighTemperature * b.HighTemperature,
            DetailFactor.Dipole => a.Dipole * b.Dipole,
            DetailFactor.Association => a.Association * b.Association,
            _ => throw new InvalidOperationException($"There is no factor {term.Factor}."),
        };
        double energy = pair.VirialEnergy * Math.Sqrt(a.Energy * b.Energy);
        return factor == 0 ? 0 : factor * Math.Pow(energy, term.U) * Math.Pow(a.Size * b.Size, 1.5);
    }

    private static double OrientationOf(DetailComponent a, DetailComponent b, DetailPair pair) =>
        pair.Orientation * (a.Orientation + b.Orientation) / 2;
}

/// <summary>The parameters of a mixture, or their derivatives by a mole fraction.</summary>
/// <param name="Volume">K³ in L/mol.</param>
/// <param name="Energy">U in K.</param>
/// <param name="Orientation">G.</param>
/// <param name="Quadrupole">Q.</param>
/// <param name="HighTemperature">F.</param>
/// <param name="Virials">
/// The parts of the second virial coefficient that belong to the first 18 terms, in L/mol·K^u, without their coefficients.
/// </param>
internal sealed record DetailParameters(
    double Volume,
    double Energy,
    double Orientation,
    double Quadrupole,
    double HighTemperature,
    ImmutableArray<double> Virials);
