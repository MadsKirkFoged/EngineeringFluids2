using CoolPropSharp.Data;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Saturation;

/// <summary>One equation of a sublimation line, valid between two temperatures.</summary>
internal sealed class SublimationLinePart(SublimationSegmentData data)
{
    private readonly double[] _factors = [.. data.Rows.Select(row => row.Factor)];
    private readonly double[] _exponents = [.. data.Rows.Select(row => row.Exponent)];

    /// <summary>The cold end, in K.</summary>
    public double LowestTemperature => data.MinimumTemperature;

    /// <summary>The warm end, in K.</summary>
    public double HighestTemperature => data.MaximumTemperature;

    /// <summary>The pressure in Pa at the cold end.</summary>
    public double LowestPressure => PressureAt(LowestTemperature);

    /// <summary>The pressure in Pa at the warm end.</summary>
    public double HighestPressure => PressureAt(HighestTemperature);

    /// <summary>The pressure in Pa of the vapour over the solid. The range of the equation is not checked.</summary>
    /// <param name="temperature">In K.</param>
    public double PressureAt(double temperature)
    {
        double reduced = temperature / data.ReferenceTemperature;
        double sum = 0;
        for (int i = 0; i < _factors.Length; i++)
        {
            sum += _factors[i] * data.Form switch
            {
                SublimationForm.InverseTemperature => Math.Pow(temperature, -_exponents[i]),
                SublimationForm.ReducedTemperature => Math.Pow(reduced, _exponents[i]),
                SublimationForm.DistanceFromReference => Math.Pow(1 - reduced, _exponents[i]),
                _ => 1 - Math.Pow(reduced, _exponents[i]),
            };
        }

        bool dividesByTemperature = data.Form is SublimationForm.ReducedTemperature or SublimationForm.DistanceFromReference;
        return data.ReferencePressure * Math.Exp(dividesByTemperature ? sum / reduced : sum);
    }

    /// <summary>The temperature in K at a pressure between those of the two ends.</summary>
    /// <param name="pressure">In Pa.</param>
    /// <remarks>
    /// The search is for the reciprocal temperature, because the logarithm of the pressure is nearly linear in it.
    /// </remarks>
    public double TemperatureAt(double pressure) => 1 / BracketedRoot
        .Brent(
            inverse => Math.Log(PressureAt(1 / inverse) / pressure),
            1 / HighestTemperature,
            1 / LowestTemperature,
            endResidualTolerance: 1e-13)
        .Require($"the sublimation temperature at {pressure} Pa");
}
