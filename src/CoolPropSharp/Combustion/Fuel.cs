using System.Collections.Concurrent;
using System.Collections.Frozen;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Combustion;

/// <summary>
/// A pure substance that burns completely to carbon dioxide, water, sulfur dioxide and nitrogen, or that does not burn at all.
/// </summary>
/// <remarks>
/// The reaction is C_a H_b O_c N_d S_e + (a + b/4 - c/2 + e) O2 = a CO2 + b/2 H2O + d/2 N2 + e SO2, as in ISO 6976. For the products
/// themselves and for nitrogen and oxygen it changes nothing, except that water vapour condenses.
/// </remarks>
internal sealed class Fuel
{
    private static readonly FrozenSet<string> s_burningElements = FrozenSet.Create("C", "H", "O", "N", "S");
    private static readonly FrozenSet<string> s_nobleGases = FrozenSet.Create("He", "Ne", "Ar", "Kr", "Xe");
    private static readonly ConcurrentDictionary<string, Fuel> s_known = new();

    private static readonly Lazy<FrozenDictionary<string, double>> s_addedFormationEnthalpies = new(ReadFormationEnthalpies);

    private readonly ChemicalFormula? _formula;
    private readonly IdealGasEnthalpy? _enthalpy;

    /// <summary>A substance that does not burn.</summary>
    private Fuel()
    {
    }

    private Fuel(ChemicalFormula formula, IdealGasEnthalpy enthalpy)
    {
        _formula = formula;
        _enthalpy = enthalpy;
    }

    /// <summary>Finds a substance.</summary>
    /// <param name="name">A name in the library of fluids.</param>
    /// <exception cref="UnknownFluidException">There is no such fluid.</exception>
    /// <exception cref="PropertyNotAvailableException">Its heating value has no meaning or is not known.</exception>
    public static Fuel Find(string name) => s_known.GetOrAdd(name, Create);

    /// <summary>The heat that is released in J/mol, if all water becomes liquid.</summary>
    /// <param name="temperature">Temperature in K of the fuel, the oxygen and the products.</param>
    /// <param name="products">The products at this temperature.</param>
    public double GrossHeatingValue(double temperature, CombustionProducts products) =>
        HeatingValue(temperature, products, products.LiquidWater);

    /// <summary>The heat that is released in J/mol, if all water remains a gas.</summary>
    /// <inheritdoc cref="GrossHeatingValue" path="/param"/>
    public double NetHeatingValue(double temperature, CombustionProducts products) =>
        HeatingValue(temperature, products, products.WaterVapour);

    private double HeatingValue(double temperature, CombustionProducts products, double water)
    {
        if (_formula is null)
        {
            return 0;
        }

        (double carbon, double hydrogen, double sulfur) = (_formula["C"], _formula["H"], _formula["S"]);
        double oxygen = carbon + hydrogen / 4 - _formula["O"] / 2.0 + sulfur;
        return _enthalpy!.At(temperature) + oxygen * products.Oxygen
            - carbon * products.CarbonDioxide - hydrogen / 2 * water - sulfur * products.SulfurDioxide
            - _formula["N"] / 2.0 * products.Nitrogen;
    }

    private static Fuel Create(string name)
    {
        FluidData fluid = FluidLibrary.Shipped.Find(name);
        name = fluid.Identity.Name;
        if (name == "Air")
        {
            return new Fuel();
        }

        ChemicalFormula formula = ChemicalFormula.Parse(fluid.Identity.Formula)
            ?? throw new PropertyNotAvailableException($"{name} has no heating value here, because its formula is not known.");
        if (formula.Elements.All(s_nobleGases.Contains))
        {
            return new Fuel();
        }

        if (formula.Elements.FirstOrDefault(element => !s_burningElements.Contains(element)) is { } other)
        {
            throw new PropertyNotAvailableException(
                $"{name} ({formula}) has no heating value here. There is no agreed product for the element {other}: the standards "
                + $"for heating values consider only C, H, O, N and S.");
        }

        double formationEnthalpy = fluid.FormationEnthalpy?.Value
            ?? (s_addedFormationEnthalpies.Value.TryGetValue(name, out double added) ? added : null as double?)
            ?? throw new PropertyNotAvailableException(
                $"{name} has no heating value here, because its enthalpy of formation is not known.");
        return new Fuel(formula, new IdealGasEnthalpy(fluid, formationEnthalpy));
    }

    private static FrozenDictionary<string, double> ReadFormationEnthalpies()
    {
        const string File = "combustion/formation_enthalpies.json";
        return DataNode.ParseAll(DataArchive.ReadText(File), File).Single().Children("enthalpies")
            .ToFrozenDictionary(node => node.Text("fluid"), node => node.Number("value"));
    }
}
