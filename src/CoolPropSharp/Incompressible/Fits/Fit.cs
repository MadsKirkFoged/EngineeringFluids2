namespace CoolPropSharp.Incompressible.Fits;

/// <summary>
/// A property of a liquid as a formula in temperature and composition. The data file chooses the formula.
/// </summary>
internal abstract record Fit
{
    /// <summary>Returns the property as a function of the temperature in K, at a fixed composition.</summary>
    public abstract Func<double, double> AtFraction(double fraction);
}

/// <summary>exp(polynomial). It suits viscosity and vapour pressure, which change by orders of magnitude.</summary>
internal sealed record ExponentialOfPolynomialFit(PolynomialFit Exponent) : Fit
{
    public override Func<double, double> AtFraction(double fraction)
    {
        Func<double, double> exponent = Exponent.AtFraction(fraction);
        return temperature => Math.Exp(exponent(temperature));
    }
}

/// <summary>exp(A / (T + B) - C), known as the equation of Antoine. Used for pure liquids only.</summary>
internal sealed record ExponentialFit(double A, double B, double C) : Fit
{
    public override Func<double, double> AtFraction(double fraction) =>
        temperature => Math.Exp(A / (temperature + B) - C);
}

/// <summary>exp(B ln(1/w + 1/w²) + C) with w = T + A. Used for pure liquids only.</summary>
internal sealed record LogarithmicExponentialFit(double A, double B, double C) : Fit
{
    public override Func<double, double> AtFraction(double fraction) => temperature =>
    {
        double w = temperature + A;
        return Math.Exp(B * Math.Log(1 / w + 1 / (w * w)) + C);
    };
}
