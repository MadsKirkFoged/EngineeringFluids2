namespace CoolPropSharp.Water97;

/// <summary>
/// The parts of the pressure-temperature plane in which the formulation has different equations. The numbers are those
/// of IAPWS R7-97(2012), figure 1.
/// </summary>
internal enum Region
{
    /// <summary>Liquid up to 623.15 K.</summary>
    Liquid = 1,

    /// <summary>Vapour and hot gas up to 1073.15 K.</summary>
    Vapour = 2,

    /// <summary>The surroundings of the critical point, and dense hot fluid.</summary>
    NearCritical = 3,

    /// <summary>Liquid and vapour in equilibrium.</summary>
    Boiling = 4,

    /// <summary>Gas from 1073.15 K to 2273.15 K.</summary>
    HotGas = 5,
}

/// <summary>The side of the saturation line on which a state lies.</summary>
internal enum Side
{
    Liquid,
    Vapour,
}
