namespace CoolPropSharp;

/// <summary>Settings of an <see cref="IncompressibleModel"/>. The defaults are those of CoolProp 8.1.0.</summary>
public sealed record IncompressibleOptions
{
    /// <summary>The usual settings.</summary>
    public static IncompressibleOptions Default { get; } = new();

    /// <summary>
    /// Whether density and heat capacity come from the newer Chebyshev fits. Otherwise they come from the polynomials
    /// of the older releases of CoolProp. For many liquids both are the same curve, for others they are two slightly
    /// different fits to the same data.
    /// </summary>
    public bool PreferChebyshevFits { get; init; } = true;
}
