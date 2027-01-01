namespace CoolPropSharp.Helmholtz;

/// <content>
/// Properties that are combinations of others. Where possible, they are written without a difference of nearly equal numbers, so that
/// they are also exact in a thin gas, where most of them vanish.
/// </content>
internal sealed partial class HomogeneousState
{
    /// <summary>
    /// The heat capacity T·(ds/dT) in J/(mol·K) on a way along which the pressure changes with the temperature, for example the
    /// saturation curve.
    /// </summary>
    /// <param name="pressureSlope">dp/dT along the way, in Pa/K.</param>
    public double HeatCapacityAlong(double pressureSlope) =>
        IsobaricHeatCapacity - _thermalPressure / (_stiffness * Density) * pressureSlope;

    /// <summary>(dh/dp) at constant temperature in J/(mol·Pa). This is v - T·(dv/dT) at constant pressure.</summary>
    private double IsothermalThrottlingCoefficient =>
        (_residual.Delta + _residual.DeltaDelta + _residual.DeltaTau) / (_stiffness * Density);

    /// <summary>rho·(dp/drho) at constant temperature, in Pa.</summary>
    private double IsothermalBulkModulus => Density * R * Temperature * _stiffness;

    /// <summary>rho·(dp/drho) at constant entropy, in Pa. It is rho·w² with the density in kg/m³.</summary>
    private double IsentropicBulkModulus => Density * R * Temperature * ReducedSpeedOfSoundSquared;

    /// <summary>T·(dp/dT) - p in Pa.</summary>
    private double InternalPressure => -Density * R * Temperature * _residual.DeltaTau;

    /// <summary>cp minus that of the ideal gas, in J/(mol·K).</summary>
    private double ResidualIsobaricHeatCapacity
    {
        get
        {
            // The part cp - cv is R·thermalPressure²/stiffness, and R in the ideal gas.
            double change = _residual.Delta - _residual.DeltaTau;
            double excess = (change * change - 2 * _residual.DeltaTau - _residual.DeltaDelta) / _stiffness;
            return R * (excess - _residual.TauTau);
        }
    }

    /// <summary>In m/s.</summary>
    private double IdealGasSpeedOfSound =>
        Math.Sqrt((1 - 1 / Ideal.TauTau) * R * Temperature / _equation.MolarMass);
}
