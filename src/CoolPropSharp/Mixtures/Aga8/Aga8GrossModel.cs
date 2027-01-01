using System.Collections.Immutable;
using CoolPropSharp.Mixtures.Aga8;

namespace CoolPropSharp;

/// <summary>A natural gas described by the GROSS equation of AGA Report No. 8, Part 1.</summary>
/// <remarks>
/// <para>
/// The equation needs no analysis of the gas. The heating value and the relative density, which are easily measured, are enough
/// together with the carbon dioxide. It gives only density and compressibility factor, from 263.15 K to 338.15 K and up to 12 MPa.
/// </para>
/// <para>
/// If the composition is known, use <see cref="GergModel"/>, which is more accurate, or <see cref="Aga8DetailModel"/>. Compared
/// with GERG-2008, the density of most gases is within 0.1 %. Cold gases above 10 MPa with much carbon dioxide or nitrogen can
/// be 2 % away. Hydrogen makes it worse: with 10 % of it, the usual difference is 0.15 %.
/// </para>
/// <para>
/// The equation is only for gases. If the model was created from a composition, liquids and mixtures of liquid and vapour are
/// found with GERG-2008 and refused, unless <see cref="Phase.Gas"/> is imposed. From a heating value it cannot be known whether a
/// gas condenses.
/// </para>
/// </remarks>
public sealed class Aga8GrossModel : FluidModel
{
    private const double GramPerKilogram = 1000;
    private const double JoulePerMegajoule = 1e6;

    private readonly bool _checkLimits;
    private readonly Lazy<Aga8GasTest>? _gasTest;

    private Aga8GrossModel(GrossGas gas, bool checkLimits, Lazy<Aga8GasTest>? gasTest = null)
    {
        Gas = gas;
        _checkLimits = checkLimits;
        _gasTest = gasTest;
        if (checkLimits)
        {
            ThrowIfUnusual(gas);
        }
    }

    /// <summary>Creates a gas from its composition.</summary>
    /// <param name="names">
    /// Components of <see cref="Aga8DetailModel.AllComponents"/>. Everything except for nitrogen and carbon dioxide counts as a
    /// hydrocarbon. With 13 % of hydrogen sulfide, this makes the density wrong by 17 %.
    /// </param>
    /// <param name="composition">Their mole fractions.</param>
    /// <param name="checkLimits">
    /// Whether to refuse gases and states for which the equation is not meant. The composition must then be within
    /// <see cref="Aga8Range.PipelineQuality"/>.
    /// </param>
    /// <exception cref="UnknownFluidException">A fluid does not exist, it is not a component, or it is named twice.</exception>
    /// <exception cref="OutOfRangeException">The gas is not a usual natural gas.</exception>
    public static Aga8GrossModel Create(IReadOnlyList<string> names, Composition composition, bool checkLimits = true)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(composition);
        ImmutableArray<DetailComponent> components = Aga8Tables.Published.FindAll(names);
        if (components.Length != composition.Count)
        {
            throw new ArgumentException(
                $"There are {components.Length} components, but {composition.Count} mole fractions.", nameof(composition));
        }

        if (checkLimits)
        {
            ThrowIfNotOfPipelineQuality(components, composition);
        }

        double nitrogen = FractionOf("nitrogen");
        double carbonDioxide = FractionOf("carbondioxide");
        double hydrocarbon = 1 - nitrogen - carbonDioxide;
        double heatingValue = composition.Average(i => GrossTables.Published.HeatingValueOf(components[i].Name));
        if (!(hydrocarbon > 0 && heatingValue > 0))
        {
            throw new OutOfRangeException("The GROSS equation needs a gas that contains hydrocarbons.");
        }

        double molarMass = composition.Average(i => components[i].MolarMass) * GramPerKilogram;
        return new Aga8GrossModel(
            new GrossGas(heatingValue / hydrocarbon, nitrogen, carbonDioxide, molarMass),
            checkLimits,
            new Lazy<Aga8GasTest>(() => new Aga8GasTest([.. components.Select(component => component.Name)], composition)));

        double FractionOf(string name) => composition.Average(i => components[i].Name == name ? 1 : 0);
    }

    /// <summary>Creates a gas from its heating value and relative density: method 1 of AGA 8.</summary>
    /// <param name="heatingValue">Gross heating value of the real gas in J/m³.</param>
    /// <param name="relativeDensity">Density divided by that of dry air.</param>
    /// <param name="carbonDioxide">Mole fraction of carbon dioxide.</param>
    /// <param name="reference">The conditions to which heating value and relative density refer.</param>
    /// <param name="checkLimits">Whether to refuse gases and states for which the equation is not meant.</param>
    /// <exception cref="OutOfRangeException">No natural gas has these properties.</exception>
    public static Aga8GrossModel FromHeatingValue(
        double heatingValue, double relativeDensity, double carbonDioxide, ReferenceConditions reference, bool checkLimits = true)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return new Aga8GrossModel(
            GrossGas.FromHeatingValue(heatingValue / JoulePerMegajoule, relativeDensity, carbonDioxide, reference), checkLimits);
    }

    /// <summary>
    /// Creates a gas from its relative density, nitrogen and carbon dioxide: method 2 of AGA 8. It is less accurate than method 1.
    /// </summary>
    /// <param name="relativeDensity">Density divided by that of dry air.</param>
    /// <param name="nitrogen">Mole fraction of nitrogen.</param>
    /// <param name="carbonDioxide">Mole fraction of carbon dioxide.</param>
    /// <param name="reference">The conditions to which the relative density refers.</param>
    /// <param name="checkLimits">Whether to refuse gases and states for which the equation is not meant.</param>
    /// <exception cref="OutOfRangeException">No natural gas has these properties.</exception>
    public static Aga8GrossModel FromNitrogen(
        double relativeDensity, double nitrogen, double carbonDioxide, ReferenceConditions reference, bool checkLimits = true)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return new Aga8GrossModel(
            GrossGas.FromNitrogen(relativeDensity, nitrogen, carbonDioxide, reference), checkLimits);
    }

    /// <summary>The gas in the units of the publication.</summary>
    internal GrossGas Gas { get; }

    /// <inheritdoc/>
    public override string Name => "Natural gas (AGA 8 GROSS)";

    /// <inheritdoc/>
    public override double MolarMass => Gas.MolarMass / GramPerKilogram;

    /// <summary>Mole fraction of nitrogen.</summary>
    public double Nitrogen => Gas.Nitrogen;

    /// <summary>Mole fraction of carbon dioxide.</summary>
    public double CarbonDioxide => Gas.CarbonDioxide;

    /// <summary>Density divided by that of dry air, both as real gases.</summary>
    /// <param name="reference">The conditions of the measurement.</param>
    public double RelativeDensityAt(ReferenceConditions reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return Gas.RelativeDensityAt(reference);
    }

    /// <summary>Gross heating value of the real gas in J/m³, as the publication relates it to the other quantities.</summary>
    /// <param name="reference">The conditions to which it refers.</param>
    public double HeatingValueAt(ReferenceConditions reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return Gas.VolumetricHeatingValueAt(reference) * JoulePerMegajoule;
    }

    /// <inheritdoc/>
    public override double Constant(Property property) => property switch
    {
        Property.MolarMass => MolarMass,
        Property.GasConstant => GrossTables.Published.GasConstant,
        Property.MinimumTemperature => GrossTables.Published.Range.MinimumTemperature,
        Property.MaximumTemperature => GrossTables.Published.Range.MaximumTemperature,
        Property.MaximumPressure => GrossTables.Published.Range.MaximumPressure,
        _ => throw new PropertyNotAvailableException($"The GROSS equation of AGA 8 does not provide {property}."),
    };

    /// <inheritdoc/>
    /// <remarks>Temperature must be given, together with pressure or density. As a phase, only a gas can be imposed.</remarks>
    public override Aga8GrossState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null)
    {
        if (imposedPhase is Phase.Liquid or Phase.SupercriticalLiquid or Phase.TwoPhase)
        {
            throw new OutOfRangeException(
                $"The equations of AGA 8 are only for gases, but the phase {imposedPhase} was imposed.");
        }

        Aga8GrossState state = (first, second) switch
        {
            (Property.Temperature, Property.Pressure) => AtPressure(firstValue, secondValue),
            (Property.Pressure, Property.Temperature) => AtPressure(secondValue, firstValue),
            (Property.Temperature, Property.MolarDensity) => AtDensity(firstValue, secondValue),
            (Property.MolarDensity, Property.Temperature) => AtDensity(secondValue, firstValue),
            (Property.Temperature, Property.MassDensity) => AtDensity(firstValue, secondValue / MolarMass),
            (Property.MassDensity, Property.Temperature) => AtDensity(secondValue, firstValue / MolarMass),
            _ => throw new UnsupportedInputException(
                $"The GROSS equation of AGA 8 needs temperature with pressure or density, not {first} and {second}."),
        };

        if (imposedPhase is null)
        {
            _gasTest?.Value.DensityOfGas(state.Temperature, state.Pressure);
        }

        return state;
    }

    private Aga8GrossState AtPressure(double temperature, double pressure)
    {
        ThrowIfOutOfRange(temperature, pressure);
        return new Aga8GrossState(this, GrossIsotherm.Of(Gas, temperature), pressure, null);
    }

    private Aga8GrossState AtDensity(double temperature, double density)
    {
        // Before the pressure is known, only the temperature can be checked.
        ThrowIfOutOfRange(temperature, 0);
        var isotherm = GrossIsotherm.Of(Gas, temperature);
        double pressure = isotherm.PressureAt(density);
        ThrowIfOutOfRange(temperature, pressure);
        return new Aga8GrossState(this, isotherm, pressure, density);
    }

    private void ThrowIfOutOfRange(double temperature, double pressure)
    {
        GrossRange range = GrossTables.Published.Range;
        bool isPossible = temperature is > 0 and < double.PositiveInfinity && pressure is >= 0 and < double.PositiveInfinity;
        bool isInRange = temperature >= range.MinimumTemperature && temperature <= range.MaximumTemperature
            && pressure <= range.MaximumPressure;
        if (!isPossible || (_checkLimits && !isInRange))
        {
            throw new OutOfRangeException(
                $"The GROSS equation is valid from {range.MinimumTemperature} K to {range.MaximumTemperature} K and up to "
                + $"{range.MaximumPressure} Pa, but the state has {temperature} K and {pressure} Pa.");
        }
    }

    private static void ThrowIfNotOfPipelineQuality(ImmutableArray<DetailComponent> components, Composition composition)
    {
        var fractions = components.Zip(composition).ToDictionary(pair => pair.First.Name, pair => pair.Second);
        string problems = string.Join(' ', Aga8Ranges.Published.ProblemsOf(Aga8Range.PipelineQuality, fractions));
        if (problems.Length > 0)
        {
            throw new OutOfRangeException($"The GROSS equation is only for natural gases of pipeline quality. {problems}");
        }
    }

    private static void ThrowIfUnusual(GrossGas gas)
    {
        GrossRange range = GrossTables.Published.Range;
        double heatingValue = gas.VolumetricHeatingValueAt(ReferenceConditions.Celsius25And0);
        double density = gas.RelativeDensityAt(ReferenceConditions.Celsius25And0);
        bool isUsual = heatingValue >= range.MinimumHeatingValue && heatingValue <= range.MaximumHeatingValue
            && density >= range.MinimumRelativeDensity && density <= range.MaximumRelativeDensity
            && gas.Nitrogen <= range.MaximumNitrogen && gas.CarbonDioxide <= range.MaximumCarbonDioxide;
        if (!isUsual)
        {
            throw new OutOfRangeException(
                $"The GROSS equation is meant for gases with {range.MinimumHeatingValue} to {range.MaximumHeatingValue} MJ/m³ at "
                + $"25/0 °C, a relative density of {range.MinimumRelativeDensity} to {range.MaximumRelativeDensity} and mole "
                + $"fractions of nitrogen and carbon dioxide up to {range.MaximumNitrogen} and {range.MaximumCarbonDioxide}. This "
                + $"gas has {heatingValue} MJ/m³, {density}, {gas.Nitrogen} and {gas.CarbonDioxide}.");
        }
    }
}
