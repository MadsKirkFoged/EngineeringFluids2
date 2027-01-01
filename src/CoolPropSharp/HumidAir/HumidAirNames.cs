using System.Collections.Frozen;
using static CoolPropSharp.HumidAirProperty;

namespace CoolPropSharp.HumidAir;

/// <summary>
/// The names that <c>HAPropsSI</c> knows: the dictionary between text and <see cref="HumidAirProperty"/>. Upper and
/// lower case matter. The names are those of CoolProp 8.1.0.
/// </summary>
internal static class HumidAirNames
{
    private static readonly FrozenDictionary<string, HumidAirProperty> s_properties =
        new Dictionary<HumidAirProperty, string[]>
        {
            [Pressure] = ["P"],
            [DryBulbTemperature] = ["T", "Tdb", "T_db"],
            [WetBulbTemperature] = ["B", "Twb", "T_wb", "WetBulb"],
            [DewPointTemperature] = ["D", "Tdp", "T_dp", "DewPoint"],

            [HumidityRatio] = ["W", "Omega", "HumRat"],
            [WaterMoleFraction] = ["psi_w", "Y"],
            [WaterPartialPressure] = ["P_w"],
            [RelativeHumidity] = ["R", "RH", "RelHum"],

            [VolumePerDryAir] = ["V", "Vda"],
            [VolumePerHumidAir] = ["Vha"],
            [EnthalpyPerDryAir] = ["H", "Hda", "Enthalpy"],
            [EnthalpyPerHumidAir] = ["Hha"],
            [InternalEnergyPerDryAir] = ["U", "Uda", "InternalEnergy"],
            [InternalEnergyPerHumidAir] = ["Uha"],
            [EntropyPerDryAir] = ["S", "Sda", "Entropy"],
            [EntropyPerHumidAir] = ["Sha"],
            [IsobaricHeatCapacityPerDryAir] = ["C", "cp"],
            [IsobaricHeatCapacityPerHumidAir] = ["Cha", "cp_ha"],
            [IsochoricHeatCapacityPerDryAir] = ["CV"],
            [IsochoricHeatCapacityPerHumidAir] = ["CVha", "cv_ha"],

            [CompressibilityFactor] = ["Z"],
            [SpeedOfSound] = ["speed_of_sound"],
            [IsentropicExponent] = ["isentropic_exponent"],
            [Viscosity] = ["M", "Visc", "mu"],
            [ThermalConductivity] = ["K", "k", "Conductivity"],
        }
        .SelectMany(entry => entry.Value.Select(name => (Name: name, Property: entry.Key)))
        .ToFrozenDictionary(entry => entry.Name, entry => entry.Property, StringComparer.Ordinal);

    /// <summary>All names in ordinal order.</summary>
    public static IReadOnlyList<string> All { get; } = [.. s_properties.Keys.Order(StringComparer.Ordinal)];

    /// <exception cref="UnknownPropertyException">There is no property with this name.</exception>
    public static HumidAirProperty Find(string name) => s_properties.TryGetValue(name, out HumidAirProperty property)
        ? property
        : throw new UnknownPropertyException(
            $"Humid air has no property named '{name}'. The names are {string.Join(", ", All)}.");
}
