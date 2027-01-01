namespace CoolPropSharp.Cubics;

/// <summary>
/// The numbers that distinguish one cubic equation from another. All have the form
/// p = R·T/(v - b) - a(T)/((v + Delta1·b)·(v + Delta2·b)).
/// </summary>
/// <remarks>
/// The equation is fitted to the critical point of each fluid: a = OmegaA·(R·Tc)²/pc and b = OmegaB·R·Tc/pc. OmegaA, OmegaB
/// and the critical compressibility factor follow from the condition that the pressure has a horizontal inflection there.
/// </remarks>
internal sealed record CubicForm
{
    private CubicForm()
    {
    }

    /// <summary>G. Soave, Chem. Eng. Sci. 27 (1972) 1197.</summary>
    public static CubicForm SoaveRedlichKwong { get; } = new()
    {
        Name = "Soave-Redlich-Kwong",
        Delta1 = 1,
        Delta2 = 0,
        OmegaA = 0.42748023354034140439, // 1 / (9·(2^(1/3) - 1))
        OmegaB = 0.08664034996495772158, // (2^(1/3) - 1) / 3
        CriticalCompressibility = 1.0 / 3,
        SoaveSlope = acentric => 0.480 + 1.574 * acentric - 0.176 * acentric * acentric,
    };

    /// <summary>D.-Y. Peng and D. B. Robinson, Ind. Eng. Chem. Fundam. 15 (1976) 59.</summary>
    /// <remarks>The formula for the slope is used for all fluids, also for heavy ones.</remarks>
    public static CubicForm PengRobinson { get; } = new()
    {
        Name = "Peng-Robinson",
        Delta1 = 1 + Math.Sqrt(2),
        Delta2 = 1 - Math.Sqrt(2),
        OmegaA = 0.45723552892138218938,
        OmegaB = 0.07779607390388845597,
        CriticalCompressibility = 0.30740130869870384800,
        SoaveSlope = acentric => 0.37464 + 1.54226 * acentric - 0.26992 * acentric * acentric,
    };

    /// <summary>The name, which is also that of the saturation tables in the data.</summary>
    public required string Name { get; init; }

    public required double Delta1 { get; init; }

    public required double Delta2 { get; init; }

    public required double OmegaA { get; init; }

    public required double OmegaB { get; init; }

    /// <summary>p·v/(R·T) at the critical point. It is the same for every fluid.</summary>
    public required double CriticalCompressibility { get; init; }

    /// <summary>The slope m in Soave's formula for a(T) as a function of the acentric factor.</summary>
    public required Func<double, double> SoaveSlope { get; init; }

    public static CubicForm Of(CubicEquation equation) => equation switch
    {
        CubicEquation.SoaveRedlichKwong => SoaveRedlichKwong,
        CubicEquation.PengRobinson => PengRobinson,
        _ => throw new ArgumentOutOfRangeException(nameof(equation)),
    };
}
