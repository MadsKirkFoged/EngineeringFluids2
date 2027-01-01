namespace ReferenceComparison.Suites;

/// <summary>
/// Every combination of two properties that the original accepts as input, including those it lists but cannot solve.
/// Source: table 6 of docs/behaviour/05-high-level-api.md.
/// </summary>
internal static class InputPairs
{
    /// <summary>Pairs that identify a state in one phase as well as in two.</summary>
    public static readonly (string First, string Second)[] WithoutQuality =
    [
        ("Dmass", "T"), ("Dmolar", "T"),
        ("Hmolar", "T"), ("Hmass", "T"), ("Smolar", "T"), ("Smass", "T"), ("T", "Umolar"), ("T", "Umass"),
        ("Dmass", "P"), ("Dmolar", "P"),
        ("Hmass", "P"), ("Hmolar", "P"), ("P", "Smass"), ("P", "Smolar"), ("P", "Umass"), ("P", "Umolar"),
        ("Hmass", "Smass"), ("Hmolar", "Smolar"), ("Smass", "Umass"), ("Smolar", "Umolar"),
        ("Dmass", "Hmass"), ("Dmolar", "Hmolar"), ("Dmass", "Smass"), ("Dmolar", "Smolar"),
        ("Dmass", "Umass"), ("Dmolar", "Umolar"),
    ];

    /// <summary>
    /// Pressure and temperature identify a state in one phase only. Where two phases meet, the last digit of the
    /// inputs decides about the phase, so asking there would test nothing.
    /// </summary>
    public static readonly (string First, string Second) PressureTemperature = ("P", "T");

    /// <summary>Pairs for states with a vapour quality.</summary>
    public static readonly (string First, string Second)[] WithQuality =
    [
        ("Q", "T"), ("Qmass", "T"), ("P", "Q"), ("P", "Qmass"),
        ("Q", "Smolar"), ("Qmass", "Smolar"), ("Q", "Smass"), ("Qmass", "Smass"),
        ("Hmolar", "Q"), ("Hmolar", "Qmass"), ("Hmass", "Q"), ("Hmass", "Qmass"),
        ("Dmolar", "Q"), ("Dmolar", "Qmass"), ("Dmass", "Q"), ("Dmass", "Qmass"),
    ];
}
