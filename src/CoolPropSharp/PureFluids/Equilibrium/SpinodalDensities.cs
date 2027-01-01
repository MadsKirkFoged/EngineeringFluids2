using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PureFluids.Equilibrium;

/// <summary>
/// Finds how far the vapour of a pure fluid can be compressed and its liquid stretched before it falls apart. There, the pressure
/// no longer rises with density.
/// </summary>
/// <remarks>
/// Many equations have more loops between these two densities. They have no meaning, so the search starts at the saturated phases and
/// ends at the first density at which each becomes unstable.
/// </remarks>
internal static class SpinodalDensities
{
    /// <summary>The number of steps between the densities of vapour and liquid.</summary>
    private const int Steps = 1000;

    /// <summary>Returns both densities in mol/m³, or null if the pressure rises all the way from vapour to liquid.</summary>
    /// <param name="equation">The equation of state.</param>
    /// <param name="temperature">In K, below the critical temperature.</param>
    /// <param name="vapour">Density of the saturated vapour in mol/m³.</param>
    /// <param name="liquid">Density of the saturated liquid in mol/m³.</param>
    public static (double Vapour, double Liquid)? Find(
        EquationOfState equation, double temperature, double vapour, double liquid)
    {
        EquationAtTemperature isotherm = equation.AtTemperature(temperature);
        double Slope(double density) => isotherm.PressureAt(density).First;

        double factor = Math.Pow(liquid / vapour, 1.0 / Steps);
        return FirstZero(Slope, vapour, factor) is { } limitOfVapour && FirstZero(Slope, liquid, 1 / factor) is { } limitOfLiquid
            ? (limitOfVapour, limitOfLiquid)
            : null;
    }

    private static double? FirstZero(Func<double, double> slope, double start, double factor)
    {
        double last = start;
        for (int i = 0; i < Steps; i++)
        {
            double next = last * factor;
            if (slope(next) <= 0)
            {
                RootResult zero = BracketedRoot.Toms748(slope, Math.Min(last, next), Math.Max(last, next));
                return zero.Found ? zero.Root : null;
            }

            last = next;
        }

        return null;
    }
}
