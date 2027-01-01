using System.Collections.Immutable;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// Divides the range of a fluid into regions whose coordinates are temperature and density.
/// </summary>
/// <remarks>
/// The density has no natural limits, so two curves of nearly constant pressure bound the regions: the lowest pressure
/// of the tables, and the highest one at which the model gives a state.
/// </remarks>
internal sealed class DensityRegions
{
    /// <summary>Where the regions meet, as multiples of the critical temperature.</summary>
    private const double StartOfNearCritical = 0.99;
    private const double EndOfNearCritical = 1.01;

    /// <summary>Relative distance from the critical temperature at which saturated states are still reliable.</summary>
    private const double GapAtCriticalTemperature = 1e-6;

    /// <summary>The regions start at this multiple of the triple-point temperature.</summary>
    private const double AboveTripleTemperature = 1.001;

    /// <summary>
    /// The lowest pressure is this part of the vapour pressure at the lowest temperature, so that there is a vapour at
    /// every temperature.
    /// </summary>
    /// <remarks>
    /// The original takes 1.01, which gives the density of the liquid at the lowest temperature. The border then swings
    /// between negative and far too high densities, and next to the triple point there are no tables for the vapour:
    /// see 05-S-3 in docs/DIFFERENCES.md.
    /// </remarks>
    private const double PartOfLowestVapourPressure = 0.99;

    private readonly HelmholtzSource _source;
    private readonly HighestDensity _highestDensity;
    private readonly double _lowestTemperature;
    private readonly double _lowestPressure;

    public DensityRegions(HelmholtzSource source)
    {
        _source = source;
        _highestDensity = new HighestDensity(source);
        _lowestTemperature = AboveTripleTemperature * source.TripleTemperature;
        FluidState vapour = source.Model.StateAt(Property.Temperature, _lowestTemperature, Property.MassQuality, 1);
        _lowestPressure = PartOfLowestVapourPressure * vapour.Pressure;
    }

    /// <summary>All regions, in the order in which they are searched.</summary>
    public ImmutableArray<Region> All()
    {
        double critical = _source.CriticalTemperature;
        double startOfNear = StartOfNearCritical * critical;
        double endOfSaturation = (1 - GapAtCriticalTemperature) * critical;
        double endOfNear = EndOfNearCritical * critical;

        AxisScale subcritical = AxisScale.Linear(_lowestTemperature, startOfNear);
        AxisScale nearBelow = AxisScale.DenseAtUpperEnd(startOfNear, endOfSaturation);
        AxisScale nearAbove = AxisScale.DenseAtLowerEnd(endOfSaturation, endOfNear);

        return
        [
            .. LiquidRegions(subcritical),
            new Region(
                "vapour", subcritical, LowestDensity(subcritical), SaturatedVapour(subcritical), isLogarithmic: true),
            .. SupercriticalRegions(endOfNear, _source.HighestTemperature),
            new Region(
                "liquid near the critical temperature", nearBelow,
                SaturatedLiquid(nearBelow), HighestLiquid(nearBelow), isLogarithmic: true),
            new Region(
                "vapour near the critical temperature", nearBelow,
                LowestDensity(nearBelow), SaturatedVapour(nearBelow), isLogarithmic: true),
            new Region(
                "just above the critical temperature", nearAbove,
                LowestDensity(nearAbove), HighestSupercritical(nearAbove), isLogarithmic: true),
        ];
    }

    /// <summary>
    /// The saturated liquid of some fluids, such as water, is densest at a certain temperature. A border is monotonic
    /// in each region when the liquid is divided there.
    /// </summary>
    private IEnumerable<Region> LiquidRegions(AxisScale range)
    {
        double[] limits = [range.Lower, .. TemperaturesOfExtremeDensity(range), range.Upper];
        for (int i = 1; i < limits.Length; i++)
        {
            AxisScale part = AxisScale.Linear(limits[i - 1], limits[i]);
            yield return new Region("liquid", part, SaturatedLiquid(part), HighestLiquid(part));
        }
    }

    /// <summary>
    /// The equations of some fluids end so close to the critical temperature that there is no such region.
    /// </summary>
    private IEnumerable<Region> SupercriticalRegions(double coldest, double hottest)
    {
        if (coldest < hottest)
        {
            AxisScale range = AxisScale.Logarithmic(coldest, hottest);
            yield return new Region(
                "supercritical", range, LowestDensity(range), HighestSupercritical(range), isLogarithmic: true);
        }
    }

    // ---- Borders. ----

    private BorderCurve SaturatedLiquid(AxisScale range) =>
        Saturated(range, temperature => SaturatedAt(temperature).Liquid.Density);

    private BorderCurve SaturatedVapour(AxisScale range) =>
        Saturated(range, temperature => SaturatedAt(temperature).Vapour.Density);

    private BorderCurve Saturated(AxisScale range, Func<double, double> density) =>
        _source.IsSaturationSmoothOn(range, _source.CriticalTemperature)
            ? new BorderCurve(density)
            : SplineThrough(range, density);

    private BorderCurve LowestDensity(AxisScale range) => SplineThrough(
        range,
        temperature => _source.Model
            .StateAt(Property.Temperature, temperature, Property.Pressure, _lowestPressure).MassDensity);

    private BorderCurve HighestLiquid(AxisScale range) => SplineThrough(range, _highestDensity.OfLiquidAt);

    private BorderCurve HighestSupercritical(AxisScale range) =>
        SplineThrough(range, _highestDensity.OfSupercriticalAt);

    private static BorderCurve SplineThrough(AxisScale range, Func<double, double> function) =>
        BorderSpline.Through(AxisScale.Linear(range.Lower, range.Upper), function);

    private SaturatedPair SaturatedAt(double temperature) =>
        _source.Saturation.AtTemperature(temperature) ?? throw new SolutionNotFoundException(
            $"The tables of {_source.Model.Name} need the saturated state at {temperature} K, which cannot be "
            + $"calculated.");

    // ---- The densest saturated liquid. ----

    private List<double> TemperaturesOfExtremeDensity(AxisScale range)
    {
        // The width in K over which a slope is measured. It is wide enough for the rounding errors of the densities.
        const double Width = 0.1;
        double Slope(double temperature) =>
            SaturatedAt(temperature + Width / 2).Liquid.Density - SaturatedAt(temperature - Width / 2).Liquid.Density;

        double[] temperatures = BorderSpline.Knots(AxisScale.Linear(range.Lower + Width / 2, range.Upper - Width / 2));
        double[] slopes = Array.ConvertAll(temperatures, Slope);
        var extrema = new List<double>();
        for (int i = 1; i < temperatures.Length; i++)
        {
            if (slopes[i - 1] * slopes[i] < 0)
            {
                extrema.Add(BracketedRoot.Toms748(Slope, temperatures[i - 1], temperatures[i])
                    .Require("the temperature of the densest saturated liquid"));
            }
        }

        return extrema;
    }
}
