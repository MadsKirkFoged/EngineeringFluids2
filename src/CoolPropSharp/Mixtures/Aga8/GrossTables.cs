using System.Collections.Frozen;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Mixtures.Aga8;

/// <summary>
/// The published numbers of the GROSS equation, with the units of the publication: L, mol, K and kJ. They are read from
/// <c>data/aga8/gross.json</c>.
/// </summary>
internal sealed class GrossTables
{
    private static readonly Lazy<GrossTables> s_published = new(() => new GrossTables());

    private readonly FrozenDictionary<string, double> _heatingValues;

    private GrossTables()
    {
        DataNode file = DataNode.ParseAll(DataArchive.ReadText("aga8/gross.json"), "aga8/gross.json").Single();
        GasConstant = file.Number("gas_constant");
        HydrocarbonSecond = GrossSurface.Read(file, "hydrocarbon_second");
        HydrocarbonThird = GrossSurface.Read(file, "hydrocarbon_third");
        NitrogenSecond = GrossParabola.Read(file, "nitrogen_second");
        NitrogenCarbonDioxideSecond = GrossParabola.Read(file, "nitrogen_carbondioxide_second");
        CarbonDioxideSecond = GrossParabola.Read(file, "carbondioxide_second");
        NitrogenThird = GrossParabola.Read(file, "nitrogen_third");
        NitrogenNitrogenCarbonDioxideThird = GrossParabola.Read(file, "nitrogen_nitrogen_carbondioxide_third");
        NitrogenCarbonDioxideCarbonDioxideThird = GrossParabola.Read(file, "nitrogen_carbondioxide_carbondioxide_third");
        CarbonDioxideThird = GrossParabola.Read(file, "carbondioxide_third");

        DataNode ratios = file.Child("reference_ratios");
        MolarMassOffset = ratios.Number("molar_mass_offset");
        MolarMassPerHeatingValue = ratios.Number("molar_mass_per_heating_value");
        HeatingValuePerTemperature = ratios.Number("heating_value_per_temperature");
        MolarMassOfAir = ratios.Number("molar_mass_of_air");
        AirSecond = GrossParabola.Read(ratios, "air_second");
        MolarMassOfNitrogen = ratios.Number("molar_mass_of_nitrogen");
        MolarMassOfCarbonDioxide = ratios.Number("molar_mass_of_carbondioxide");

        Range = GrossRange.Read(file.Child("range"));
        _heatingValues = file.Children("heating_values").ToFrozenDictionary(node => node.Text("name"), node => node.Number("value"));
    }

    public static GrossTables Published => s_published.Value;

    /// <summary>R in J/(mol·K).</summary>
    public double GasConstant { get; }

    // ---- Virial coefficients in L/mol and L²/mol², as functions of the temperature in K. ----

    public GrossSurface HydrocarbonSecond { get; }

    public GrossSurface HydrocarbonThird { get; }

    public GrossParabola NitrogenSecond { get; }

    public GrossParabola NitrogenCarbonDioxideSecond { get; }

    public GrossParabola CarbonDioxideSecond { get; }

    public GrossParabola NitrogenThird { get; }

    public GrossParabola NitrogenNitrogenCarbonDioxideThird { get; }

    public GrossParabola NitrogenCarbonDioxideCarbonDioxideThird { get; }

    public GrossParabola CarbonDioxideThird { get; }

    public GrossParabola AirSecond { get; }

    // ---- What connects the measured quantities with the composition. ----

    /// <summary>The molar mass in g/mol that belongs to a hydrocarbon without a heating value. It is negative.</summary>
    public double MolarMassOffset { get; }

    /// <summary>In (g/mol)/(kJ/mol).</summary>
    public double MolarMassPerHeatingValue { get; }

    /// <summary>The relative decrease of a heating value with the temperature of the combustion, in 1/K.</summary>
    public double HeatingValuePerTemperature { get; }

    /// <summary>In g/mol.</summary>
    public double MolarMassOfAir { get; }

    /// <summary>In g/mol.</summary>
    public double MolarMassOfNitrogen { get; }

    /// <summary>In g/mol.</summary>
    public double MolarMassOfCarbonDioxide { get; }

    public GrossRange Range { get; }

    /// <summary>The gross heating value of a component of AGA 8 as an ideal gas at 25 °C, in kJ/mol.</summary>
    /// <param name="component">A name of <see cref="Aga8Tables.Names"/>.</param>
    public double HeatingValueOf(string component) => _heatingValues[component];
}

/// <summary>a + b·T + c·T².</summary>
internal readonly record struct GrossParabola(double A, double B, double C)
{
    public double At(double temperature) => A + (B + C * temperature) * temperature;

    public static GrossParabola Read(DataNode node, string name) => FromNumbers(node.Numbers(name));

    public static GrossParabola FromNumbers(IReadOnlyList<double> numbers) => new(numbers[0], numbers[1], numbers[2]);
}

/// <summary>A virial coefficient of the equivalent hydrocarbon: a parabola in the heating value, made of parabolas in T.</summary>
internal readonly record struct GrossSurface(GrossParabola Constant, GrossParabola Linear, GrossParabola Quadratic)
{
    /// <param name="temperature">In K.</param>
    /// <param name="heatingValue">In kJ/mol.</param>
    public double At(double temperature, double heatingValue) =>
        Constant.At(temperature)
        + (Linear.At(temperature) + Quadratic.At(temperature) * heatingValue) * heatingValue;

    public static GrossSurface Read(DataNode node, string name)
    {
        var rows = node.Table(name);
        return new GrossSurface(
            GrossParabola.FromNumbers(rows[0]), GrossParabola.FromNumbers(rows[1]), GrossParabola.FromNumbers(rows[2]));
    }
}

/// <summary>For which gases and conditions the GROSS equation is meant.</summary>
/// <param name="MinimumTemperature">In K.</param>
/// <param name="MaximumTemperature">In K.</param>
/// <param name="MaximumPressure">In Pa.</param>
/// <param name="MinimumHeatingValue">Of the real gas at 25/0 °C, in MJ/m³.</param>
/// <param name="MaximumHeatingValue">Of the real gas at 25/0 °C, in MJ/m³.</param>
/// <param name="MinimumRelativeDensity">At 0 °C.</param>
/// <param name="MaximumRelativeDensity">At 0 °C.</param>
/// <param name="MaximumNitrogen">As a mole fraction.</param>
/// <param name="MaximumCarbonDioxide">As a mole fraction.</param>
internal sealed record GrossRange(
    double MinimumTemperature,
    double MaximumTemperature,
    double MaximumPressure,
    double MinimumHeatingValue,
    double MaximumHeatingValue,
    double MinimumRelativeDensity,
    double MaximumRelativeDensity,
    double MaximumNitrogen,
    double MaximumCarbonDioxide)
{
    public static GrossRange Read(DataNode node) => new(
        node.Number("minimum_temperature"),
        node.Number("maximum_temperature"),
        node.Number("maximum_pressure") * 1e6,
        node.Number("minimum_heating_value"),
        node.Number("maximum_heating_value"),
        node.Number("minimum_relative_density"),
        node.Number("maximum_relative_density"),
        node.Number("maximum_nitrogen") / 100,
        node.Number("maximum_carbondioxide") / 100);
}
