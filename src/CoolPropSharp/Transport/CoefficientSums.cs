using System.Collections.Immutable;
using CoolPropSharp.Data;

namespace CoolPropSharp.Transport;

/// <summary>Sums that appear in many transport correlations.</summary>
/// <remarks>
/// A product of powers delta^d·tau^t is calculated as exp(d·ln(delta) + t·ln(tau)), which needs one slow function per row
/// instead of two or three.
/// </remarks>
internal static class CoefficientSums
{
    /// <summary>Returns the sum of factor·x^exponent.</summary>
    public static double At(this ImmutableArray<PowerCoefficients> rows, double x)
    {
        double sum = 0;
        foreach (PowerCoefficients row in rows)
        {
            sum += row.Factor * Math.Pow(x, row.Exponent);
        }

        return sum;
    }

    /// <summary>Returns the sum of n·delta^d·tau^t.</summary>
    public static double At(this ImmutableArray<DensityTemperatureCoefficients> rows, double delta, double tau)
    {
        (double logDelta, double logTau) = (Math.Log(delta), Math.Log(tau));
        double sum = 0;
        foreach (DensityTemperatureCoefficients row in rows)
        {
            sum += row.N * Math.Exp(row.D * logDelta + row.T * logTau);
        }

        return sum;
    }

    /// <summary>
    /// Returns the sum of a·delta^d·tau^t·exp(sign·gamma·delta^l). Viscosity correlations are written with a plus and
    /// conductivity correlations with a minus.
    /// </summary>
    public static double At(
        this ImmutableArray<DampedPolynomialCoefficients> rows, double delta, double tau, int sign)
    {
        (double logDelta, double logTau) = (Math.Log(delta), Math.Log(tau));
        double sum = 0;
        foreach (DampedPolynomialCoefficients row in rows)
        {
            double damping = row.Gamma == 0 ? 0 : sign * row.Gamma * Math.Exp(row.L * logDelta);
            sum += row.A * Math.Exp(row.D * logDelta + row.T * logTau + damping);
        }

        return sum;
    }
}
