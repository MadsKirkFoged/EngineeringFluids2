using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Numerics;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Cubics;

/// <summary>
/// Approximate saturation curves in the usual form, from which the exact ones are iterated. A fluid needs them if its equation
/// was replaced by another one.
/// </summary>
internal static class SaturationFit
{
    /// <summary>Number of coefficients of each curve. More of them change nothing in the calculated states.</summary>
    private const int Count = 8;

    /// <param name="boilingAt">The exact liquid and vapour at a temperature in K.</param>
    /// <param name="criticalPoint">The critical point of the equation.</param>
    /// <param name="lowest">Lowest temperature of the curves in K.</param>
    public static SaturationCurvesData To(
        Func<double, SaturatedPhases> boilingAt, StatePoint criticalPoint, double lowest)
    {
        double critical = criticalPoint.Temperature;
        double[] temperatures = [.. SpreadTemperatures(lowest, critical)];
        SaturatedPhases[] phases = [.. temperatures.Select(boilingAt)];

        SaturationCurveData Fit(double criticalValue, bool isExponential, Func<SaturatedPhases, double> valueOf)
        {
            double SumFor(SaturatedPhases at)
            {
                double reduced = valueOf(at) / criticalValue;
                return isExponential ? Math.Log(reduced) * at.Liquid.Temperature / critical : reduced - 1;
            }

            return new SaturationCurveData(
                CoefficientsFor(temperatures, critical, [.. phases.Select(SumFor)]),
                critical,
                criticalValue,
                isExponential,
                DividesByReducedTemperature: isExponential,
                lowest,
                critical);
        }

        SaturationCurveData pressure = Fit(criticalPoint.Pressure, true, at => at.Vapour.Pressure);
        return new SaturationCurvesData(
            BubblePressure: pressure,
            DewPressure: pressure,
            LiquidDensity: Fit(criticalPoint.MolarDensity, false, at => at.Liquid.Density),
            VapourDensity: Fit(criticalPoint.MolarDensity, true, at => at.Vapour.Density),
            LiquidEnthalpy: null,
            EnthalpyOfVaporisation: null,
            LiquidEntropy: null,
            EntropyOfVaporisation: null);
    }

    /// <summary>As many temperatures as coefficients, spread so that the curve does not oscillate between them.</summary>
    private static IEnumerable<double> SpreadTemperatures(double lowest, double critical)
    {
        double widest = Math.Sqrt(1 - lowest / critical);
        for (int i = 0; i < Count; i++)
        {
            double root = widest * Math.Cos(Math.PI / 2 * i / Count);
            yield return critical * (1 - root * root);
        }
    }

    /// <summary>The factors n in sum_k n_k·theta^(k/2), with theta = 1 - T/Tc, which has the given values.</summary>
    private static ImmutableArray<PowerCoefficients> CoefficientsFor(
        double[] temperatures, double critical, double[] values)
    {
        var matrix = new double[Count, Count];
        for (int row = 0; row < Count; row++)
        {
            double root = Math.Sqrt(1 - temperatures[row] / critical);
            for (int k = 0; k < Count; k++)
            {
                matrix[row, k] = Math.Pow(root, k + 1);
            }
        }

        double[] factors = LinearSystem.Solve(matrix, values);
        return [.. factors.Select((factor, k) => new PowerCoefficients(factor, (k + 1) / 2.0))];
    }
}
