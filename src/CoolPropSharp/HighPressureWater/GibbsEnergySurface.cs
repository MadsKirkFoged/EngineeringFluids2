using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Water97;

namespace CoolPropSharp.HighPressureWater;

/// <summary>
/// The Gibbs energy of liquid water as a function of pressure and temperature. All properties are combinations of its
/// derivatives.
/// </summary>
/// <remarks>
/// O. Bollengier, J. M. Brown and G. H. Shaw, J. Chem. Phys. 151 (2019) 054501, doi:10.1063/1.5097179. The authors
/// fitted a smooth surface, a product of B-splines, to measured speeds of sound.
/// </remarks>
internal static class GibbsEnergySurface
{
    private const double Megapascal = 1e6;

    private static readonly DataNode s_data = DataNode
        .ParseAll(DataArchive.ReadText("highpressurewater/gibbs-energy.json"), "gibbs-energy.json").Single();

    private static readonly SplineBasis s_pressureBasis = new(s_data.Numbers("pressure knots in MPa"));
    private static readonly SplineBasis s_temperatureBasis = new(s_data.Numbers("temperature knots in K"));

    /// <summary>One list per pressure.</summary>
    private static readonly ImmutableArray<ImmutableArray<double>> s_coefficients = s_data.Table("coefficients");

    /// <summary>Returns the properties of the liquid. Whether they make sense is not checked here.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public static UniformWater At(double temperature, double pressure)
    {
        SplineFunctions p = s_pressureBasis.At(pressure / Megapascal);
        SplineFunctions t = s_temperatureBasis.At(temperature);

        // The knots count in MPa, so each derivative with respect to pressure needs a factor.
        double gibbsEnergy = Sum(p, p.Values, t, t.Values);
        double entropy = -Sum(p, p.Values, t, t.Slopes);
        double volume = Sum(p, p.Slopes, t, t.Values) / Megapascal;
        double volumePerPressure = Sum(p, p.Curvatures, t, t.Values) / (Megapascal * Megapascal);
        double volumePerTemperature = Sum(p, p.Slopes, t, t.Slopes) / Megapascal;
        double isobaricHeatCapacity = -temperature * Sum(p, p.Values, t, t.Curvatures);

        double enthalpy = gibbsEnergy + temperature * entropy;
        double expansion = temperature * volumePerTemperature * volumePerTemperature;
        return new UniformWater
        {
            Temperature = temperature,
            Pressure = pressure,
            Density = 1 / volume,
            Enthalpy = enthalpy,
            Entropy = entropy,
            InternalEnergy = enthalpy - pressure * volume,
            IsobaricHeatCapacity = isobaricHeatCapacity,
            IsochoricHeatCapacity = isobaricHeatCapacity + expansion / volumePerPressure,
            SpeedOfSound = volume / Math.Sqrt(-(volumePerPressure + expansion / isobaricHeatCapacity)),
            DensityPerPressure = -volumePerPressure / (volume * volume),
        };
    }

    /// <summary>
    /// Returns the sum of coefficient·p-function·t-function over the functions that differ from zero.
    /// </summary>
    private static double Sum(
        SplineFunctions p, double[] pressureFactors, SplineFunctions t, double[] temperatureFactors)
    {
        double sum = 0;
        for (int i = 0; i < SplineBasis.Count; i++)
        {
            ReadOnlySpan<double> row = s_coefficients[p.First + i].AsSpan(t.First, SplineBasis.Count);
            double alongTemperature = 0;
            for (int j = 0; j < SplineBasis.Count; j++)
            {
                alongTemperature += row[j] * temperatureFactors[j];
            }

            sum += alongTemperature * pressureFactors[i];
        }

        return sum;
    }
}
