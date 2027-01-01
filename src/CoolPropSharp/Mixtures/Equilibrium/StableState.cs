using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>The state that a mixture takes by itself at some temperature and pressure: one phase or two.</summary>
internal sealed class StableState
{
    private readonly UniformPhase? _uniform;

    /// <summary>A single phase.</summary>
    public StableState(UniformPhase uniform)
    {
        _uniform = uniform;
        Point = uniform.Point;
    }

    /// <summary>
    /// Liquid and vapour in equilibrium. A search can pass a point where both have the same density, and exchange them.
    /// </summary>
    public StableState(PhasePair pair)
    {
        Pair = pair.WithDenserLiquid();
        Point = pair.Liquid.Point with { Density = pair.Density };
    }

    /// <summary>Liquid and vapour, or null for a single phase.</summary>
    public PhasePair? Pair { get; }

    /// <summary>The single phase, or the vapour if there are two.</summary>
    public UniformPhase LightestPhase => Pair?.Vapour ?? _uniform!;

    /// <summary>Temperature, pressure and the density of the whole mixture.</summary>
    public PhasePoint Point { get; }

    /// <summary>
    /// A property of the whole mixture: its molar density, enthalpy, entropy or internal energy, or its mass quality. A single
    /// phase has no quality, and the result is NaN.
    /// </summary>
    public double this[Property property] => property switch
    {
        Property.Temperature => Point.Temperature,
        Property.Pressure => Point.Pressure,
        Property.MolarDensity => Point.Density,
        Property.MassQuality => Pair?.MassQuality ?? double.NaN,
        _ when Pair is null => ValueOf(_uniform!, property),
        _ => (1 - Pair.Quality) * ValueOf(Pair.Liquid, property) + Pair.Quality * ValueOf(Pair.Vapour, property),
    };

    /// <summary>The form in which the models use a result.</summary>
    public MixtureFlashResult ToResult() => Pair is { } pair
        ? MixtureFlashResult.TwoPhase(new BoilingMixture(
            new MixturePhase(pair.Liquid.Composition, pair.Liquid.Point),
            new MixturePhase(pair.Vapour.Composition, pair.Vapour.Point),
            pair.Quality))
        : MixtureFlashResult.SinglePhase(_uniform!);

    private static double ValueOf(UniformPhase phase, Property molar) =>
        phase.Mixture.Equation.At(phase.Point.Temperature, phase.Density)[molar];
}
