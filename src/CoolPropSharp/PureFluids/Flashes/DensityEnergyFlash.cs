using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>
/// Finds the state for a density and enthalpy, entropy or internal energy.
/// </summary>
/// <remarks>
/// When a closed container is heated, the energies of its content rise steadily, whether it is liquid, gas or both. So
/// the temperature is searched without asking for the phase first: at each temperature, <see cref="TemperatureFlash"/>
/// tells whether the content boils. This holds for stable states only. The original also accepts others: see 03-17.6 in
/// docs/DIFFERENCES.md.
/// </remarks>
internal sealed class DensityEnergyFlash(PureFluidEquations fluid, TemperatureFlash atTemperature)
{
    /// <summary>
    /// Largest error of the property at the end of the search, as a fraction of its typical size. It is strict because
    /// the slope changes abruptly where the fluid starts to boil, and there the last step gains little.
    /// </summary>
    private const double Accuracy = 1e-13;

    /// <summary>Largest error of the property in a result, as a fraction of its typical size.</summary>
    private const double LargestError = 1e-8;

    /// <summary>
    /// The same for the only state that was found. An iterated saturation curve is not smooth in the last 1e-5 below the critical
    /// temperature, so the property jumps a little there.
    /// </summary>
    private const double LargestErrorAtJump = 1e-6;

    private readonly FluidLimits _limits = fluid.Limits;
    private readonly ResultCheck _check = new(fluid);
    private readonly BlendMixtureSearch _mixtures = new(fluid);

    /// <summary>Most searches begin at the critical temperature.</summary>
    private readonly EquationAtTemperature _atCriticalTemperature = fluid.Equation.AtTemperature(fluid.Limits.CriticalTemperature);

    /// <param name="density">In mol/m³.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    public FlashResult Solve(double density, Property property, double value)
    {
        _limits.ThrowIfTooDense(density);
        if (fluid.IsBlend && ResultCheck.OrNull(() => _mixtures.FindByDensity(density, property, value)) is { } mixture)
        {
            return mixture;
        }

        (RisingRoot root, FlashResult? result) = Search(density, property, value, StartFor(density, property, value));
        if (result is null)
        {
            (string size, string side) = root.Position == RootPosition.BelowRange ? ("small", "below") : ("large", "above");
            throw new OutOfRangeException(
                $"The value {value} of {property} at {density} mol/m³ is too {size}. It belongs to a temperature {side} "
                + $"{root.X} K, the limit of the equation of state.");
        }

        if (!Has(result, property, value))
        {
            FlashResult? other = (fluid.IsBlend ? BoilingBlend(density, property, value) : null)
                ?? UniformState(root.X, density, property, value);
            result = other
                ?? (Has(result, property, value, LargestErrorAtJump) ? result : null)
                ?? throw new SolutionNotFoundException(
                    $"No state with {density} mol/m³ and {property} = {value} was found near {root.X} K.");
        }

        return result.Pressure <= _limits.SearchPressure
            ? result
            : throw new OutOfRangeException(
                $"A fluid with {density} mol/m³ and {property} = {value} would have a pressure of "
                + $"{result.Pressure} Pa. No equation of state is valid there.");
    }

    /// <summary>
    /// The temperature in K at which the search begins. A fluid with more energy than at the critical temperature is hotter and cannot
    /// boil, so only the others are worth an estimate.
    /// </summary>
    private double StartFor(double density, Property property, double value)
    {
        bool mayBoil = value < _atCriticalTemperature.StateAt(density)[property];
        return (mayBoil ? fluid.Estimate?.AtDensity(density, property, value) : null) ?? _limits.CriticalTemperature;
    }

    /// <summary>
    /// Close to the critical point the properties of a blend jump at some temperatures, and the search ends at the
    /// jump. The solution is then a boiling liquid whose pressure is beyond the end of the dew curve, or a mixture that
    /// is a little hotter than the critical temperature of the equation of state.
    /// </summary>
    /// <returns>The state, or null if there is none.</returns>
    private FlashResult? BoilingBlend(double density, Property property, double value)
    {
        FlashResult MixtureOf(SaturatedPhases phases) =>
            FlashResult.TwoPhase(fluid.Equation, phases, phases.QualityAtDensity(density));

        IEnumerable<FlashResult> liquids = fluid.Saturation
            .Find(Property.MolarDensity, density, quality: 0)
            .Select(phases => FlashResult.TwoPhase(fluid.Equation, phases, 0));
        IEnumerable<FlashResult> mixtures = fluid.Saturation
            .FindMixtures(phases => ValueIn(MixtureOf(phases), property) - value)
            .Select(MixtureOf)
            .Where(mixture => Math.Abs(mixture.Density / density - 1) <= LargestError);

        return liquids.Concat(mixtures).FirstOrDefault(state => Has(state, property, value));
    }

    /// <summary>
    /// The fluid at the end of the search if it does not boil. Next to the critical point the last digits can decide whether it
    /// boils, and then the property jumps. Returns null if the uniform fluid does not have the wanted property either.
    /// </summary>
    /// <remarks>
    /// The curves of a blend do not fit exactly to its equation, so its property jumps further where it ceases to boil. No mixture
    /// has a value within the jump, but the uniform fluid has it at a slightly lower temperature. The original finds it, too.
    /// Next to the triple point a pure liquid could have the wanted property only if it was stretched. That is no solution.
    /// </remarks>
    private FlashResult? UniformState(double jump, double density, Property property, double value)
    {
        double temperature = fluid.IsBlend ? TemperatureOfUniformFluid(jump, density, property, value) : jump;
        HomogeneousState state = fluid.Equation.At(temperature, density);
        FlashResult result = fluid.SinglePhase(state, state.Pressure);
        bool mayExist = fluid.IsBlend ? state.Pressure > 0 : !_check.IsStretched(state);
        return mayExist && state.IsStable && Has(result, property, value) ? result : null;
    }

    /// <summary>The temperature in K near another one at which the fluid has a property if it does not boil.</summary>
    private double TemperatureOfUniformFluid(double start, double density, Property property, double value)
    {
        // Generous: with the blends of this library the temperatures differ by less than 0.1 %.
        const double LargestDistance = 0.01;
        return RisingFunction.FindRoot(
            temperature =>
            {
                HomogeneousState state = fluid.Equation.At(temperature, density);
                return (state[property] - value, state.GradientOf(property).X);
            },
            start * (1 - LargestDistance),
            start * (1 + LargestDistance),
            start,
            fluid.ToleranceOf(property)).X;
    }

    private bool Has(FlashResult state, Property property, double value, double largestError = LargestError) =>
        Math.Abs(ValueIn(state, property) - value) <= largestError * fluid.SizeOf(property);

    private double ValueIn(FlashResult state, Property property) => fluid.ValueIn(state, property);

    /// <summary>
    /// Like <see cref="Solve"/>, but returns null together with the position of the solution when it is out of range.
    /// </summary>
    /// <param name="density">In mol/m³.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    /// <param name="startTemperature">In K. The closer it is to the solution, the faster is the search.</param>
    public (RisingRoot Temperature, FlashResult? Result) Search(
        double density, Property property, double value, double startTemperature)
    {
        RisingRoot root = RisingFunction.FindRoot(
            temperature =>
            {
                (double found, double slope) = Evaluate(temperature, density, property);
                return (found - value, slope);
            },
            LowestTemperature(density),
            _limits.SearchTemperature,
            startTemperature,
            residualTolerance: Accuracy * fluid.SizeOf(property));

        return (root, root.Position == RootPosition.InRange ? atTemperature.SolveWithDensity(root.X, density) : null);
    }

    /// <summary>A liquid under high pressure can be colder than the triple point.</summary>
    private double LowestTemperature(double density) => density > fluid.ColdestLiquidDensity
        ? fluid.Phases.LowestLiquidTemperature()
        : _limits.LowestBoilingTemperature;

    /// <summary>The property and its derivative with respect to temperature at constant density.</summary>
    private (double Value, double Slope) Evaluate(double temperature, double density, Property property)
    {
        if (temperature == _limits.CriticalTemperature)
        {
            HomogeneousState critical = _atCriticalTemperature.StateAt(density); // Nothing boils at this temperature.
            return (critical[property], critical.GradientOf(property).X);
        }

        // Below the triple point nothing boils. Whether the fluid would be solid is only checked for the solution.
        FlashResult? found = temperature >= _limits.LowestBoilingTemperature
            ? atTemperature.SolveWithDensity(temperature, density)
            : null;
        if (found?.Boiling is { HasDistinctPhases: true } mixture)
        {
            // The slope needs the whole states of both phases, and the value then follows from them.
            double slope = mixture.SlopeForSearch(property, Property.Temperature, Property.MolarDensity);
            return (mixture[property], slope);
        }

        HomogeneousState state = found?.Uniform ?? fluid.Equation.At(temperature, density);
        return (state[property], state.GradientOf(property).X);
    }
}
