using CoolPropSharp.Data;

namespace CoolPropSharp.Transport;

/// <summary>
/// The surface tension between a liquid and its vapour, a sum of a·(1 - T/Tc)^n. Most of the coefficients come from
/// A. Mulero, I. Cachadina and M. I. Parra, J. Phys. Chem. Ref. Data 41 (2012) 043105; the data file of each fluid
/// names its source.
/// </summary>
internal sealed class SurfaceTensionCurve(SurfaceTensionData data)
{
    /// <summary>Returns the surface tension in N/m.</summary>
    /// <param name="temperature">In K.</param>
    /// <exception cref="OutOfRangeException">There is no surface above the critical temperature.</exception>
    public double At(double temperature) => temperature <= data.CriticalTemperature
        ? data.Rows.At(1 - temperature / data.CriticalTemperature)
        : throw new OutOfRangeException(
            $"The equation for the surface tension ends at its critical temperature of {data.CriticalTemperature} K, "
            + $"but the temperature is {temperature} K.");
}
