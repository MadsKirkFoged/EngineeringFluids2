using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// The saturation curve of a model as polynomials. Asking the model itself takes longer than everything else that is
/// needed for a state from tables.
/// </summary>
/// <remarks>
/// The polynomials agree with the model to about 11 digits. They end shortly before the critical point, where the
/// slopes become infinite. Outside of their range the model is asked.
/// </remarks>
internal sealed class PolynomialSaturation : ISaturation
{

    /// <summary>The triple-point temperature is a rounded number, and a model may refuse it.</summary>
    private const double GapAtTriplePoint = 1e-6;

    private readonly ModelSaturation _model;

    /// <summary>As functions of the logarithm of the pressure, because the pressure spans many decades.</summary>
    private readonly PairCurves _alongPressure;

    private readonly PairCurves _alongTemperature;

    /// <param name="model">The model whose saturation curve is needed.</param>
    /// <param name="tripleTemperature">Where the curve starts, in K.</param>
    /// <param name="highestTemperature">
    /// Where the polynomials end, in K. It must be below the critical temperature.
    /// </param>
    /// <exception cref="SolutionNotFoundException">
    /// The model cannot calculate a point of the curve, or the curve is not smooth.
    /// </exception>
    public PolynomialSaturation(FluidModel model, double tripleTemperature, double highestTemperature)
    {
        _model = new ModelSaturation(model);
        double lowest = tripleTemperature * (1 + GapAtTriplePoint);

        SaturatedPair Require(SaturatedPair? pair, double value) => pair ?? throw new SolutionNotFoundException(
            $"The saturated state of {model.Name} at {value} (K or Pa) cannot be calculated.");
        SaturatedPair AtTemperature(double temperature) => Require(_model.AtTemperature(temperature), temperature);
        SaturatedPair AtPressure(double pressure) => Require(_model.AtPressure(pressure), pressure);

        _alongTemperature = new PairCurves(AtTemperature, lowest, highestTemperature, phase => phase.Pressure);
        _alongPressure = new PairCurves(
            logarithm => AtPressure(Math.Exp(logarithm)),
            Math.Log(AtTemperature(lowest).Liquid.Pressure),
            Math.Log(AtTemperature(highestTemperature).Liquid.Pressure),
            phase => phase.Temperature);
    }

    /// <inheritdoc/>
    public SaturatedPair? AtPressure(double pressure)
    {
        double logarithm = Math.Log(pressure);
        return _alongPressure.Contains(logarithm)
            ? _alongPressure.At(logarithm, temperature => (temperature, pressure))
            : _model.AtPressure(pressure);
    }

    /// <inheritdoc/>
    public SaturatedPair? AtTemperature(double temperature) => _alongTemperature.Contains(temperature)
        ? _alongTemperature.At(temperature, pressure => (temperature, pressure))
        : _model.AtTemperature(temperature);

    /// <summary>All properties of both phases as functions of one variable.</summary>
    private sealed class PairCurves
    {
        private const int Degree = 12;
        private const double Tolerance = 1e-12;

        private readonly PhaseCurves _liquid;
        private readonly PhaseCurves _vapour;

        /// <param name="pairAt">Returns the phases at a value of the variable.</param>
        /// <param name="lower">Lowest value of the variable.</param>
        /// <param name="upper">Highest value of the variable.</param>
        /// <param name="other">Pressure or temperature, whichever is not the variable.</param>
        public PairCurves(
            Func<double, SaturatedPair> pairAt, double lower, double upper, Func<SaturatedPhase, double> other)
        {
            // The curves have most of their points in common.
            var known = new Dictionary<double, SaturatedPair>();
            ChebyshevCurve Fit(Func<SaturatedPair, double> property) => ChebyshevCurve.Fit(
                x => property(known.TryGetValue(x, out SaturatedPair? pair) ? pair : known[x] = pairAt(x)),
                lower, upper, Degree, Tolerance);
            PhaseCurves FitPhase(Func<SaturatedPair, SaturatedPhase> phase) => new(
                Fit(pair => other(phase(pair))),
                Fit(pair => phase(pair).Density),
                Fit(pair => phase(pair).Enthalpy),
                Fit(pair => phase(pair).Entropy));

            _liquid = FitPhase(pair => pair.Liquid);
            _vapour = FitPhase(pair => pair.Vapour);
        }

        public bool Contains(double x) => x >= _liquid.Other.Lower && x <= _liquid.Other.Upper;

        /// <param name="x">The variable.</param>
        /// <param name="condition">Returns temperature and pressure for the value of the other property.</param>
        public SaturatedPair At(double x, Func<double, (double Temperature, double Pressure)> condition) =>
            new(_liquid.At(x, condition), _vapour.At(x, condition));
    }

    /// <summary>The properties of one phase.</summary>
    /// <param name="Other">Pressure or temperature, whichever is not the variable.</param>
    /// <param name="Density">In kg/m³.</param>
    /// <param name="Enthalpy">In J/kg.</param>
    /// <param name="Entropy">In J/(kg·K).</param>
    private sealed record PhaseCurves(
        ChebyshevCurve Other, ChebyshevCurve Density, ChebyshevCurve Enthalpy, ChebyshevCurve Entropy)
    {
        public SaturatedPhase At(double x, Func<double, (double Temperature, double Pressure)> condition)
        {
            (double temperature, double pressure) = condition(Other.At(x));
            return new SaturatedPhase(temperature, pressure, Density.At(x), Enthalpy.At(x), Entropy.At(x));
        }
    }
}
