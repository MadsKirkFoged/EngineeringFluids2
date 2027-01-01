namespace CoolPropSharp;

/// <summary>Names and identifiers of a fluid. An entry is null when it is not known.</summary>
public sealed record FluidDescription
{
    /// <summary>Main name, for example "Water".</summary>
    public required string Name { get; init; }

    /// <summary>Other names under which the fluid can be loaded.</summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];

    /// <summary>
    /// Whether the fluid is a single substance. False for blends such as air that are treated as one fluid.
    /// </summary>
    public required bool IsPure { get; init; }

    /// <summary>Chemical formula.</summary>
    public string? Formula { get; init; }

    /// <summary>CAS registry number, for example "7732-18-5".</summary>
    public string? CasNumber { get; init; }

    /// <summary>Refrigerant number according to ASHRAE Standard 34, for example "R718".</summary>
    public string? AshraeNumber { get; init; }

    /// <summary>Name of the fluid in REFPROP.</summary>
    public string? RefpropName { get; init; }

    /// <summary>Structure in SMILES notation.</summary>
    public string? Smiles { get; init; }

    /// <summary>International chemical identifier.</summary>
    public string? InChI { get; init; }

    /// <summary>Hashed form of <see cref="InChI"/>.</summary>
    public string? InChIKey { get; init; }

    /// <summary>Number of the fluid in the ChemSpider database.</summary>
    public int? ChemSpiderId { get; init; }

    /// <summary>Where the equations of the fluid were published.</summary>
    public FluidReferences References { get; init; } = new();
}

/// <summary>
/// The publications behind the equations of a fluid, as keys of the BibTeX library of CoolProp, for example
/// "Wagner-JPCRD-2002". An entry is null when there is no equation or its source is not known.
/// </summary>
public sealed record FluidReferences
{
    /// <summary>The equation of state.</summary>
    public string? EquationOfState { get; init; }

    /// <summary>The heat capacity of the ideal gas, where it is not from the source of the equation of state.</summary>
    public string? IdealGasHeatCapacity { get; init; }

    /// <summary>The viscosity.</summary>
    public string? Viscosity { get; init; }

    /// <summary>The thermal conductivity.</summary>
    public string? ThermalConductivity { get; init; }

    /// <summary>The surface tension.</summary>
    public string? SurfaceTension { get; init; }

    /// <summary>The melting line.</summary>
    public string? MeltingLine { get; init; }

    /// <summary>The sublimation line.</summary>
    public string? SublimationLine { get; init; }
}
