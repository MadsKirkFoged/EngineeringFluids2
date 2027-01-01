using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Mixtures.Aga8;

/// <summary>For which gases and conditions the DETAIL equation is accurate. Read from <c>data/aga8/ranges.json</c>.</summary>
internal sealed class Aga8Ranges
{
    private const double PascalPerMegapascal = 1e6;

    /// <summary>
    /// In Pa. Searches start here. The equation has no lower limit, and an even thinner gas is an ideal one.
    /// </summary>
    private const double LowestPressure = 1;

    private static readonly Lazy<Aga8Ranges> s_published = new(() => new Aga8Ranges());

    private readonly ImmutableArray<(double Percent, Conditions Conditions)> _uncertainties;
    private readonly ImmutableDictionary<Aga8Range, DataNode> _ranges;

    private Aga8Ranges()
    {
        DataNode file = DataNode.ParseAll(DataArchive.ReadText("aga8/ranges.json"), "aga8/ranges.json").Single();
        _uncertainties = [.. file.Children("uncertainties").Select(
            node => (node.Number("percent"), Conditions.Read(node)))];
        _ranges = file.Children("ranges").ToImmutableDictionary(node => Enum.Parse<Aga8Range>(node.Text("name")));
        Conditions widest = _uncertainties[^1].Conditions;
        Limits = new MixtureLimits(
            widest.MinimumTemperature,
            widest.MaximumTemperature,
            LowestPressure,
            widest.MaximumPressure,
            IsTemperatureEnforced: true);
    }

    public static Aga8Ranges Published => s_published.Value;

    /// <summary>The range outside of which no uncertainty is known.</summary>
    public MixtureLimits Limits { get; }

    /// <summary>
    /// The relative uncertainty of the density of a gas in the normal range of compositions, or null outside of the whole range.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public double? UncertaintyAt(double temperature, double pressure)
    {
        foreach ((double percent, Conditions conditions) in _uncertainties)
        {
            if (conditions.Contains(temperature, pressure))
            {
                return percent / 100;
            }
        }

        return null;
    }

    /// <summary>Says in one sentence each what lies outside of a range. The list is empty inside of it.</summary>
    /// <param name="range">The range.</param>
    /// <param name="fractions">The mole fraction of each component.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public IEnumerable<string> ProblemsOf(
        Aga8Range range, IReadOnlyDictionary<string, double> fractions, double temperature, double pressure)
    {
        DataNode node = _ranges[range];
        var conditions = Conditions.Read(node);
        if (!conditions.Contains(temperature, pressure))
        {
            yield return InvariantText.Of(
                $"The state at {temperature} K and {pressure} Pa is not between {conditions.MinimumTemperature} K and "
                + $"{conditions.MaximumTemperature} K at up to {conditions.MaximumPressure} Pa.");
        }

        foreach (string problem in ProblemsOf(range, fractions))
        {
            yield return problem;
        }
    }

    /// <summary>Says in one sentence each which mole fractions lie outside of a range.</summary>
    /// <param name="range">The range.</param>
    /// <param name="fractions">The mole fraction of each component.</param>
    public IEnumerable<string> ProblemsOf(Aga8Range range, IReadOnlyDictionary<string, double> fractions)
    {
        DataNode node = _ranges[range];
        foreach (DataNode limit in node.Children("limits"))
        {
            ImmutableArray<string> names = limit.Texts("components");
            double percent = PercentOf(names);
            double lowest = limit.OptionalNumber("minimum") ?? 0;
            if (IsOutside(percent, lowest, limit.Number("maximum")))
            {
                yield return InvariantText.Of(
                    $"There is {percent:G6} mol % of {string.Join(" + ", names)}, but the range is {lowest} to "
                    + $"{limit.Number("maximum")} mol %.");
            }
        }

        foreach (DataNode limit in node.Children("carbondioxide_limits"))
        {
            double percent = PercentOf(["carbondioxide"]);
            string other = limit.Text("component");
            if (PercentOf([other]) > limit.Number("above") && IsOutside(percent, 0, limit.Number("maximum")))
            {
                yield return InvariantText.Of(
                    $"There is {percent:G6} mol % of carbondioxide, but with more than {limit.Number("above")} mol % of {other} "
                    + $"the range is 0 to {limit.Number("maximum")} mol %.");
            }
        }

        double PercentOf(ImmutableArray<string> names) => 100 * names.Sum(name => fractions.GetValueOrDefault(name));
    }

    /// <summary>A limit still holds if only the last digits of a sum of fractions exceed it.</summary>
    private static bool IsOutside(double percent, double minimum, double maximum)
    {
        const double Rounding = 1e-9;
        return percent < minimum - Rounding || percent > maximum + Rounding;
    }

    private readonly record struct Conditions(
        double MinimumTemperature, double MaximumTemperature, double MaximumPressure)
    {
        public static Conditions Read(DataNode node) => new(
            node.Number("minimum_temperature"),
            node.Number("maximum_temperature"),
            node.Number("maximum_pressure") * PascalPerMegapascal);

        public bool Contains(double temperature, double pressure) =>
            temperature >= MinimumTemperature && temperature <= MaximumTemperature && pressure <= MaximumPressure;
    }
}
