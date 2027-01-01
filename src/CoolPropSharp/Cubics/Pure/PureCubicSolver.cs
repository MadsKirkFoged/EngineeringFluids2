using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Cubics;

/// <summary>Finds the state of a pure fluid from two properties.</summary>
/// <remarks>
/// The flash calculations for Helmholtz energy equations would also work, but they have to search what a cubic equation gives
/// directly: the densities for a temperature and pressure, and the saturation curve.
/// </remarks>
internal sealed class PureCubicSolver
{
    private readonly PureCubic _fluid;
    private readonly CubicTemperatureFlash _withTemperature;
    private readonly CubicPressureFlash _withPressure;
    private readonly CubicDensityFlash _withDensity;

    /// <param name="equation">The equation for one component.</param>
    public PureCubicSolver(CubicMixtureEquation equation)
    {
        _fluid = new PureCubic(equation);
        _withTemperature = new CubicTemperatureFlash(_fluid);
        _withPressure = new CubicPressureFlash(_fluid);
        _withDensity = new CubicDensityFlash(_fluid, _withTemperature);
    }

    /// <summary>Finds the state from two known properties, in any order.</summary>
    /// <param name="first">The first one, on a molar basis.</param>
    /// <param name="second">The second one, on a molar basis.</param>
    /// <param name="imposedPhase">
    /// The phase if it is known. It has an effect when temperature is given with pressure, density, entropy or internal energy.
    /// All other pairs lead to a single state.
    /// </param>
    /// <exception cref="UnsupportedInputException">The two properties cannot be used together.</exception>
    /// <exception cref="OutOfRangeException">There is no such state in the range of the equation.</exception>
    public FlashResult Solve(KnownProperty first, KnownProperty second, Phase? imposedPhase)
    {
        (KnownProperty a, KnownProperty b) = KnownProperty.Sort(first, second);
        return (a.Property, b.Property) switch
        {
            (Property.Temperature, Property.Pressure) =>
                _withTemperature.SolveWithPressure(a.Value, b.Value, imposedPhase),
            (Property.Temperature, Property.MolarDensity) =>
                _withTemperature.SolveWithDensity(a.Value, b.Value, imposedPhase),
            (Property.Temperature, Property.MolarEntropy or Property.MolarInternalEnergy) =>
                _withTemperature.SolveWithEnergy(a.Value, b.Property, b.Value, imposedPhase),
            (Property.Temperature, Property.MolarQuality) =>
                FlashResult.TwoPhase(_fluid.Equation, _fluid.Saturation.AtTemperature(a.Value), b.Value),

            (Property.Pressure, Property.MolarQuality) =>
                FlashResult.TwoPhase(_fluid.Equation, _fluid.Saturation.AtPressure(a.Value), b.Value),
            (Property.Pressure, Property.MolarDensity) => _withPressure.SolveWithDensity(a.Value, b.Value),
            (Property.Pressure, _) when b.IsMolarEnergy => _withPressure.SolveWithEnergy(a.Value, b.Property, b.Value),

            (Property.MolarQuality, _) when b.IsMolarEnergy || b.Property == Property.MolarDensity =>
                SolveWithQuality(a.Value, b.Property, b.Value),

            (Property.MolarDensity, _) when b.IsMolarEnergy => _withDensity.Solve(a.Value, b.Property, b.Value),
            (Property.MolarEnthalpy, Property.MolarEntropy) =>
                _withDensity.SolveWithEnthalpyAndEntropy(a.Value, b.Value),

            (Property.Temperature, Property.MolarEnthalpy) => throw new UnsupportedInputException(
                "Temperature and enthalpy do not determine a state, because the enthalpy of a dense fluid has a minimum. Two "
                + "different pressures can belong to them."),
            _ => throw new UnsupportedInputException(
                $"The state cannot be calculated from {a.Property} and {b.Property}."),
        };
    }

    private FlashResult SolveWithQuality(double quality, Property property, double value)
    {
        IReadOnlyList<SaturatedPhases> solutions = _fluid.Saturation.Find(property, value, quality);
        return solutions.Count switch
        {
            0 => throw new OutOfRangeException(
                $"No saturated state with a vapour quality of {quality} has {property} = {value}."),
            1 => FlashResult.TwoPhase(_fluid.Equation, solutions[0], quality),
            _ => throw new AmbiguousStateException(
                $"Several saturated states with a vapour quality of {quality} have {property} = {value}. Their temperatures "
                + $"are {string.Join(" K, ", solutions.Select(phases => phases.Liquid.Temperature))} K."),
        };
    }
}
