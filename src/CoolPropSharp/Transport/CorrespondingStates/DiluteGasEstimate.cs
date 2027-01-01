namespace CoolPropSharp.Transport.CorrespondingStates;

/// <summary>
/// When viscosity and conductivity of a dilute gas come from the simple rule of corresponding states. The exact method
/// finds nothing for many of these gases (04-16.5 in docs/DIFFERENCES.md).
/// </summary>
internal enum DiluteGasEstimate
{
    /// <summary>Where the exact method finds nothing. The properties jump a little where the estimate begins.</summary>
    WhereNeeded,

    /// <summary>Nowhere. The properties are missing where the exact method finds nothing.</summary>
    Never,

    /// <summary>For all dilute gases. The properties of a denser fluid are missing.</summary>
    Always,
}
