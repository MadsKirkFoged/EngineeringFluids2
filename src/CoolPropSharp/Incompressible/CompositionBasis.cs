namespace CoolPropSharp;

/// <summary>What the fraction of an incompressible solution refers to. The source of the data decides it.</summary>
public enum CompositionBasis
{
    /// <summary>Mass of the dissolved substance per mass of the solution.</summary>
    Mass,

    /// <summary>Volume of the added substance per volume of the solution.</summary>
    Volume,

    /// <summary>Amount of the dissolved substance per amount of the solution, in mol/mol.</summary>
    Mole,
}
