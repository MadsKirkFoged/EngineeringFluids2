using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;
using CoolPropSharp.Saturation;

namespace CoolPropSharp.PureFluids.Equilibrium;

/// <summary>
/// Saturation of a blend that is treated as one fluid, such as air or R410A.
/// </summary>
/// <remarks>
/// <para>
/// The equation of state of such a fluid does not know the compositions of liquid and vapour, so equal Gibbs energies
/// do not describe the equilibrium. Bubble and dew pressure are therefore part of the model, as fitted curves.
/// </para>
/// <para>
/// Both curves end at the same temperature and nearly the same pressure. The bubble pressures of air, R404A and R407C
/// pass a maximum shortly before. Up to it there are boiling liquids, but no vapour that could be in equilibrium with
/// them, so the end of the dew curve stands in for it.
/// </para>
/// </remarks>
/// <param name="equation">The equation of state.</param>
/// <param name="limits">Critical point and range of the fluid.</param>
/// <param name="ancillaries">The fitted curves.</param>
/// <param name="densities">Finds the density for a temperature and pressure.</param>
/// <param name="criticalMargin">In K. A temperature this close to the critical one counts as critical.</param>
/// <param name="checksLimits">Whether the curves end at the lowest temperature of the equation of state.</param>
internal sealed class BlendSaturation(
    EquationOfState equation,
    FluidLimits limits,
    SaturationAncillaries ancillaries,
    DensitySolver densities,
    double criticalMargin,
    bool checksLimits)
    : SaturationCurve(equation, limits)
{
    /// <summary>
    /// Part of the highest pressure up to which liquid and vapour are certainly different. At the end of the curves
    /// they are the same, so no quality could be calculated.
    /// </summary>
    private const double JustBelowEnd = 1 - 1e-9;

    /// <summary>
    /// Error of the quality of a saturated liquid. The temperatures of liquid and vapour are almost the same close to the critical
    /// point, so rounding counts most there. With SES36, 3e-11 was seen.
    /// </summary>
    private const double RoundingOfQuality = 1e-9;

    /// <summary>
    /// If the liquid is not at least this many times as dense as the vapour, the two count as the same. Where the equations of R410A,
    /// R507A and SES36 have only one density left, the slightly different temperatures or pressures of the two still leave a
    /// difference of up to 1.7 %. Where they have two, it is at least 10 %.
    /// </summary>
    private const double SmallestDensityRatio = 1.04;

    /// <summary>In Pa. The dew pressure at the lowest temperature is lower than the bubble pressure there.</summary>
    private readonly double _lowestPressure = Math.Min(
        limits.TriplePressure, ancillaries.DewPressure.At(limits.TripleTemperature - AllowedExtrapolation));

    /// <summary>Where the bubble pressure is highest.</summary>
    private readonly CurvePoint _bubbleMaximum = FindMaximum(ancillaries.BubblePressure);

    /// <summary>
    /// A boiling liquid and a dew are searched along their own temperatures. For a mixture the position is the
    /// logarithm of the pressure, because liquid and vapour have different temperatures.
    /// </summary>
    protected override SearchPath PathFor(double quality) => quality switch
    {
        0 => new(Limits.LowestBoilingTemperature, ancillaries.BubblePressure.EndOfCurve, AtBubbleTemperature),
        1 => new(Limits.LowestBoilingTemperature, ancillaries.DewPressure.EndOfCurve, AtDewTemperature),
        _ => new(
            Math.Log(_lowestPressure),
            Math.Log(Limits.HighestSaturationPressure),
            position => AtPressure(
                Math.Clamp(Math.Exp(position), _lowestPressure, Limits.HighestSaturationPressure))),
    };

    /// <inheritdoc/>
    public override SaturatedPhases AtPressure(double pressure)
    {
        if (!(pressure >= _lowestPressure && pressure <= Limits.HighestSaturationPressure))
        {
            throw new OutOfRangeException(
                $"There is no saturated state at {pressure} Pa. The saturation curve extends from "
                + $"{_lowestPressure} Pa to {Limits.HighestSaturationPressure} Pa.");
        }

        return new SaturatedPhases(
            LiquidAt(TemperatureOn(ancillaries.BubblePressure, pressure), pressure),
            VapourAt(TemperatureOn(ancillaries.DewPressure, pressure), pressure));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Between its end and its maximum the bubble curve passes every pressure twice. Like the original, this returns
    /// the liquid with the higher temperature, unless the maximum lies beyond the range of the fit as for SES36.
    /// </remarks>
    public override SaturatedPhases AtBubblePressure(double pressure)
    {
        if (!(pressure > Limits.HighestSaturationPressure && pressure <= _bubbleMaximum.Y))
        {
            return AtPressure(pressure);
        }

        AncillaryCurve bubble = ancillaries.BubblePressure;
        if (_bubbleMaximum.X > bubble.HighestTemperature)
        {
            return OnRisingPart(pressure);
        }

        double temperature = BracketedRoot
            .Brent(t => bubble.At(t) - pressure, _bubbleMaximum.X, bubble.EndOfCurve)
            .Require($"the temperature at which the blend starts to boil at {pressure} Pa");
        return new SaturatedPhases(
            LiquidAt(temperature, pressure), VapourAt(ancillaries.DewPressure.EndOfCurve, pressure));
    }

    /// <inheritdoc/>
    public override SaturatedPhases AtTemperature(double temperature)
    {
        if (IsCritical(temperature))
        {
            return CriticalPointAt(temperature);
        }

        ThrowIfOutside(temperature);
        EquationAtTemperature isotherm = Equation.AtTemperature(temperature);
        return new SaturatedPhases(
            LiquidAt(isotherm, ancillaries.BubblePressure.At(temperature)),
            VapourAt(isotherm, ancillaries.DewPressure.At(temperature)));
    }

    /// <inheritdoc/>
    public override (double Bubble, double Dew) PressuresAt(double temperature)
    {
        if (IsCritical(temperature))
        {
            return base.PressuresAt(temperature);
        }

        ThrowIfOutside(temperature);
        return (ancillaries.BubblePressure.At(temperature), ancillaries.DewPressure.At(temperature));
    }

    /// <inheritdoc/>
    public override SaturatedPhases AtBubbleTemperature(double temperature)
    {
        if (IsCritical(temperature))
        {
            return CriticalPointAt(temperature);
        }

        ThrowIfOutside(temperature);
        double pressure = ancillaries.BubblePressure.At(temperature);
        return new SaturatedPhases(
            LiquidAt(temperature, pressure),
            VapourAt(TemperatureAtOrBelowEnd(ancillaries.DewPressure, pressure), pressure));
    }

    /// <inheritdoc/>
    public override SaturatedPhases AtDewTemperature(double temperature)
    {
        if (IsCritical(temperature))
        {
            return CriticalPointAt(temperature);
        }

        ThrowIfOutside(temperature);
        double pressure = ancillaries.DewPressure.At(temperature);
        return new SaturatedPhases(
            LiquidAt(TemperatureAtOrBelowEnd(ancillaries.BubblePressure, pressure), pressure),
            VapourAt(temperature, pressure));
    }

    /// <summary>
    /// Where one curve does not reach a pressure of the other, its end stands in for the missing phase.
    /// </summary>
    private double TemperatureAtOrBelowEnd(AncillaryCurve curve, double pressure) =>
        pressure > Limits.HighestSaturationPressure ? curve.EndOfCurve : TemperatureOn(curve, pressure);

    private static double TemperatureOn(AncillaryCurve curve, double pressure) =>
        curve.QuickTemperatureAt(pressure) ?? curve.TemperatureAt(pressure);

    /// <inheritdoc/>
    /// <remarks>
    /// Only for R407C and SES36, as in the original. The other blends follow their curves up to the end, and do not have the critical
    /// density there: see 03-17.7h in docs/DIFFERENCES.md.
    /// </remarks>
    public override bool IsCritical(double temperature) =>
        Limits.BoilsUpToCriticalPoint && Math.Abs(temperature - Limits.HighestSaturationTemperature) <= criticalMargin;

    /// <summary>
    /// The pressure is between dew and bubble pressure. It determines the temperatures of both phases, and the quality
    /// follows from where the given temperature lies between them. The pressure is right when the second property leads
    /// to the same quality.
    /// </summary>
    public override FlashResult? TwoPhaseAtTemperature(double temperature, Func<SaturatedPhases, double> qualityIn)
    {
        static double QualityAtTemperature(SaturatedPhases phases, double temperature) =>
            (temperature - phases.Liquid.Temperature) / (phases.Vapour.Temperature - phases.Liquid.Temperature);

        double Difference(double pressure)
        {
            SaturatedPhases phases = OnRisingPart(pressure);
            return QualityAtTemperature(phases, temperature) - qualityIn(phases);
        }

        // Close to the critical point the bubble curve goes higher than the dew curve.
        double highest = JustBelowEnd * Limits.HighestSaturationPressure;
        double dewPressure = Math.Min(ancillaries.DewPressure.At(temperature), highest);
        double bubblePressure = temperature < _bubbleMaximum.X
            ? Math.Min(ancillaries.BubblePressure.At(temperature), _bubbleMaximum.Y)
            : highest;
        if (dewPressure >= bubblePressure)
        {
            // An azeotropic blend, such as SES36, boils at a constant temperature like a pure fluid. So does every
            // blend at the end of its curves, where liquid and vapour have the same temperature.
            return base.TwoPhaseAtTemperature(temperature, qualityIn);
        }

        if (Difference(bubblePressure) >= -RoundingOfQuality)
        {
            return BoilingLiquidAt(temperature, qualityIn);
        }

        // Where even the dew pressure is too high, it is a saturated vapour, apart from rounding.
        double solution = Difference(dewPressure) <= 0
            ? dewPressure
            : BracketedRoot.Toms748(Difference, dewPressure, bubblePressure)
                .Require($"the pressure of the boiling blend at {temperature} K");
        SaturatedPhases phasesAtSolution = OnRisingPart(solution);
        FlashResult result = FlashResult.TwoPhase(Equation, phasesAtSolution, QualityAtTemperature(phasesAtSolution, temperature));
        return result with { Temperature = temperature };
    }

    /// <summary>
    /// The saturated liquid, whose quality is 0 apart from rounding. But where the bubble pressure falls again, there is a gap
    /// between the last mixture that is in equilibrium with a vapour and the boiling liquid. A fluid in the gap is uniform, and the
    /// result is null.
    /// </summary>
    private FlashResult? BoilingLiquidAt(double temperature, Func<SaturatedPhases, double> qualityIn)
    {
        SaturatedPhases boiling = AtBubbleTemperature(temperature);
        double quality = qualityIn(boiling);
        bool isInGap = temperature >= _bubbleMaximum.X && !(quality <= RoundingOfQuality);
        return isInGap ? null : FlashResult.TwoPhase(Equation, boiling, quality) with { Temperature = temperature };
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The curves themselves are differentiated. The equation of Clapeyron does not hold for them. At a constant quality, the
    /// temperature lies always at the same place between that of the liquid and that of the vapour. A fitted curve that falls next to
    /// its end is an artefact, because every vapour pressure rises with the temperature.
    /// </remarks>
    public override double PressureSlopeOf(TwoPhaseProperties boiling)
    {
        ThrowIfPhasesAreTheSame(boiling);
        double ofLiquid = ancillaries.BubblePressure.SlopeAt(boiling.Phases.Liquid.Temperature);
        double ofVapour = ancillaries.DewPressure.SlopeAt(boiling.Phases.Vapour.Temperature);
        double slope = boiling.Quality switch
        {
            0 => ofLiquid,
            1 => ofVapour,
            _ => 1 / boiling.Between(1 / ofLiquid, 1 / ofVapour),
        };
        return slope > 0
            ? slope
            : throw new PropertyNotAvailableException(
                $"The vapour pressure at {boiling[Property.Temperature]} K has no meaningful slope, because the fitted curve does not "
                + $"rise so close to its end.");
    }

    /// <inheritdoc/>
    public override double HeatOfVaporisationAtPressure(TwoPhaseProperties boiling)
    {
        ThrowIfPhasesAreTheSame(boiling);
        double pressure = boiling.Phases.Liquid.Pressure;
        return pressure <= Limits.HighestSaturationPressure
            ? boiling.HeatOfVaporisation
            : throw new PropertyNotAvailableException(
                $"There is no heat of vaporisation at {pressure} Pa, because the vapour of this blend condenses only up to "
                + $"{Limits.HighestSaturationPressure} Pa.");
    }

    /// <inheritdoc/>
    public override double HeatOfVaporisationAtTemperature(TwoPhaseProperties boiling)
    {
        var saturated = new TwoPhaseProperties(Equation, AtTemperature(boiling[Property.Temperature]), quality: 0);
        ThrowIfPhasesAreTheSame(saturated);
        return saturated.HeatOfVaporisation;
    }

    /// <summary>
    /// The fitted curves can go on where the equation has only one density left for the pressure, for SES36 in the last 1.1 K. What
    /// remains of the difference between liquid and vapour is then far too small.
    /// </summary>
    private static void ThrowIfPhasesAreTheSame(TwoPhaseProperties boiling)
    {
        if (boiling.Phases.Liquid.Density < SmallestDensityRatio * boiling.Phases.Vapour.Density)
        {
            throw new PropertyNotAvailableException(
                $"The equation of state does not distinguish liquid and vapour at {boiling[Property.Temperature]} K any more, so close "
                + $"to the critical point.");
        }
    }

    /// <summary>
    /// Like <see cref="AtBubblePressure"/>, but above the end of the dew curve it returns the liquid with the lower
    /// temperature. It continues the states at lower pressures without a jump.
    /// </summary>
    private SaturatedPhases OnRisingPart(double pressure)
    {
        double end = JustBelowEnd * Limits.HighestSaturationPressure;
        if (pressure <= end || _bubbleMaximum.X >= ancillaries.BubblePressure.EndOfCurve)
        {
            return AtPressure(Math.Min(pressure, Limits.HighestSaturationPressure));
        }

        AncillaryCurve bubble = ancillaries.BubblePressure;
        double temperature = BracketedRoot
            .Brent(t => bubble.At(t) - pressure, bubble.TemperatureAt(end), _bubbleMaximum.X)
            .Require($"the temperature at which the blend starts to boil at {pressure} Pa");
        return new SaturatedPhases(
            LiquidAt(temperature, pressure), VapourAt(ancillaries.DewPressure.EndOfCurve, pressure));
    }

    /// <summary>
    /// Bubble and dew curves end a little above the temperature at which the equation of state stops to distinguish
    /// liquid and gas. In between it has a single density for each pressure.
    /// </summary>
    private PhasePoint LiquidAt(EquationAtTemperature isotherm, double pressure)
    {
        double density = densities.TrySolveBoilingLiquid(isotherm, pressure) ?? UniformDensity(isotherm, pressure);
        return new PhasePoint(isotherm.Temperature, pressure, density) { Isotherm = isotherm };
    }

    private PhasePoint LiquidAt(double temperature, double pressure) =>
        LiquidAt(Equation.AtTemperature(temperature), pressure);

    /// <inheritdoc cref="LiquidAt(EquationAtTemperature, double)"/>
    private PhasePoint VapourAt(EquationAtTemperature isotherm, double pressure)
    {
        double density = densities.TrySolve(isotherm, pressure, Phase.Gas) ?? UniformDensity(isotherm, pressure);
        return new PhasePoint(isotherm.Temperature, pressure, density) { Isotherm = isotherm };
    }

    private PhasePoint VapourAt(double temperature, double pressure) =>
        VapourAt(Equation.AtTemperature(temperature), pressure);

    private double UniformDensity(EquationAtTemperature isotherm, double pressure) =>
        densities.Solve(isotherm, pressure, Phase.Supercritical);

    /// <summary>The curve rises except for its last part, so the maximum is close to its end, or is the end.</summary>
    private static CurvePoint FindMaximum(AncillaryCurve curve)
    {
        const double LastPart = 0.01;
        double end = curve.EndOfCurve;
        double temperature = Minimum.Golden(t => -curve.At(t), (1 - LastPart) * end, end);
        double pressure = curve.At(temperature);
        return pressure > curve.At(end) ? new CurvePoint(temperature, pressure) : new CurvePoint(end, curve.At(end));
    }

    private void ThrowIfOutside(double temperature)
    {
        bool isTooCold = checksLimits && temperature < Limits.TripleTemperature - AllowedExtrapolation;
        if (isTooCold || temperature > Limits.HighestSaturationTemperature)
        {
            throw new OutOfRangeException(
                $"There is no saturated state at {temperature} K. The saturation curve extends from "
                + $"{Limits.TripleTemperature} K to {Limits.HighestSaturationTemperature} K.");
        }
    }
}
