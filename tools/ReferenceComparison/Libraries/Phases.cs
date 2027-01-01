namespace ReferenceComparison.Libraries;

/// <summary>The numbers by which the output "Phase" names a phase.</summary>
internal static class Phases
{
    public const double Liquid = 0;
    public const double Supercritical = 1;
    public const double SupercriticalGas = 2;
    public const double SupercriticalLiquid = 3;
    public const double CriticalPoint = 4;
    public const double Gas = 5;
    public const double TwoPhase = 6;

    /// <summary>The number for a phase that was imposed by its name.</summary>
    public static double NumberOf(string imposedPhase) => imposedPhase switch
    {
        "liquid" => Liquid,
        "supercritical" => Supercritical,
        "supercritical_gas" => SupercriticalGas,
        "supercritical_liquid" => SupercriticalLiquid,
        "gas" => Gas,
        "twophase" => TwoPhase,
        _ => throw new ArgumentException($"There is no phase '{imposedPhase}'.", nameof(imposedPhase)),
    };

    /// <summary>
    /// The name for imposing a uniform phase. Null for a mixture of liquid and vapour and for the critical point.
    /// </summary>
    public static string? NameOf(double? number) => number switch
    {
        Liquid => "liquid",
        Supercritical => "supercritical",
        SupercriticalGas => "supercritical_gas",
        SupercriticalLiquid => "supercritical_liquid",
        Gas => "gas",
        _ => null,
    };
}
