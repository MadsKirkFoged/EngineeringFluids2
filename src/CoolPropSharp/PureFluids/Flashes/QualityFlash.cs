using CoolPropSharp.PureFluids.Equilibrium;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>Finds the state for a vapour quality and one other property.</summary>
internal sealed class QualityFlash(PureFluidEquations fluid)
{
    private readonly SaturationCurve _saturation = fluid.Saturation;

    /// <param name="pressure">In Pa.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    public FlashResult SolveWithPressure(double pressure, double quality) => FlashResult.TwoPhase(
        fluid.Equation,
        quality == 0 ? _saturation.AtBubblePressure(pressure) : _saturation.AtPressure(pressure),
        quality);

    /// <param name="temperature">In K.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    public FlashResult SolveWithTemperature(double temperature, double quality)
    {
        if (!fluid.IsBlend)
        {
            return FlashResult.TwoPhase(fluid.Equation, _saturation.AtTemperature(temperature), quality);
        }

        // Liquid and vapour of a blend that have the same temperature are not in equilibrium with each other.
        SaturatedPhases phases = quality switch
        {
            0 => _saturation.AtBubbleTemperature(temperature),
            1 => _saturation.AtDewTemperature(temperature),
            _ when _saturation.IsCritical(temperature) => _saturation.AtTemperature(temperature),
            _ => throw new UnsupportedInputException(
                $"The vapour quality of a blend at a given temperature must be 0 or 1, but it is {quality}. For a "
                + $"quality in between, give the pressure instead of the temperature."),
        };
        return FlashResult.TwoPhase(fluid.Equation, phases, quality);
    }

    /// <param name="property">Molar density, enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    /// <param name="temperatureGuess">
    /// Chooses the nearest one when several temperatures match, in K. Without it this is an error.
    /// </param>
    public FlashResult Solve(Property property, double value, double quality, double? temperatureGuess = null)
    {
        string AsText(SaturatedPhases phases) => InvariantText.Of($"{TemperatureOf(phases)}");

        double TemperatureOf(SaturatedPhases phases) =>
            phases.Liquid.Temperature + quality * (phases.Vapour.Temperature - phases.Liquid.Temperature);

        IReadOnlyList<SaturatedPhases> solutions = _saturation.Find(property, value, quality);
        SaturatedPhases solution = (solutions.Count, temperatureGuess) switch
        {
            (0, _) => throw new OutOfRangeException(
                $"No saturated state with a vapour quality of {quality} has {property} = {value}."),
            (1, _) => solutions[0],
            (_, { } guess) => solutions.MinBy(phases => Math.Abs(TemperatureOf(phases) - guess)),
            _ => throw new AmbiguousStateException(
                $"Several saturated states with a vapour quality of {quality} have {property} = {value}. Their "
                + $"temperatures are {string.Join(" K, ", solutions.Select(AsText))} K. A guess for the temperature selects one."),
        };
        return FlashResult.TwoPhase(fluid.Equation, solution, quality);
    }
}
