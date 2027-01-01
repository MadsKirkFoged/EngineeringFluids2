namespace CoolPropSharp.HumidAir;

/// <summary>
/// The value of a function of temperature together with its first two derivatives. Sums of such functions follow the
/// same rule for all three numbers, so a mixing rule has to be written only once.
/// </summary>
/// <param name="Value">The value.</param>
/// <param name="First">Derivative with respect to temperature.</param>
/// <param name="Second">Second derivative with respect to temperature.</param>
internal readonly record struct TemperatureFunction(double Value, double First, double Second)
{
    public static TemperatureFunction operator +(TemperatureFunction a, TemperatureFunction b) =>
        new(a.Value + b.Value, a.First + b.First, a.Second + b.Second);

    public static TemperatureFunction operator *(double factor, TemperatureFunction a) =>
        new(factor * a.Value, factor * a.First, factor * a.Second);

    /// <summary>The sum of factor · (T / unit)^exponent.</summary>
    /// <param name="temperature">T in K.</param>
    /// <param name="unit">The temperature in K that makes T a pure number.</param>
    /// <param name="terms">Factor and exponent of each term.</param>
    public static TemperatureFunction PowerSum(
        double temperature, double unit, params ReadOnlySpan<(double Factor, double Exponent)> terms)
    {
        var sum = new TemperatureFunction();
        foreach ((double factor, double exponent) in terms)
        {
            double value = factor * Math.Pow(temperature / unit, exponent);
            double first = value * exponent / temperature;
            sum += new TemperatureFunction(value, first, first * (exponent - 1) / temperature);
        }

        return sum;
    }

    /// <summary>The exponential function of this one.</summary>
    public TemperatureFunction Exponential()
    {
        double value = Math.Exp(Value);
        return new TemperatureFunction(value, value * First, value * (Second + First * First));
    }
}
