using CoolPropSharp.Data.Reading;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Water97;

/// <summary>
/// Region 3: an equation for the Helmholtz energy as a function of density and temperature, phi(delta, tau) = f/(R·T)
/// with delta = rho/rho_c and tau = T_c/T.
/// </summary>
/// <remarks>
/// IAPWS R7-97(2012), equation 28. Near the critical point the density changes so rapidly with pressure that no
/// equation in pressure and temperature can be exact. So the density has to be searched for.
/// </remarks>
internal static class NearCriticalEquation
{
    private static readonly DataNode s_data = WaterCoefficients.Read("region-3");

    /// <summary>The factor of the term ln(delta).</summary>
    private static readonly double s_logarithmicTerm = s_data.Number("n1");

    private static readonly PowerSum s_terms = PowerSum.Read(s_data, "terms");

    /// <summary>Returns the properties at a pressure in Pa.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="side">
    /// The side of the saturation line, needed only for a saturated state. Otherwise the pressure decides.
    /// </param>
    public static UniformWater At(double temperature, double pressure, Side? side = null)
    {
        double density = DensityAt(temperature, pressure, side);
        return AtDensity(temperature, density) with { Pressure = pressure };
    }

    /// <summary>Returns the properties at a density in kg/m³.</summary>
    public static UniformWater AtDensity(double temperature, double density)
    {
        double delta = density / WaterConstants.CriticalDensity;
        double tau = WaterConstants.CriticalTemperature / temperature;
        SumWithDerivatives sum = s_terms.WithDerivativesAt(delta, tau);

        // As for the Gibbs energy, every derivative is multiplied by the variable it was taken for.
        double phi = s_logarithmicTerm * Math.Log(delta) + sum.Value;
        double d = s_logarithmicTerm + delta * sum.X;
        double t = tau * sum.Y;
        double dd = delta * delta * sum.XX - s_logarithmicTerm;
        double dt = delta * tau * sum.XY;
        double tt = tau * tau * sum.YY;

        const double R = WaterConstants.GasConstant;
        double energy = R * temperature;
        double stiffness = 2 * d + dd;
        double expansion = (d - dt) * (d - dt);
        return new UniformWater
        {
            Temperature = temperature,
            Pressure = density * energy * d,
            Density = density,
            Enthalpy = energy * (t + d),
            Entropy = R * (t - phi),
            InternalEnergy = energy * t,
            IsobaricHeatCapacity = R * (expansion / stiffness - tt),
            IsochoricHeatCapacity = -R * tt,
            SpeedOfSound = Math.Sqrt(energy * (stiffness - expansion / tt)),
            DensityPerPressure = 1 / (energy * stiffness),
        };
    }

    /// <summary>
    /// Finds the density. The start value from <see cref="NearCriticalVolume"/> has an error of 0.001 % or so, and it
    /// is on the right side of the saturation line. A few steps of Newton's method give the remaining digits.
    /// </summary>
    private static double DensityAt(double temperature, double pressure, Side? side)
    {
        // The function is about 1e-5, so the density has nine digits then, and the last step doubles their number.
        const double Tolerance = 1e-14;

        double tau = WaterConstants.CriticalTemperature / temperature;
        double factor = WaterConstants.GasConstant * temperature / pressure;

        // The pressure equation p = rho·R·T·(delta·phi_delta), divided by p·rho². This form is nearly a straight line.
        (double Value, double First) Residual(double density)
        {
            double delta = density / WaterConstants.CriticalDensity;
            SumWithDerivatives sum = s_terms.WithDerivativesAt(delta, tau);
            double d = s_logarithmicTerm + delta * sum.X;
            double dd = delta * delta * sum.XX - s_logarithmicTerm;
            return (
                (1 / density - factor * d) / density,
                -(2 / density + factor * dd) / (density * density));
        }

        double start = 1 / NearCriticalVolume.At(temperature, pressure, side);
        return RootNearGuess.Newton(Residual, start, Tolerance)
            .Require($"the density of water at {temperature} K and {pressure} Pa");
    }
}
