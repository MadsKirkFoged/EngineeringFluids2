namespace CoolPropSharp;

/// <summary>
/// The phase of a fluid. The numbers equal those of the original CoolProp, because "Phase" can be requested
/// as a number through <c>PropsSI</c>.
/// </summary>
public enum Phase
{
    /// <summary>Liquid below the critical temperature and pressure.</summary>
    Liquid = 0,

    /// <summary>Above both the critical temperature and the critical pressure.</summary>
    Supercritical = 1,

    /// <summary>Above the critical temperature, but not above the critical pressure.</summary>
    SupercriticalGas = 2,

    /// <summary>Above the critical pressure, but not above the critical temperature.</summary>
    SupercriticalLiquid = 3,

    /// <summary>Exactly at the critical point.</summary>
    CriticalPoint = 4,

    /// <summary>Gas below the critical temperature and pressure.</summary>
    Gas = 5,

    /// <summary>Liquid and vapour in equilibrium, including saturated liquid and saturated vapour.</summary>
    TwoPhase = 6,
}
