using CoolPropSharp.Combustion;
using CoolPropSharp.Data;
using CoolPropSharp.Mixtures.Gerg;

namespace CoolPropSharp;

/// <summary>Heating values, Wobbe index and relative density of a fuel gas, as in the standard ISO 6976.</summary>
/// <remarks>
/// <para>
/// The heating value is the heat that is released when the gas burns completely with oxygen at constant pressure, and the products
/// are cooled to the temperature at which gas and oxygen came. It is called gross (also higher or superior) if the water becomes
/// liquid, and net (lower, inferior) if it remains a gas. The products are carbon dioxide, water, sulfur dioxide and nitrogen.
/// Halogens, silicon and deuterium have no agreed products, so fluids that contain them are refused.
/// </para>
/// <para>
/// The enthalpies of formation are newer than those of ISO 6976, most of them from the Active Thermochemical Tables, and heat
/// capacities and densities come from the equations of state. So the results are not the exact numbers of the standard: heating
/// values of natural gases per mole differ by less than 0.01 %, those of single fluids by up to 0.1 %, of carbonyl sulfide by 0.4 %.
/// </para>
/// <code>
/// FluidModel gas = CoolProp.LoadModel("GERG2008::Methane[0.95]&amp;Ethane[0.05]");
/// double heatPerCubicMetre = GasQuality.Of(gas, ReferenceConditions.Celsius25And0).RealGas.GrossHeatingValue;
/// </code>
/// </remarks>
public sealed class GasQuality
{
    // Liquid water exists at atmospheric pressure between these temperatures.
    private const double LowestCombustionTemperature = 273.15;
    private const double HighestCombustionTemperature = 373.12;

    private readonly Lazy<VolumetricGasQuality> _realGas;

    private GasQuality(FluidModel gas, ReferenceConditions reference, double gross, double net)
    {
        Gas = gas;
        Reference = reference;
        MolarGrossHeatingValue = gross;
        MolarNetHeatingValue = net;
        IdealGas = VolumetricGasQuality.OfIdealGas(this);
        _realGas = new Lazy<VolumetricGasQuality>(() => VolumetricGasQuality.OfRealGas(this));
    }

    /// <summary>Calculates the heating values of a gas.</summary>
    /// <param name="gas">
    /// A pure fluid or a mixture. Its components must be in the general library of fluids. The volumes are calculated with this
    /// model.
    /// </param>
    /// <param name="reference">The conditions of the combustion and of the volume.</param>
    /// <exception cref="PropertyNotAvailableException">
    /// The heating value of a component has no meaning or is not known, or the model does not say what the gas consists of.
    /// </exception>
    /// <exception cref="OutOfRangeException">The combustion is not between 0 °C and 100 °C.</exception>
    public static GasQuality Of(FluidModel gas, ReferenceConditions reference)
    {
        ArgumentNullException.ThrowIfNull(gas);
        ArgumentNullException.ThrowIfNull(reference);
        double temperature = reference.CombustionTemperature;
        if (temperature is not (>= LowestCombustionTemperature and <= HighestCombustionTemperature))
        {
            throw new OutOfRangeException(
                $"Heating values are defined between {LowestCombustionTemperature} K and {HighestCombustionTemperature} K, where "
                + $"water can be liquid, but the combustion is at {temperature} K.");
        }

        var products = CombustionProducts.At(temperature);
        double gross = 0;
        double net = 0;
        foreach ((string name, double fraction) in PartsOf(gas))
        {
            var fuel = Fuel.Find(name);
            gross += fraction * fuel.GrossHeatingValue(temperature, products);
            net += fraction * fuel.NetHeatingValue(temperature, products);
        }

        return new GasQuality(gas, reference, gross, net);
    }

    /// <summary>The gas.</summary>
    public FluidModel Gas { get; }

    /// <summary>The conditions of the combustion and of the volume.</summary>
    public ReferenceConditions Reference { get; }

    /// <summary>Gross heating value of the ideal gas in J/mol. That of the real gas differs by about 0.01 % or less.</summary>
    public double MolarGrossHeatingValue { get; }

    /// <summary>Net heating value of the ideal gas in J/mol.</summary>
    public double MolarNetHeatingValue { get; }

    /// <summary>Gross heating value of the ideal gas in J/kg.</summary>
    public double MassGrossHeatingValue => MolarGrossHeatingValue / Gas.MolarMass;

    /// <summary>Net heating value of the ideal gas in J/kg.</summary>
    public double MassNetHeatingValue => MolarNetHeatingValue / Gas.MolarMass;

    /// <summary>What depends on the volume, if gas and air are ideal gases.</summary>
    public VolumetricGasQuality IdealGas { get; }

    /// <summary>What depends on the volume, with the densities of the real gas and of real air.</summary>
    /// <exception cref="OutOfRangeException">The gas is partly or completely liquid at the conditions of the volume.</exception>
    public VolumetricGasQuality RealGas => _realGas.Value;

    private static IEnumerable<(string Name, double Fraction)> PartsOf(FluidModel gas) => gas switch
    {
        MixtureModel mixture => Enumerable.Range(0, mixture.Components.Count)
            .Where(i => mixture.Composition[i] > 0)
            .Select(i => (NameInLibrary(NameOf(mixture, i)), mixture.Composition[i])),
        Aga8GrossModel => throw new PropertyNotAvailableException(
            $"The model does not know what the gas consists of. {nameof(Aga8GrossModel)}."
            + $"{nameof(Aga8GrossModel.HeatingValueAt)} gives its heating value."),
        PureFluidModel fluid => [(NameInLibrary(NameWithoutEquation(fluid.Data)), 1)],
        _ => [(NameInLibrary(gas.Name), 1)],
    };

    private static string NameOf(MixtureModel mixture, int component) => mixture is MultiFluidModel multiFluid
        ? NameWithoutEquation(multiFluid.DataOf(component))
        : mixture.Components[component];

    /// <summary>"Methane" for a fluid such as "Methane-SRK", which differs only by its equation of state.</summary>
    private static string NameWithoutEquation(FluidData fluid) => (fluid.BeforeReplacement ?? fluid).Identity.Name;

    /// <summary>The tables of GERG and AGA 8 have some names that the general library does not know.</summary>
    private static string NameInLibrary(string name)
    {
        if (FluidLibrary.Shipped.Contains(name))
        {
            return name;
        }

        GergTables gerg = GergTables.Of(GergEdition.Gerg2008);
        return gerg.Names.Contains(name)
            ? gerg.Find(name).Identity.CasNumber
            : throw new PropertyNotAvailableException(
                $"'{name}' is not in the library of fluids, so its heating value is not known.");
    }
}
