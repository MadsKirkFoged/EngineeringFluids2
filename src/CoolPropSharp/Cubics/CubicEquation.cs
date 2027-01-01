namespace CoolPropSharp;

/// <summary>The cubic equations of state that a <see cref="CubicModel"/> can use.</summary>
public enum CubicEquation
{
    /// <summary>The equation of Redlich and Kwong with the modification of Soave. ("SRK")</summary>
    SoaveRedlichKwong,

    /// <summary>The equation of Peng and Robinson. It has better liquid densities. ("PR")</summary>
    PengRobinson,
}
