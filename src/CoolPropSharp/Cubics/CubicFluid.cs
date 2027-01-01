using CoolPropSharp.Cubics;

namespace CoolPropSharp;

/// <summary>The few numbers that a cubic equation needs to know about a fluid.</summary>
/// <remarks>
/// A fluid never changes. To try other numbers, derive a new one:
/// <code>
/// CubicFluid propane = CubicFluid.Find("Propane") with { VolumeTranslation = 1e-6 };
/// </code>
/// </remarks>
public sealed record CubicFluid
{
    private readonly double _criticalTemperature;
    private readonly double _criticalPressure;
    private readonly double _molarMass;

    /// <summary>The fluids that come with the library, in alphabetical order.</summary>
    public static IReadOnlyList<CubicFluid> All => CubicFluidLibrary.Shipped.Fluids;

    /// <summary>Main name in capitals, for example "PROPANE".</summary>
    public required string Name { get; init; }

    /// <summary>Other names under which the fluid can be found.</summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];

    /// <summary>CAS registry number, or null when it is not known.</summary>
    public string? CasNumber { get; init; }

    /// <summary>In K.</summary>
    public required double CriticalTemperature
    {
        get => _criticalTemperature;
        init => _criticalTemperature = Positive(value, "critical temperature");
    }

    /// <summary>In Pa.</summary>
    public required double CriticalPressure
    {
        get => _criticalPressure;
        init => _criticalPressure = Positive(value, "critical pressure");
    }

    /// <summary>It tells how much the molecules differ from spheres, and how steep the vapour pressure curve is.</summary>
    public required double AcentricFactor { get; init; }

    /// <summary>In kg/mol.</summary>
    public required double MolarMass
    {
        get => _molarMass;
        init => _molarMass = Positive(value, "molar mass");
    }

    /// <summary>How the attraction depends on temperature.</summary>
    public CubicAttraction Attraction { get; init; } = new SoaveAttraction();

    /// <summary>
    /// The volume c in m³/mol that is subtracted from the molar volume of the equation: A. Péneloux, E. Rauzy and R. Frèze,
    /// Fluid Phase Equilib. 8 (1982) 7. It corrects the density of the liquid and does not change the vapour pressure.
    /// </summary>
    public double VolumeTranslation { get; init; }

    /// <summary>
    /// Whether the properties of the ideal gas are known. Without them there is no enthalpy, entropy, heat capacity or speed
    /// of sound.
    /// </summary>
    public bool HasIdealGas => IdealGas is not null;

    /// <summary>The Helmholtz energy of the ideal gas, or null when it is not known.</summary>
    internal CubicIdealGas? IdealGas { get; init; }

    /// <summary>Finds one of the fluids that come with the library.</summary>
    /// <param name="name">Name or alias, in capital or small letters.</param>
    /// <exception cref="UnknownFluidException">There is no such fluid.</exception>
    public static CubicFluid Find(string name) => CubicFluidLibrary.Shipped.Find(name);

    /// <summary>Reads fluids from a text, for use in a <see cref="CubicModel"/>.</summary>
    /// <param name="json">One fluid or a list, in the format of <c>data/cubics/all_cubic_fluids.json</c>.</param>
    /// <exception cref="InvalidFluidDataException">The text cannot be read.</exception>
    public static IReadOnlyList<CubicFluid> Read(string json) => CubicFluidReader.ReadAll(json, "cubic fluid data");

    /// <summary>The name of the fluid.</summary>
    public override string ToString() => Name;

    private static double Positive(double value, string quantity) => value > 0 && double.IsFinite(value)
        ? value
        : throw new ArgumentOutOfRangeException(
            nameof(value), InvariantText.Of($"The {quantity} must be positive, but it is {value}."));
}
