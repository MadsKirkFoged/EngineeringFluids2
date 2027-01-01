using ReferenceComparison.Libraries;

namespace ReferenceComparison.Sampling;

/// <summary>
/// A fluid with the limits and natural sizes that sampling and tolerances depend on, all from the original.
/// </summary>
internal sealed record FluidUnderTest
{
    public required string Name { get; init; }

    /// <summary>
    /// A blend treated as one fluid, such as air or R410A. Boiling and dew pressure differ, and the original solves
    /// its saturation states in another, weaker way.
    /// </summary>
    public required bool IsPseudoPure { get; init; }

    /// <summary>In kg/mol.</summary>
    public required double MolarMass { get; init; }

    /// <summary>In J/(mol K).</summary>
    public required double GasConstant { get; init; }

    /// <summary>In K.</summary>
    public required double CriticalTemperature { get; init; }

    /// <summary>In Pa.</summary>
    public required double CriticalPressure { get; init; }

    /// <summary>In mol/m3.</summary>
    public required double CriticalMolarDensity { get; init; }

    /// <summary>In K. For most fluids this is the triple point.</summary>
    public required double MinimumTemperature { get; init; }

    /// <summary>In K.</summary>
    public required double MaximumTemperature { get; init; }

    /// <summary>In Pa.</summary>
    public required double MaximumPressure { get; init; }

    /// <exception cref="OriginalCoolPropException">
    /// The original does not know the fluid or one of these limits.
    /// </exception>
    public static FluidUnderTest Load(string name)
    {
        double Constant(string output) => OriginalCoolProp.Props1SI(name, output);

        return new FluidUnderTest
        {
            Name = name,
            IsPseudoPure = OriginalCoolProp.FluidInformation(name, "pure") == "false",
            MolarMass = Constant("molar_mass"),
            GasConstant = Constant("gas_constant"),
            CriticalTemperature = Constant("T_critical"),
            CriticalPressure = Constant("p_critical"),
            CriticalMolarDensity = Constant("rhomolar_critical"),
            MinimumTemperature = Constant("T_min"),
            MaximumTemperature = Constant("T_max"),
            MaximumPressure = Constant("P_max"),
        };
    }
}
