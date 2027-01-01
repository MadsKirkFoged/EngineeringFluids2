using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Cubics;

/// <summary>
/// Finds the state of a pure fluid for a density and enthalpy, entropy or internal energy, and for enthalpy and entropy.
/// </summary>
/// <remarks>
/// When a closed container is heated, the energies of its content rise steadily, whether it is liquid, gas or both. So the
/// temperature is searched without asking for the phase first.
/// </remarks>
internal sealed class CubicDensityFlash(PureCubic fluid, CubicTemperatureFlash atTemperature)
{
    /// <summary>
    /// Largest error of the property at the end of the search, as a fraction of its typical size. It is strict because the
    /// slope changes abruptly where the fluid starts to boil, and there the last step gains little.
    /// </summary>
    private const double Accuracy = 1e-13;

    private readonly EquationOfState _equation = fluid.Equation;
    private readonly FluidLimits _limits = fluid.Limits;

    /// <param name="density">In mol/m³.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    public FlashResult Solve(double density, Property property, double value)
    {
        if (density < fluid.DensityOfClosePacking)
        {
            RisingRoot root = SearchTemperature(density, property, value, _limits.CriticalTemperature);
            if (root.Position == RootPosition.InRange)
            {
                return atTemperature.SolveWithDensity(root.X, density);
            }
        }

        throw new OutOfRangeException(
            $"At {density} mol/m³, no temperature between {fluid.LowestTemperature} K and {fluid.HighestTemperature} K gives "
            + $"{property} = {value}.");
    }

    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="entropy">In J/(mol·K).</param>
    public FlashResult SolveWithEnthalpyAndEntropy(double enthalpy, double entropy)
    {
        FlashResult? state;
        try
        {
            state = Find(enthalpy, entropy, startsAtCriticalTemperature: false);
        }
        catch (OutOfRangeException)
        {
            state = null;
        }

        return state
            ?? Find(enthalpy, entropy, startsAtCriticalTemperature: true)
            ?? throw new OutOfRangeException(
                $"No state between {fluid.LowestTemperature} K and {fluid.HighestTemperature} K has an enthalpy of {enthalpy} "
                + $"J/mol and an entropy of {entropy} J/(mol·K).");
    }

    /// <summary>
    /// When a fluid is compressed at constant entropy, its enthalpy rises, because dh = v·dp. So the density is searched, and
    /// for each density the temperature that gives the entropy.
    /// </summary>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="entropy">In J/(mol·K).</param>
    /// <param name="startsAtCriticalTemperature">
    /// Whether every search for a temperature starts at the critical one. It is faster to start from the temperature before, which
    /// belongs to a density nearby. But the entropy is not steady where the saturation curve begins, and a search that starts below
    /// this temperature can end at a wrong one.
    /// </param>
    /// <returns>The state, or null if the search does not find it.</returns>
    private FlashResult? Find(double enthalpy, double entropy, bool startsAtCriticalTemperature)
    {
        const double LowestDensity = 1e-30; // In mol/m³.
        const double AlmostPacked = 1 - 1e-12;
        double size = fluid.SizeOf(Property.MolarEnthalpy);

        double lastTemperature = _limits.CriticalTemperature;
        double Start() => startsAtCriticalTemperature ? _limits.CriticalTemperature : lastTemperature;
        RisingRoot root = RisingFunction.FindRoot(
            logarithm =>
            {
                lastTemperature = Start();
                return DifferenceOfEnthalpy(Math.Exp(logarithm), enthalpy, entropy, ref lastTemperature);
            },
            Math.Log(LowestDensity),
            Math.Log(AlmostPacked * fluid.DensityOfClosePacking),
            Math.Log(_limits.CriticalDensity),
            residualTolerance: Accuracy * size);

        if (root.Position != RootPosition.InRange)
        {
            return null;
        }

        double density = Math.Exp(root.X);
        RisingRoot temperature = SearchTemperature(density, Property.MolarEntropy, entropy, Start());
        if (temperature.Position != RootPosition.InRange)
        {
            return null;
        }

        FlashResult state = atTemperature.SolveWithDensity(temperature.X, density);
        return fluid.Has(state, Property.MolarEnthalpy, enthalpy) && fluid.Has(state, Property.MolarEntropy, entropy)
            ? state
            : null;
    }

    /// <summary>
    /// The difference from the wanted enthalpy at a density, and its slope with respect to the logarithm of the density. Where
    /// no temperature gives the entropy, it is only known on which side the solution lies.
    /// </summary>
    /// <param name="density">In mol/m³.</param>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="entropy">In J/(mol·K).</param>
    /// <param name="temperature">Where the search for the temperature starts in K. It is replaced by what was found.</param>
    private (double Difference, double Slope) DifferenceOfEnthalpy(
        double density, double enthalpy, double entropy, ref double temperature)
    {
        RisingRoot root = SearchTemperature(density, Property.MolarEntropy, entropy, temperature);
        temperature = root.X;
        if (root.Position != RootPosition.InRange)
        {
            // Even the coldest fluid has too much entropy, so it must be denser. The hottest one must be thinner.
            double difference = root.Position == RootPosition.BelowRange
                ? double.NegativeInfinity
                : double.PositiveInfinity;
            return (difference, 0);
        }

        // At constant entropy dh/d(ln rho) = dp/drho, which has the same form for one phase and for two.
        if (Boiling(temperature, density) is { } mixture)
        {
            return (
                mixture[Property.MolarEnthalpy] - enthalpy,
                mixture.PartialDerivative(Property.Pressure, Property.MolarDensity, Property.MolarEntropy));
        }

        HomogeneousState state = _equation.At(temperature, density);
        return (
            state.Enthalpy - enthalpy,
            state.PartialDerivative(Property.Pressure, Property.MolarDensity, Property.MolarEntropy));
    }

    private RisingRoot SearchTemperature(double density, Property property, double value, double start) =>
        RisingFunction.FindRoot(
            temperature =>
            {
                (double found, double slope) = ValueAt(temperature, density, property);
                return (found - value, slope);
            },
            fluid.LowestTemperature,
            fluid.HighestTemperature,
            start,
            residualTolerance: Accuracy * fluid.SizeOf(property));

    /// <summary>The property and its derivative with respect to temperature at constant density.</summary>
    private (double Value, double Slope) ValueAt(double temperature, double density, Property property)
    {
        if (Boiling(temperature, density) is { } mixture)
        {
            return (mixture[property], mixture.PartialDerivative(property, Property.Temperature, Property.MolarDensity));
        }

        HomogeneousState state = _equation.At(temperature, density);
        return (state[property], state.GradientOf(property).X);
    }

    /// <summary>Liquid and vapour, or null when the fluid is uniform or the saturation curve does not reach so far.</summary>
    private TwoPhaseProperties? Boiling(double temperature, double density)
    {
        if (temperature >= _limits.CriticalTemperature || !fluid.Saturation.Covers(temperature))
        {
            return null;
        }

        SaturatedPhases phases = fluid.Saturation.AtTemperature(temperature);
        return density < phases.Liquid.Density && density > phases.Vapour.Density
            ? new TwoPhaseProperties(_equation, phases, phases.QualityAtDensity(density))
            : null;
    }
}
