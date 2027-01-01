namespace CoolPropSharp.Water97;

/// <summary>Water of a single phase at one condition. All amounts are per kilogram.</summary>
internal sealed record UniformWater
{
    /// <summary>In K.</summary>
    public required double Temperature { get; init; }

    /// <summary>In Pa.</summary>
    public required double Pressure { get; init; }

    /// <summary>In kg/m³.</summary>
    public required double Density { get; init; }

    /// <summary>In J/kg.</summary>
    public required double Enthalpy { get; init; }

    /// <summary>In J/(kg·K).</summary>
    public required double Entropy { get; init; }

    /// <summary>In J/kg.</summary>
    public required double InternalEnergy { get; init; }

    /// <summary>At constant pressure, in J/(kg·K).</summary>
    public required double IsobaricHeatCapacity { get; init; }

    /// <summary>At constant volume, in J/(kg·K).</summary>
    public required double IsochoricHeatCapacity { get; init; }

    /// <summary>In m/s.</summary>
    public required double SpeedOfSound { get; init; }

    /// <summary>Derivative of density with respect to pressure at constant temperature, in kg/(m³·Pa).</summary>
    public required double DensityPerPressure { get; init; }

    /// <summary>Relative decrease of volume with pressure at constant temperature, in 1/Pa.</summary>
    public double IsothermalCompressibility => DensityPerPressure / Density;
}
