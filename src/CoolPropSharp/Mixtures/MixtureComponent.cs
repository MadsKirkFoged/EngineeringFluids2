namespace CoolPropSharp.Mixtures;

/// <summary>
/// What the solvers need to know about a component besides the equations: enough for a first guess of its boiling point and
/// its density.
/// </summary>
internal sealed record MixtureComponent
{
    public required string Name { get; init; }

    /// <summary>In kg/mol.</summary>
    public required double MolarMass { get; init; }

    /// <summary>In K.</summary>
    public required double CriticalTemperature { get; init; }

    /// <summary>In Pa.</summary>
    public required double CriticalPressure { get; init; }

    /// <summary>In mol/m³.</summary>
    public required double CriticalDensity { get; init; }

    public required double AcentricFactor { get; init; }

    /// <summary>In K, or null when the average over the components is no useful estimate for the mixture, or not known.</summary>
    public double? TripleTemperature { get; init; }

    /// <summary>In Pa, or null for the same reasons.</summary>
    public double? TriplePressure { get; init; }
}
