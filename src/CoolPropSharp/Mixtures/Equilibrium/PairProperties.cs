using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// The properties of two phases together, and how they change with temperature, pressure and the distribution of the components
/// among the phases.
/// </summary>
internal sealed class PairProperties(PhasePair pair)
{
    private readonly PartialProperties _ofLiquid = pair.Liquid.Properties.Value;
    private readonly PartialProperties _ofVapour = pair.Vapour.Properties.Value;

    /// <summary>The liquid as if it were one fluid.</summary>
    public HomogeneousState Liquid { get; } = pair.Liquid.Mixture.Equation.At(pair.Temperature, pair.Liquid.Density);

    /// <summary>The vapour as if it were one fluid.</summary>
    public HomogeneousState Vapour { get; } = pair.Vapour.Mixture.Equation.At(pair.Temperature, pair.Vapour.Density);

    private double GasConstant => pair.Liquid.Mixture.Equation.GasConstant;

    /// <summary>
    /// A property of one mole of the mixture. For the density it is the volume, because only volumes add up.
    /// </summary>
    /// <param name="property">Molar density, enthalpy, entropy or internal energy.</param>
    public PairProperty Of(Property property)
    {
        if (property == Property.MolarInternalEnergy)
        {
            return Of(Property.MolarEnthalpy).MinusPressureTimes(Of(Property.MolarDensity), pair.Pressure);
        }

        PairProperty liquid = OfPhase(Liquid, property);
        PairProperty vapour = OfPhase(Vapour, property);
        double Total(double ofLiquid, double ofVapour) => (1 - pair.Quality) * ofLiquid + pair.Quality * ofVapour;
        return new PairProperty(
            Total(liquid.Value, vapour.Value),
            Total(liquid.PerTemperature, vapour.PerTemperature),
            Total(liquid.PerPressure, vapour.PerPressure),
            [.. Enumerable.Range(0, pair.LogRatios.Length).Select(i => ChangeByEvaporation(property, i))]);
    }

    /// <summary>The property of one mole of a phase whose composition does not change.</summary>
    private static PairProperty OfPhase(HomogeneousState phase, Property property)
    {
        Gradient pressure = phase.GradientOf(Property.Pressure);
        bool isVolume = property == Property.MolarDensity;
        Gradient slopes = isVolume ? new Gradient(0, -1 / (phase.Density * phase.Density)) : phase.GradientOf(property);
        double perPressure = slopes.Y / pressure.Y;
        return new PairProperty(
            isVolume ? 1 / phase.Density : phase[property], slopes.X - perPressure * pressure.X, perPressure, []);
    }

    /// <summary>
    /// The change when one mole of a component goes from the liquid to the vapour at constant temperature and pressure: the
    /// difference of its partial molar properties. What the ideal gas contributes to its enthalpy is the same in both phases.
    /// </summary>
    private double ChangeByEvaporation(Property property, int component)
    {
        if (property == Property.MolarDensity)
        {
            return _ofVapour.PartialVolume(component) - _ofLiquid.PartialVolume(component);
        }

        double temperature = pair.Temperature;
        double enthalpy = GasConstant * temperature * temperature
            * (_ofLiquid.LogCoefficientPerTemperature(component) - _ofVapour.LogCoefficientPerTemperature(component));

        // ln f_i of the vapour minus that of the liquid. It is zero in equilibrium.
        double potential = pair.LogRatios[component]
            - pair.Liquid.LogCoefficients[component] + pair.Vapour.LogCoefficients[component];
        return property == Property.MolarEnthalpy ? enthalpy : enthalpy / temperature - GasConstant * potential;
    }
}

/// <summary>A property of one mole of a mixture with two phases, and its derivatives.</summary>
/// <param name="Value">The property.</param>
/// <param name="PerTemperature">Per K, at constant pressure and amounts in the phases.</param>
/// <param name="PerPressure">Per Pa, at constant temperature and amounts in the phases.</param>
/// <param name="PerEvaporation">Per mole of each component that goes from the liquid to the vapour.</param>
internal readonly record struct PairProperty(
    double Value, double PerTemperature, double PerPressure, double[] PerEvaporation)
{
    /// <summary>The internal energy, if this is the enthalpy: u = h - p·v.</summary>
    /// <param name="volume">In m³/mol.</param>
    /// <param name="pressure">In Pa.</param>
    public PairProperty MinusPressureTimes(PairProperty volume, double pressure) => new(
        Value - pressure * volume.Value,
        PerTemperature - pressure * volume.PerTemperature,
        PerPressure - pressure * volume.PerPressure - volume.Value,
        [.. PerEvaporation.Zip(volume.PerEvaporation, (enthalpy, ofVolume) => enthalpy - pressure * ofVolume)]);
}
