namespace CoolPropSharp.Water97;

/// <summary>The result of a flash: everything that is needed to give the properties of a state.</summary>
internal sealed record WaterCondition
{
    /// <summary>In K.</summary>
    public required double Temperature { get; init; }

    /// <summary>In Pa.</summary>
    public required double Pressure { get; init; }

    public required Phase Phase { get; init; }

    /// <summary>The fluid, or null when liquid and vapour are both present.</summary>
    public required UniformWater? Uniform { get; init; }

    /// <summary>Liquid and vapour, or null for a single phase.</summary>
    public BoilingWater? Boiling { get; init; }

    /// <summary>In J/kg.</summary>
    public required double Enthalpy { get; init; }

    /// <summary>In J/(kg·K).</summary>
    public required double Entropy { get; init; }

    public static WaterCondition OfSinglePhase(UniformWater water, Phase phase) => new()
    {
        Temperature = water.Temperature,
        Pressure = water.Pressure,
        Phase = phase,
        Uniform = water,
        Enthalpy = water.Enthalpy,
        Entropy = water.Entropy,
    };

    public static WaterCondition OfBoiling(BoilingWater boiling) => new()
    {
        Temperature = boiling.Liquid.Temperature,
        Pressure = boiling.Liquid.Pressure,
        Phase = Phase.TwoPhase,
        Uniform = boiling.OnlyPhase,
        Boiling = boiling,
        Enthalpy = boiling.Total(water => water.Enthalpy),
        Entropy = boiling.Total(water => water.Entropy),
    };
}
