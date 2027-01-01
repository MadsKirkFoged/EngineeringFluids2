using CoolPropSharp.Numerics;

namespace CoolPropSharp.Incompressible.Fits;

/// <summary>
/// A fit of density or heat capacity. Enthalpy and entropy need its derivatives and integrals, so it must be available
/// as a series.
/// </summary>
internal interface ICaloricFit
{
    /// <summary>Returns the property as a series in temperature, at a fixed composition.</summary>
    /// <param name="fraction">The composition.</param>
    /// <param name="lowest">Lowest temperature of the liquid in K.</param>
    /// <param name="highest">Highest temperature of the liquid in K.</param>
    ChebyshevSeries SeriesAt(double fraction, double lowest, double highest);
}

/// <summary>A sum of powers of (T - base temperature).</summary>
internal sealed record PolynomialFit(CoefficientTable Coefficients, double BaseTemperature) : Fit, ICaloricFit
{
    public override Func<double, double> AtFraction(double fraction)
    {
        double[] powers = Coefficients.AtFraction(fraction);
        return temperature => Polynomial.At(temperature - BaseTemperature, powers);
    }

    /// <summary>
    /// Every polynomial can be written as a Chebyshev series. That changes nothing but the last digit, and all
    /// calculations that follow need to know one form only.
    /// </summary>
    public ChebyshevSeries SeriesAt(double fraction, double lowest, double highest)
    {
        int degree = Math.Max(1, Coefficients.Rows.Length - 1);
        return ChebyshevSeries.Interpolate(AtFraction(fraction), lowest, highest, degree);
    }
}

/// <summary>A sum of Chebyshev polynomials between two temperatures.</summary>
internal sealed record ChebyshevFit(CoefficientTable Coefficients, double Lowest, double Highest) : ICaloricFit
{
    /// <summary>The series has its own range, which covers at least that of the liquid.</summary>
    public ChebyshevSeries SeriesAt(double fraction, double lowest, double highest) =>
        new(Lowest, Highest, Coefficients.AtFraction(fraction));
}
