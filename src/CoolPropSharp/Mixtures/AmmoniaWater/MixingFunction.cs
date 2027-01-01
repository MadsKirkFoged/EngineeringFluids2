namespace CoolPropSharp.Mixtures.AmmoniaWater;

/// <summary>
/// The function f(x) = x^p·(1 - x^e) of the mole fraction of ammonia. It is zero for pure water and for pure ammonia. The
/// exponent e makes it larger on one side than on the other.
/// </summary>
/// <param name="Power">p, a whole number of at least 1.</param>
/// <param name="Asymmetry">e, positive.</param>
internal readonly record struct MixingFunction(double Power, double Asymmetry)
{
    /// <summary>The value for a mole fraction.</summary>
    public double At(double x) => Derivative(0, x);

    /// <summary>
    /// Returns the derivative of the given order. At x = 0 it is infinite if the order is higher than p + e.
    /// </summary>
    public double Derivative(int order, double x) =>
        DerivativeOfPower(order, Power, x) - DerivativeOfPower(order, Power + Asymmetry, x);

    private static double DerivativeOfPower(int order, double exponent, double x)
    {
        double factor = 1;
        for (int i = 0; i < order; i++)
        {
            factor *= exponent - i;
        }

        // The factor is exactly zero where a whole power has been differentiated away. There x^(negative) must not count.
        return factor == 0 ? 0 : factor * Math.Pow(x, exponent - order);
    }
}
