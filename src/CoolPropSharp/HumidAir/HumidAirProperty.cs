namespace CoolPropSharp;

/// <summary>
/// Everything that can be asked of humid air. All values are in SI units, and nearly all of them can also be given to
/// define a state.
/// </summary>
/// <remarks>
/// Most tables refer to one kilogram of dry air, because its mass stays the same when water evaporates into the air or
/// condenses. A name ends with <c>PerDryAir</c> or <c>PerHumidAir</c> to say which mass is meant.
/// </remarks>
public enum HumidAirProperty
{
    /// <summary>Total pressure in Pa.</summary>
    Pressure,

    // ---- Temperatures. ----

    /// <summary>Temperature of the air in K, as an ordinary thermometer shows it.</summary>
    DryBulbTemperature,

    /// <summary>Temperature in K of water that evaporates into the air without heat from outside.</summary>
    WetBulbTemperature,

    /// <summary>Temperature in K at which the first dew or frost appears when the air is cooled.</summary>
    DewPointTemperature,

    // ---- Amount of water. ----

    /// <summary>Mass of water divided by mass of dry air, in kg/kg.</summary>
    HumidityRatio,

    /// <summary>Amount of water divided by total amount, in mol/mol.</summary>
    WaterMoleFraction,

    /// <summary>Total pressure times <see cref="WaterMoleFraction"/>, in Pa.</summary>
    WaterPartialPressure,

    /// <summary>
    /// Water mole fraction divided by that of saturated air of the same temperature and pressure: from 0 to 1.
    /// </summary>
    RelativeHumidity,

    // ---- Thermodynamic properties. ----

    /// <summary>Volume in m³ per kg of dry air.</summary>
    VolumePerDryAir,

    /// <summary>Volume in m³ per kg of humid air. Its inverse is the density.</summary>
    VolumePerHumidAir,

    /// <summary>Enthalpy in J per kg of dry air.</summary>
    EnthalpyPerDryAir,

    /// <summary>Enthalpy in J per kg of humid air.</summary>
    EnthalpyPerHumidAir,

    /// <summary>Internal energy in J per kg of dry air.</summary>
    InternalEnergyPerDryAir,

    /// <summary>Internal energy in J per kg of humid air.</summary>
    InternalEnergyPerHumidAir,

    /// <summary>Entropy in J/K per kg of dry air.</summary>
    EntropyPerDryAir,

    /// <summary>Entropy in J/K per kg of humid air.</summary>
    EntropyPerHumidAir,

    /// <summary>Heat capacity at constant pressure in J/K per kg of dry air.</summary>
    IsobaricHeatCapacityPerDryAir,

    /// <summary>Heat capacity at constant pressure in J/K per kg of humid air.</summary>
    IsobaricHeatCapacityPerHumidAir,

    /// <summary>Heat capacity at constant volume in J/K per kg of dry air.</summary>
    IsochoricHeatCapacityPerDryAir,

    /// <summary>Heat capacity at constant volume in J/K per kg of humid air.</summary>
    IsochoricHeatCapacityPerHumidAir,

    /// <summary>Compressibility factor Z = p·v / (R·T).</summary>
    CompressibilityFactor,

    /// <summary>Speed of sound in m/s.</summary>
    SpeedOfSound,

    /// <summary>Exponent k of p·v^k = constant for a small change at constant entropy.</summary>
    IsentropicExponent,

    // ---- Transport properties. ----

    /// <summary>Dynamic viscosity in Pa·s.</summary>
    Viscosity,

    /// <summary>Thermal conductivity in W/(m·K).</summary>
    ThermalConductivity,
}
