namespace CoolPropSharp.Mixtures;

/// <summary>
/// How many times a function is differentiated with respect to mole fractions. Every order costs one more dimension, so ask
/// only for what is needed.
/// </summary>
internal enum CompositionOrder
{
    /// <summary>No derivative. Enough for pressure, enthalpy and the like.</summary>
    None,

    /// <summary>For fugacities.</summary>
    First,

    /// <summary>For Newton steps in phase equilibria, and for the spinodal.</summary>
    Second,

    /// <summary>For critical points.</summary>
    Third,
}
