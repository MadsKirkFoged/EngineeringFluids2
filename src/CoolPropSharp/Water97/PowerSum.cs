using System.Collections.Immutable;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Water97;

/// <summary>One term n·x^I·y^J.</summary>
internal readonly record struct PowerTerm(int I, int J, double N);

/// <summary>A sum of terms n·x^I·y^J. Every equation of the formulation is built from such sums.</summary>
internal sealed class PowerSum(ImmutableArray<PowerTerm> terms)
{
    /// <summary>Reads a table with the columns I, J and n.</summary>
    /// <param name="node">The object that contains the table.</param>
    /// <param name="name">Name of the table.</param>
    /// <param name="stepOfI">
    /// The exponents I are multiples of this number. When it is not 1, x stands for x^step in the sum.
    /// </param>
    public static PowerSum Read(DataNode node, string name, double stepOfI = 1) => new(
    [
        .. node.Table(name).Select(row => new PowerTerm(
            ToInteger(row[0] / stepOfI, node), ToInteger(row[1], node), row[2])),
    ]);

    /// <summary>Reads a table with the columns J and n of a sum that depends on y alone.</summary>
    public static PowerSum ReadInOneVariable(DataNode node, string name) =>
        new([.. node.Table(name).Select(row => new PowerTerm(0, ToInteger(row[0], node), row[1]))]);

    public double At(double x, double y)
    {
        double sum = 0;
        foreach (PowerTerm term in terms)
        {
            sum += term.N * IntegerPower.Of(x, term.I) * IntegerPower.Of(y, term.J);
        }

        return sum;
    }

    /// <summary>
    /// Returns the sum with its first and second derivatives. Neither x nor y may be zero; in the ranges of the
    /// equations they never are.
    /// </summary>
    public SumWithDerivatives WithDerivativesAt(double x, double y)
    {
        double sum = 0, i = 0, j = 0, ii = 0, ij = 0, jj = 0;
        foreach (PowerTerm term in terms)
        {
            double value = term.N * IntegerPower.Of(x, term.I) * IntegerPower.Of(y, term.J);
            sum += value;
            i += value * term.I;
            j += value * term.J;
            ii += value * term.I * (term.I - 1);
            ij += value * term.I * term.J;
            jj += value * term.J * (term.J - 1);
        }

        // The derivative of x^I is I·x^I/x, so each derivative needs one division at the end.
        return new SumWithDerivatives(sum, i / x, j / y, ii / (x * x), ij / (x * y), jj / (y * y));
    }

    private static int ToInteger(double exponent, DataNode node) => double.IsInteger(exponent)
        ? (int)exponent
        : throw node.Error($"an exponent must be an integer, but there is {exponent}");
}

/// <summary>A sum and its partial derivatives: X stands for one derivative with respect to x, and so on.</summary>
internal readonly record struct SumWithDerivatives(
    double Value, double X, double Y, double XX, double XY, double YY);
