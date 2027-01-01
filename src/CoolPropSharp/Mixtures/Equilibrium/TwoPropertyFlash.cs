using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds the state of a mixture when neither the temperature nor the pressure is known, but a density and an energy, or an
/// entropy and one of the other energies.
/// </summary>
/// <remarks>
/// The temperature is varied. At every temperature <see cref="PropertyFlash"/> finds the state that has the first property,
/// and the second one rises with the temperature.
/// </remarks>
/// <param name="equation">The equation of the components.</param>
/// <param name="whole">The composition of the whole mixture.</param>
/// <param name="uniform">Finds the uniform states of this mixture. All calculations for the mixture can share it.</param>
internal sealed class TwoPropertyFlash(IMixtureEquation equation, Composition whole, UniformFlash uniform)
{
    /// <summary>The largest error of the second property, relative to its value plus 1 J/mol or 1 J/(mol·K).</summary>
    private const double Tolerance = 1e-8;

    private readonly UniformFlash _uniform = uniform;
    private readonly PropertyFlash _atTemperature = new(equation, whole, uniform);
    private readonly StabilityTest _stability = new(equation);

    /// <summary>Finds temperature, pressure and phases.</summary>
    /// <param name="first">Molar density or entropy.</param>
    /// <param name="firstValue">Its value.</param>
    /// <param name="second">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="secondValue">Its value.</param>
    /// <exception cref="SolutionNotFoundException">There is no such state.</exception>
    public StableState Find(Property first, double firstValue, Property second, double secondValue)
    {
        UniformPhase? uniform = _uniform.WithoutTemperature(first, firstValue, second, secondValue);
        bool isThin = uniform?.Density < uniform?.Mixture.DensityBetweenGasAndLiquid;
        var wanted = new Wanted(first, firstValue, second, secondValue, isThin);

        // This is above most temperatures at which there are two phases. Searches below them take long, because several phases
        // can exist there.
        double usual = whole.Average(i => equation.Components[i].CriticalTemperature);
        StableState? found = uniform is not null && _atTemperature.IsStable(uniform)
            ? new StableState(uniform)
            : VaryTemperature(wanted, usual, _uniform.LowestTemperature, areDoubtfulAllowed: true);
        if (found is not null && _stability.KnowsAllLiquids(found.LightestPhase))
        {
            return found;
        }

        // If a liquid is missing there, the real state is warmer: condensation gives heat.
        double coldest = found?.Point.Temperature ?? _uniform.LowestTemperature;
        return VaryTemperature(wanted, found?.Point.Temperature ?? usual, coldest, areDoubtfulAllowed: false)
            ?? found
            ?? FindColdWater(wanted)
            ?? throw _uniform.NotFound((first, firstValue), (second, secondValue));
    }

    /// <summary>
    /// The last resort for entropy with another energy. In water colder than about 277 K the entropy rises when it is compressed, so
    /// one temperature and entropy can belong to two densities, and the usual way misses the right one.
    /// </summary>
    private StableState? FindColdWater(Wanted wanted)
    {
        IEnumerable<UniformPhase> uniform = (wanted.First, wanted.Second) switch
        {
            (Property.MolarEntropy, Property.MolarInternalEnergy) =>
                _uniform.WithEntropyAndInternalEnergy(wanted.FirstValue, wanted.SecondValue),
            (Property.MolarEntropy, Property.MolarEnthalpy) =>
                _uniform.WithEntropyAndEnthalpy(wanted.FirstValue, wanted.SecondValue),
            _ => [],
        };
        return uniform.FirstOrDefault(_atTemperature.IsStable) is { } found ? new StableState(found) : null;
    }

    /// <summary>Varies the temperature.</summary>
    /// <param name="wanted">Both properties.</param>
    /// <param name="start">The first temperature in K.</param>
    /// <param name="lowest">The lowest one.</param>
    /// <param name="areDoubtfulAllowed">Whether the equation may lack the liquid of a component.</param>
    private StableState? VaryTemperature(Wanted wanted, double start, double lowest, bool areDoubtfulAllowed)
    {
        double tolerance = Tolerance * (Math.Abs(wanted.SecondValue) + 1);
        StableState? last = null;
        double DifferenceAt(double temperature)
        {
            const double Rounding = 1e-12;
            last = (last is null ? null : _atTemperature.Follow(last, temperature, wanted.First, wanted.FirstValue))
                ?? _atTemperature.AtTemperature(temperature, wanted.First, wanted.FirstValue);
            if (!areDoubtfulAllowed && !_stability.KnowsAllLiquids(last.LightestPhase))
            {
                return double.NaN;
            }

            double difference = last[wanted.Second] - wanted.SecondValue;
            return Math.Abs(difference) > Rounding * (Math.Abs(wanted.SecondValue) + 1) ? difference : 0;
        }

        if (FindTemperature(DifferenceAt, start, lowest, wanted.IsThin) is { } temperature
            && Math.Abs(DifferenceAt(temperature)) <= tolerance)
        {
            // Following a state is fast, but does not notice when another one becomes more stable.
            StableState stable = last!.Pair is { } pair && _stability.FindBetterPhases(pair).Any()
                ? _atTemperature.AtTemperature(temperature, wanted.First, wanted.FirstValue)
                : last;
            return Math.Abs(stable[wanted.Second] - wanted.SecondValue) <= tolerance ? stable : null;
        }

        return null;
    }

    /// <summary>Finds the root of a rising function that has no value at some temperatures.</summary>
    /// <param name="function">The function.</param>
    /// <param name="start">The first temperature in K.</param>
    /// <param name="lowest">The lowest one.</param>
    /// <param name="isThin">
    /// Whether the mixture has the density of a gas. The pressure of a dense one changes so fast with the temperature that there
    /// may be states only in a narrow range, which long steps would miss.
    /// </param>
    private double? FindTemperature(Func<double, double> function, double start, double lowest, bool isThin)
    {
        const int Halvings = 15; // Every state takes long, but the range with two phases can be very narrow.
        const double NarrowRange = 0.1; // of ln T
        var search = new RootSearch(function, halvings: Halvings);
        double valueAtStart = search.ValueAt(start);
        double longestStep = isThin ? double.PositiveInfinity : NarrowRange;
        return valueAtStart switch
        {
            > 0 => WalkTo(lowest),
            <= 0 => WalkTo(_uniform.HighestTemperature),

            // A thin mixture has too many phases there, and fewer at higher temperatures. For a dense one, no pressure is high
            // enough, and this is even worse at higher temperatures.
            _ when isThin => WalkTo(_uniform.HighestTemperature) ?? WalkTo(lowest),
            _ => WalkTo(lowest) ?? WalkTo(_uniform.HighestTemperature),
        };

        double? WalkTo(double limit) => Walk(search, new CurvePoint(start, valueAtStart), limit, longestStep);
    }

    /// <summary>
    /// Goes from one temperature towards another one in growing steps until the function changes its sign, or until it has no
    /// value any more, or until it had no value and now has one of the wanted sign.
    /// </summary>
    private static double? Walk(RootSearch search, CurvePoint start, double limit, double longestStep)
    {
        const double FirstStep = 0.03;
        const double Growth = 1.5;
        int direction = Math.Sign(limit - start.X);
        CurvePoint last = start;
        double way = 0; // of ln T
        for (double step = FirstStep; last.X != limit; step = Math.Min(Growth * step, longestStep))
        {
            way += step;
            double temperature = start.X * Math.Exp(direction * way);
            temperature = (limit - temperature) * direction > 0 ? temperature : limit;
            var next = new CurvePoint(temperature, search.ValueAt(temperature));
            bool isBehind = next.Y * direction >= 0;
            bool hasEnded = double.IsNaN(next.Y) && !double.IsNaN(last.Y);
            if ((isBehind || hasEnded) && search.AmongSteady([last, next]) is { } root)
            {
                return root;
            }

            if (isBehind)
            {
                return null; // The function rises, so it has no root further away.
            }

            last = next;
        }

        return null;
    }

    /// <summary>The two properties that a state must have.</summary>
    /// <param name="First">Molar density or entropy.</param>
    /// <param name="FirstValue">Its value.</param>
    /// <param name="Second">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="SecondValue">Its value.</param>
    /// <param name="IsThin">Whether a uniform mixture with these properties has the density of a gas.</param>
    private readonly record struct Wanted(
        Property First, double FirstValue, Property Second, double SecondValue, bool IsThin);
}
