using CoolPropSharp.Numerics;

namespace CoolPropSharp.Saturation;

/// <summary>
/// A simple fitted equation for one saturation property as a function of temperature.
/// </summary>
/// <remarks>
/// Ancillary equations are accurate to about 0.01 to 1 %. They provide starting values. For pseudo-pure fluids such as
/// air, the pressure equations also define the bubble and dew line.
/// </remarks>
internal abstract class AncillaryCurve(double lowestTemperature, double highestTemperature)
{
    /// <summary>The accuracy of the fits next to the critical point, as a fraction of the value.</summary>
    private const double MarginAtEnd = 0.01;

    /// <summary>
    /// A rounding error of a value is not larger than this fraction of it. The terms of some fits are ten thousand times larger than
    /// their sum. Only values that no real state has, far below the fit, can be a little less exact.
    /// </summary>
    private const double LargestRounding = 1e-10;

    /// <summary>Lowest temperature of the fit in K.</summary>
    public double LowestTemperature { get; } = lowestTemperature;

    /// <summary>Highest temperature of the fit in K.</summary>
    public double HighestTemperature { get; } = highestTemperature;

    /// <summary>
    /// Returns the property at a temperature in K. The range of the fit is not enforced, because solvers may step
    /// slightly outside it.
    /// </summary>
    /// <exception cref="OutOfRangeException">The equation has no value at this temperature.</exception>
    public double At(double temperature)
    {
        double value = Evaluate(temperature);
        return double.IsFinite(value)
            ? value
            : throw new OutOfRangeException(
                $"The ancillary equation has no value at {temperature} K. "
                + $"It is valid from {LowestTemperature} K to {HighestTemperature} K.");
    }

    /// <summary>
    /// Returns the derivative of the property with respect to temperature. It is infinite at the end of many curves.
    /// </summary>
    /// <param name="temperature">In K.</param>
    public abstract double SlopeAt(double temperature);

    /// <summary>
    /// Returns the temperature in K at which the property has the given value. If the value does not occur
    /// within the range of the fit, the curve is extrapolated. A value just beyond the critical end of the curve
    /// belongs to the critical point: the published critical pressure and density seldom lie exactly on the fit.
    /// </summary>
    /// <exception cref="SolutionNotFoundException">The curve does not reach this value.</exception>
    public double TemperatureAt(double value)
    {
        // The fit of R1224yd(Z) claims to start at 0 K, so the margin must not lead to a negative temperature.
        const double Margin = 0.01;
        double low = Math.Max(LowestTemperature - Margin, Margin);

        double Residual(double temperature) => Evaluate(temperature) - value;

        RootResult result = BracketedRoot.Brent(Residual, low, HighestTemperature);
        if (!result.Found && HighestTemperature < EndOfCurve)
        {
            result = BracketedRoot.Brent(Residual, HighestTemperature, EndOfCurve);
        }

        if (!result.Found && Math.Abs(Residual(EndOfCurve)) <= MarginAtEnd * Math.Abs(value))
        {
            return EndOfCurve;
        }

        if (!result.Found)
        {
            bool isBelowFit = Math.Abs(Residual(low)) < Math.Abs(Residual(HighestTemperature));
            double start = isBelowFit ? low : HighestTemperature;
            result = RootNearGuess.Secant(
                Residual, start, firstStep: -Margin, residualTolerance: LargestRounding * Math.Abs(value), lowest: 0);
        }

        return result.Require($"the temperature at which the ancillary equation has the value {value}");
    }

    /// <summary>
    /// The result of <see cref="TemperatureAt"/>, apart from the last digits, or null where only that method finds it. It takes a third
    /// of the time, which counts for a blend: its curves are part of the model, so every state between them needs two temperatures.
    /// </summary>
    public virtual double? QuickTemperatureAt(double value) => null;

    /// <summary>
    /// The highest temperature in K for which the equation has a value. It can be a little above that of the fit.
    /// </summary>
    public virtual double EndOfCurve => HighestTemperature;

    /// <summary>The value of the equation, or NaN where it has none.</summary>
    protected abstract double Evaluate(double temperature);
}
