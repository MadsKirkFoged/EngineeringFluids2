using System.Collections.Immutable;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Cubics;

/// <summary>
/// The pressure at one temperature as a function of density. It is a polynomial of degree three, which can be solved
/// directly.
/// </summary>
/// <param name="rt">R·T in J/mol.</param>
/// <param name="a">The attraction in J·m³/mol².</param>
/// <param name="b">The covolume in m³/mol.</param>
/// <param name="c">The volume translation in m³/mol.</param>
/// <param name="form">The cubic equation.</param>
internal readonly struct CubicPressure(double rt, double a, double b, double c, CubicForm form)
{
    // With these three volumes, p = rho·R·T/(1 - packed·rho) - a·rho²/((1 + first·rho)·(1 + second·rho)).
    private readonly double _packed = b - c;
    private readonly double _first = form.Delta1 * b + c;
    private readonly double _second = form.Delta2 * b + c;

    /// <summary>Returns every density in mol/m³ that belongs to a pressure in Pa, in ascending order.</summary>
    /// <remarks>
    /// Only densities between zero and that of close packing count. The polynomial can have other roots, for example at high
    /// temperature, but they have no meaning.
    /// </remarks>
    public ImmutableArray<double> SolveForDensities(double pressure)
    {
        double sum = _first + _second;
        double product = _first * _second;
        double[] roots = RealRoots.OfCubic(
            rt * product + pressure * _packed * product + a * _packed,
            rt * sum + pressure * (_packed * sum - product) - a,
            rt + pressure * (_packed - sum),
            -pressure);

        var densities = ImmutableArray.CreateBuilder<double>(roots.Length);
        foreach (double root in roots)
        {
            if (IsPossible(root))
            {
                densities.Add(Refine(root, pressure));
            }
        }

        if (densities.Count == 0 && pressure > 0)
        {
            densities.Add(Refine(DensityWithoutAttraction(pressure), pressure));
        }

        return densities.DrainToImmutable();
    }

    /// <summary>
    /// Between zero density and close packing the pressure rises from zero to infinity, so a positive pressure always has a
    /// density. But at a high temperature where Soave's attraction is almost zero, the polynomial loses its highest power,
    /// and rounding destroys the root that has a meaning. Without attraction it is easy to find.
    /// </summary>
    private double DensityWithoutAttraction(double pressure) => pressure / (rt + pressure * _packed);

    private bool IsPossible(double density) => density > 0 && density * _packed < 1;

    /// <summary>
    /// Removes the rounding error of the coefficients, which can be noticed at very low and very high pressures, with a few
    /// steps of Newton's method.
    /// </summary>
    private double Refine(double density, double pressure)
    {
        const int MaximumSteps = 3;
        (double value, double slope) = PressureAt(density);
        double error = value - pressure;
        for (int i = 0; i < MaximumSteps && error != 0; i++)
        {
            double refined = density - error / slope;
            if (!IsPossible(refined))
            {
                break;
            }

            (value, slope) = PressureAt(refined);
            if (!(Math.Abs(value - pressure) < Math.Abs(error)))
            {
                break;
            }

            (density, error) = (refined, value - pressure);
        }

        return density;
    }

    private (double Pressure, double Slope) PressureAt(double density)
    {
        double repulsion = 1 / (1 - _packed * density);
        double first = 1 + _first * density;
        double second = 1 + _second * density;
        double attraction = a * density / (first * second);
        return (
            density * (rt * repulsion - attraction),
            rt * repulsion * repulsion - attraction * (1 / first + 1 / second));
    }
}
