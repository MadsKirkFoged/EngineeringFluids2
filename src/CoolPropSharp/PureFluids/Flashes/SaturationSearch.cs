using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>
/// Finds the state of a pure fluid for an enthalpy and an entropy by following its saturation curve. At each temperature the
/// entropy gives the quality of a mixture, and its enthalpy shows whether the solution is hotter or colder.
/// </summary>
/// <remarks>
/// <para>
/// At constant entropy dh = v·dp, so the enthalpy of the mixture rises with temperature. A quality outside of the range from 0 to 1
/// at a temperature that is still too low mostly means that the fluid does not boil at all. The saturated phase is then close
/// enough to start Newton's method for a single phase.
/// </para>
/// <para>
/// There are two exceptions. The saturated vapour of large molecules has more entropy at a higher temperature. So a mixture that is
/// hotter can have a quality above 1 at first. And with a negative quality, the temperature can also be too high, because the
/// volume v of the mixture may be negative as well. In both cases there is no single phase, and the search goes on.
/// </para>
/// </remarks>
internal sealed class SaturationSearch(PureFluidEquations fluid)
{
    /// <summary>
    /// With less vapour than this fraction, or as little liquid, a boiling fluid can hardly be told from a single phase.
    /// </summary>
    public const double AlmostUniform = 1e-6;

    /// <summary>
    /// If only the published critical temperature is known, a mixture above this fraction of it only counts if no single phase has
    /// the same enthalpy and entropy. The published value does not fit to the equation of state exactly. That of R40 is 0.56 % too
    /// low. Above it R40 cannot boil by definition, but the same enthalpy and entropy also belong to a slightly colder mixture.
    /// </summary>
    private const double NearlyCritical = 0.994;

    /// <summary>
    /// Largest error of the enthalpy before and after the last step, as a fraction of its typical size. The size of the step alone
    /// tells too little at extremely low pressures, because the slope of the fitted saturation curve is poor there. For the same
    /// reason the last step must not leave the interval. If the error is larger, the thorough search has to decide. A stricter
    /// limit would ask it more often, but would not make the results more exact.
    /// </summary>
    private const double LargestError = 1e-11;

    private readonly ResultCheck _check = new(fluid);
    private readonly UniformSearch _uniform = new(fluid);

    private readonly HomogeneousState _criticalPoint =
        fluid.Equation.At(fluid.Limits.CriticalTemperature, fluid.Limits.CriticalDensity);

    /// <summary>Returns null if this short way does not lead to a result.</summary>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="entropy">In J/(mol·K).</param>
    public FlashResult? Find(double enthalpy, double entropy)
    {
        const int MaximumSteps = 50;
        const double TypicalFraction = 0.75;
        (double low, double high) = (fluid.Limits.LowestBoilingTemperature, fluid.Limits.CriticalTemperature);
        double temperature = Math.Max(low, TypicalFraction * high);

        // A single phase that was found. If a mixture may have the same enthalpy and entropy, the mixture is the stable state. Then
        // the search goes on, and this is only the answer if there is no such mixture.
        FlashResult? single = null;
        for (int i = 0; i < MaximumSteps; i++)
        {
            TwoPhaseProperties mixture = MixtureAt(temperature, entropy);
            if (!mixture.HasDistinctPhases)
            {
                break;
            }

            double missing = enthalpy - mixture[Property.MolarEnthalpy];
            bool isTooHot = missing <= 0;
            if (!isTooHot && mixture.Quality is < 0 or > 1)
            {
                single ??= SinglePhaseBeside(mixture, enthalpy, entropy, isFirst: i == 0);
                if (single is not null && !_check.MayBoil(single))
                {
                    return single;
                }

                isTooHot = mixture.Quality < 0;
            }

            if (isTooHot ? temperature == low : IsBeyondMixtures(enthalpy, entropy, temperature))
            {
                break;
            }

            (low, high) = isTooHot ? (low, temperature) : (temperature, high);
            double? estimate = i == 0 ? fluid.Estimate?.AtEntropy(enthalpy, entropy, low, high) : null;
            double next = estimate ?? temperature + StepTo(missing, mixture);
            if (IsLastStep(temperature, next, missing))
            {
                return ResultAt(Math.Clamp(next, low, high), enthalpy, entropy) ?? single;
            }

            temperature = Within(low, high, next);
        }

        return single;
    }

    private bool IsLastStep(double temperature, double next, double missingEnthalpy)
    {
        const double LastStep = 1e-9;
        return Math.Abs(next - temperature) <= LastStep * temperature
            && Math.Abs(missingEnthalpy) <= LargestError * fluid.SizeOf(Property.MolarEnthalpy)
            && next <= fluid.Limits.CriticalTemperature;
    }

    /// <summary>
    /// A single phase found from the liquid of a mixture with a negative quality, or else from its vapour. A gas can be too hot or
    /// too thin to be found from there, so the typical states are tried before the search goes on.
    /// </summary>
    /// <param name="mixture">The mixture.</param>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="entropy">In J/(mol·K).</param>
    /// <param name="isFirst">Whether this is the first temperature. Trying the typical states again would lead to nothing new.</param>
    private FlashResult? SinglePhaseBeside(TwoPhaseProperties mixture, double enthalpy, double entropy, bool isFirst)
    {
        bool isLiquid = mixture.Quality < 0;
        HomogeneousState start = isLiquid ? mixture.Liquid : mixture.Vapour;
        if (!isLiquid && !isFirst && start.Temperature == fluid.Limits.LowestBoilingTemperature)
        {
            return null; // The vapour is so thin here that it is a poor start. The next temperature has a better one.
        }

        FlashResult? near = _uniform.FindNear((start.Temperature, start.Density), enthalpy, entropy);
        return _uniform.AcceptableOrNull(near, enthalpy, entropy)
            ?? (isFirst && !isLiquid ? _uniform.FindFromTypicalStates(enthalpy, entropy) : null);
    }

    /// <summary>
    /// The change of temperature, in K, that adds the missing enthalpy at constant entropy: dh = v·dp. It is not a number if the
    /// quality is so negative that the density is negative, too. Such mixtures can have the wanted enthalpy as well, and the slope
    /// would lead to them. The search then takes the middle of its interval.
    /// </summary>
    private static double StepTo(double missingEnthalpy, TwoPhaseProperties mixture) =>
        mixture.Density > 0 ? missingEnthalpy * mixture.Density / mixture.SlopeOfPressure : double.NaN;

    /// <summary>
    /// The next temperature that is tried: the end of a step, or the middle of the interval if the step leaves it. A step beyond
    /// the lowest temperature of all is cut short there, because it mostly shows that no mixture is cold enough.
    /// </summary>
    private double Within(double low, double high, double next)
    {
        if (next <= low && low == fluid.Limits.LowestBoilingTemperature)
        {
            return low;
        }

        return next > low && next < high ? next : low + (high - low) / 2;
    }

    /// <summary>
    /// Whether the enthalpy is certainly larger than that of every mixture with this entropy. Then the search need not go on to the
    /// critical point.
    /// </summary>
    /// <remarks>
    /// The mixture with the largest enthalpy is the last one that boils when the pressure rises. If the entropy is larger than the
    /// critical one, its enthalpy is below that of the critical temperature, where dh = T·ds. If it is smaller, it is a boiling
    /// liquid. On the way from there to the critical point dh = T·ds + v·dp, so the enthalpy rises by at least T·ds with the
    /// temperature at the beginning.
    /// </remarks>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="entropy">In J/(mol·K).</param>
    /// <param name="temperature">In K. If the solution is a mixture, it is not colder than this.</param>
    private bool IsBeyondMixtures(double enthalpy, double entropy, double temperature)
    {
        double slope = entropy > _criticalPoint.Entropy ? _criticalPoint.Temperature : temperature;
        return enthalpy > _criticalPoint.Enthalpy + slope * (entropy - _criticalPoint.Entropy);
    }

    /// <summary>
    /// The mixture at the temperature where the search ended. Returns null if it is not exact enough, or if there is so little
    /// liquid or vapour that the fluid may be a single phase.
    /// </summary>
    private FlashResult? ResultAt(double temperature, double enthalpy, double entropy)
    {
        if (!fluid.HasExactCriticalPoint
            && temperature > NearlyCritical * fluid.Limits.CriticalTemperature
            && _uniform.FindFromTypicalStates(enthalpy, entropy) is { } single)
        {
            return single;
        }

        TwoPhaseProperties mixture = MixtureAt(temperature, entropy);
        double error = Math.Abs(mixture[Property.MolarEnthalpy] - enthalpy) / fluid.SizeOf(Property.MolarEnthalpy);
        return mixture.Quality is > AlmostUniform and < 1 - AlmostUniform && error <= LargestError
            ? _uniform.AcceptableOrNull(FlashResult.TwoPhase(mixture), enthalpy, entropy)
            : null;
    }

    /// <summary>
    /// Liquid and vapour of a temperature with the quality, possibly an impossible one, that the entropy asks for.
    /// </summary>
    private TwoPhaseProperties MixtureAt(double temperature, double entropy)
    {
        var phases = new TwoPhaseProperties(fluid.Equation, fluid.Saturation.AtTemperature(temperature), quality: 0);
        double liquid = phases.LiquidEnergies.Entropy;
        return new TwoPhaseProperties(phases, (entropy - liquid) / (phases.VapourEnergies.Entropy - liquid));
    }
}
