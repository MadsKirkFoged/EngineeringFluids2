namespace CoolPropSharp.Tables.Grids;

/// <summary>
/// The side of the saturation curve on which a state lies. Values from the other side must not be used for it, because the
/// properties jump there.
/// </summary>
internal enum FluidSide
{
    /// <summary>Above the critical pressure or temperature, where nothing jumps.</summary>
    Any,

    /// <summary>The denser side.</summary>
    Liquid,

    /// <summary>The thinner side.</summary>
    Gas,
}
