using CoolPropSharp.Incompressible.Fits;

namespace CoolPropSharp.Incompressible;

/// <summary>The content of one file in <c>data/incompressible</c>.</summary>
/// <remarks>
/// A property without a fit is null. Density and heat capacity have an older polynomial fit, a newer Chebyshev fit, or
/// both.
/// </remarks>
internal sealed record LiquidData
{
    /// <summary>Short name, for example "MEG".</summary>
    public required string Name { get; init; }

    /// <summary>For example "Ethylene Glycol - aq", where "aq" stands for a solution in water.</summary>
    public required string Description { get; init; }

    /// <summary>Source of the data, mostly as keys of the BibTeX library of CoolProp.</summary>
    public required string Reference { get; init; }

    /// <summary>What the fraction refers to, or null for a pure liquid.</summary>
    public required CompositionBasis? Basis { get; init; }

    public required double MinimumFraction { get; init; }

    public required double MaximumFraction { get; init; }

    /// <summary>In K.</summary>
    public required double MinimumTemperature { get; init; }

    /// <summary>In K.</summary>
    public required double MaximumTemperature { get; init; }

    /// <summary>In K. The fit of the vapour pressure is valid above this temperature, but not at it.</summary>
    public required double VapourPressureStart { get; init; }

    /// <summary>In kg/m³.</summary>
    public PolynomialFit? PolynomialDensity { get; init; }

    /// <summary>In kg/m³.</summary>
    public ChebyshevFit? ChebyshevDensity { get; init; }

    /// <summary>In J/(kg·K).</summary>
    public PolynomialFit? PolynomialHeatCapacity { get; init; }

    /// <summary>In J/(kg·K).</summary>
    public ChebyshevFit? ChebyshevHeatCapacity { get; init; }

    /// <summary>In Pa·s.</summary>
    public Fit? Viscosity { get; init; }

    /// <summary>In W/(m·K).</summary>
    public Fit? ThermalConductivity { get; init; }

    /// <summary>In Pa.</summary>
    public Fit? VapourPressure { get; init; }

    /// <summary>Freezing temperature in K as a function of the fraction.</summary>
    public Func<double, double>? FreezingTemperature { get; init; }

    public ICaloricFit DensityFit(IncompressibleOptions options) =>
        Choose(PolynomialDensity, ChebyshevDensity, options);

    public ICaloricFit HeatCapacityFit(IncompressibleOptions options) =>
        Choose(PolynomialHeatCapacity, ChebyshevHeatCapacity, options);

    /// <summary>The reader makes sure that there is at least one of the two.</summary>
    private static ICaloricFit Choose(
        PolynomialFit? polynomial, ChebyshevFit? chebyshev, IncompressibleOptions options) =>
        options.PreferChebyshevFits
            ? chebyshev ?? (ICaloricFit)polynomial!
            : polynomial ?? (ICaloricFit)chebyshev!;
}
