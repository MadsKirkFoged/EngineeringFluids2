using CoolPropSharp.Numerics;

namespace CoolPropSharp.Saturation;

/// <summary>
/// The ancillary equation for enthalpy and entropy: a quotient of two polynomials in temperature,
/// y = (a0 + a1 T + a2 T^2 + ...) / (b0 + b1 T + ...).
/// </summary>
/// <remarks>
/// The liquid curves give the difference from an anchor state of the fluid, and the others the difference between
/// vapour and liquid. So the choice of a reference state does not affect them.
/// </remarks>
internal sealed class RationalAncillary : AncillaryCurve
{
    private readonly double[] _numerator;
    private readonly double[] _denominator;

    /// <param name="numerator">a0, a1, ...</param>
    /// <param name="denominator">b0, b1, ...</param>
    /// <param name="maximumError">Largest deviation from the equation of state, in the unit of the property.</param>
    /// <param name="lowestTemperature">Lowest temperature of the fit in K.</param>
    /// <param name="highestTemperature">Highest temperature of the fit in K.</param>
    public RationalAncillary(
        double[] numerator,
        double[] denominator,
        double maximumError,
        double lowestTemperature,
        double highestTemperature)
        : base(lowestTemperature, highestTemperature)
    {
        _numerator = numerator;
        _denominator = denominator;
        MaximumError = maximumError;
    }

    /// <summary>Largest deviation from the equation of state, in J/mol or J/(mol K).</summary>
    public double MaximumError { get; }

    /// <inheritdoc/>
    public override double SlopeAt(double temperature) =>
        (Polynomial.SlopeAt(temperature, _numerator) - Evaluate(temperature) * Polynomial.SlopeAt(temperature, _denominator))
        / Polynomial.At(temperature, _denominator);

    /// <inheritdoc/>
    protected override double Evaluate(double temperature) =>
        Polynomial.At(temperature, _numerator) / Polynomial.At(temperature, _denominator);
}
