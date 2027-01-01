namespace CoolPropSharp;

/// <summary>
/// An equation of state that can describe every fluid, because it needs only the critical point and the acentric factor. See
/// <see cref="EquationReplacement"/>.
/// </summary>
public enum GeneralisedEquation
{
    /// <summary>The cubic equation of Soave, Redlich and Kwong.</summary>
    SoaveRedlichKwong,

    /// <summary>The cubic equation of Peng and Robinson.</summary>
    PengRobinson,

    /// <summary>
    /// The equation of H. W. Xiang and U. K. Deiters, Chem. Eng. Sci. 63 (2008) 1490. It is more accurate than a cubic one, but
    /// it was made for non-polar and slightly polar fluids. For many fluids with an acentric factor above about 0.35, for example
    /// ethanol, R245fa and the long alkanes, it has two transitions, one after the other, less than 1 % below its critical
    /// temperature. The stable liquid and vapour are returned, and their densities jump there.
    /// </summary>
    XiangDeiters,
}
