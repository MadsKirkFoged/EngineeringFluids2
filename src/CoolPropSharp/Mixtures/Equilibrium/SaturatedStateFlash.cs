using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds the state of a mixture when its vapour quality is given together with a density, an enthalpy, an entropy or an
/// internal energy.
/// </summary>
/// <remarks>
/// There can be several such states. The enthalpy of a dew point, for example, first rises with the temperature and then falls.
/// As for a pure fluid, no one is preferred then: the error names all of them, and the temperature or the pressure of the right
/// one can be given instead of the other property.
/// </remarks>
/// <param name="equation">The equation of the components.</param>
/// <param name="whole">The composition of the whole mixture.</param>
internal sealed class SaturatedStateFlash(IMixtureEquation equation, Composition whole)
{
    /// <summary>The largest error of the property, relative to its value plus 1 in its unit.</summary>
    private const double Tolerance = 1e-8;

    private readonly EquilibriumSolver _solver = new(equation, whole);
    private readonly QualityFlash _flash = new(equation, whole);
    private readonly MixtureLimits _limits = equation.At(whole).Limits;

    /// <summary>Finds temperature, pressure and phases.</summary>
    /// <param name="quality">The molar or the mass quality.</param>
    /// <param name="property">Molar density, enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    /// <exception cref="OutOfRangeException">There is no such state.</exception>
    /// <exception cref="AmbiguousStateException">There are several.</exception>
    /// <exception cref="SolutionNotFoundException">A third phase forms, or no state with this quality is known.</exception>
    public StableState Find(KnownProperty quality, Property property, double value)
    {
        QualityLine line = FindLine(quality);
        PhasePair[] solutions = [.. SolutionsOn(line, property, value)];
        PhasePair[] stable = [.. solutions.Where(_flash.IsRealState)];

        // The equations often go on below their range, but a state within it is meant if there is one.
        PhasePair[] valid = [.. stable.Where(pair => pair.Temperature >= _limits.MinimumTemperature)];
        PhasePair[] candidates = valid.Length > 0 ? valid : stable;
        return candidates.Length switch
        {
            1 => new StableState(candidates[0]),
            > 1 => throw new AmbiguousStateException(
                $"Several states with {quality.Property} = {quality.Value} have {property} = {value}: "
                + $"{string.Join(", ", candidates.Select(AsText))}. Give the temperature or the pressure of one of them instead."),
            _ when solutions.Length > 0 => throw new SolutionNotFoundException(
                $"Liquid and vapour with {quality.Property} = {quality.Value} and {property} = {value} would be in equilibrium "
                + $"({AsText(solutions[0])}), but a third phase is more stable there. Such states cannot be calculated."),
            _ => throw new OutOfRangeException(
                $"No state of the mixture with {quality.Property} = {quality.Value} has {property} = {value}."),
        };
    }

    private static string AsText(PhasePair pair) => InvariantText.Of($"{pair.Temperature} K and {pair.Pressure} Pa");

    /// <summary>All states of a line that have the wanted value.</summary>
    private static IEnumerable<PhasePair> SolutionsOn(QualityLine line, Property property, double value)
    {
        var search = new RootSearch(
            position => line.StateAt(position) is { } pair ? new StableState(pair)[property] - value : double.NaN,
            (_, difference) => Math.Abs(difference) <= Tolerance * (Math.Abs(value) + 1));
        return search.AllAmong(Enumerable.Range(0, line.Count).Select(i => (double)i))
            .Select(line.StateAt)
            .OfType<PhasePair>();
    }

    /// <summary>Follows the states with the wanted quality, starting from the first one that is found.</summary>
    private QualityLine FindLine(KnownProperty quality)
    {
        const double LowestPressure = 1e-3;
        double[] parts = [0.7, 0.8, 0.6, 0.9, 0.5, 1];
        double usual = whole.Average(i => equation.Components[i].CriticalTemperature);
        double highest = equation.Components.Max(component => component.CriticalTemperature);
        double coldest = UniformFlash.Create(equation, whole).LowestTemperature;
        var range = new ConditionRange(coldest, LowestPressure, _limits.MaximumPressure);

        // A light gas with a little of a heavy component condenses far above the average of their critical temperatures.
        // The search for a mass quality begins there, because a failed start takes it four times as long.
        double[] scales = quality.Property == Property.MassQuality ? [highest, usual] : [usual, highest];
        return scales.SelectMany(scale => parts.Select(part => part * scale))
            .Select(temperature => FindStart(KnownCondition.OfTemperature(temperature), quality))
            .OfType<PhasePair>()
            .Select(start => new QualityLine(_solver, start, quality, range))
            .FirstOrDefault(line => line.Count > 1)
            ?? throw new SolutionNotFoundException(
                $"No liquid and vapour with {quality.Property} = {quality.Value} were found at any temperature.");
    }

    private PhasePair? FindStart(KnownCondition temperature, KnownProperty quality) =>
        quality.Property == Property.MolarQuality
            ? _flash.TryFind(temperature, quality.Value)
            : FindStartForMassQuality(temperature, quality.Value);

    /// <summary>
    /// A state with about the wanted mass quality. Which molar quality belongs to it depends on the phases, and the two numbers
    /// can be very different. So this begins with any two phases at the temperature, and halves the range of molar qualities.
    /// </summary>
    private PhasePair? FindStartForMassQuality(KnownCondition temperature, double massQuality)
    {
        const double CloseEnough = 1e-3; // QualityLine solves for the exact quality.

        // If a light gas holds a little of a heavy component, there are often two phases only at molar qualities close to 1.
        double[] firstQualities = [massQuality, 0.5, 0.9, 0.99];
        PhasePair? now = firstQualities
            .Select(quality => _flash.TryFind(temperature, quality))
            .FirstOrDefault(pair => pair is not null);
        if (now is null)
        {
            return null;
        }

        // Without vapour both qualities are 0, and without liquid they are 1.
        (double low, double high) = now.MassQuality < massQuality ? (now.Quality, 1.0) : (0.0, now.Quality);
        while (high - low > CloseEnough)
        {
            double middle = (low + high) / 2;
            PhasePair? next = _flash.ChangeQuality(now, temperature, middle);

            // If there are no two phases with this quality, the wanted state can only be on the side of the known one.
            bool isTooLow = next is null ? middle < now.Quality : next.MassQuality < massQuality;
            (low, high) = isTooLow ? (middle, high) : (low, middle);
            now = next ?? now;
        }

        // ChangeQuality does not test whether a third phase is more stable. A line that begins with such a state would be the wrong one.
        return _flash.IsRealState(now) ? now : null;
    }
}
