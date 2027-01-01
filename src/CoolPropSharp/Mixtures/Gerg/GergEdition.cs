namespace CoolPropSharp;

/// <summary>The editions of the GERG equation for natural gases, and a variant of the newer one.</summary>
public enum GergEdition
{
    /// <summary>
    /// 18 components. O. Kunz, R. Klimeck, W. Wagner and M. Jaeschke, GERG Technical Monograph 15 (2007).
    /// </summary>
    Gerg2004,

    /// <summary>
    /// 21 components: hydrogen sulfide, n-nonane and n-decane are new, carbon monoxide and isopentane were revised.
    /// O. Kunz and W. Wagner, J. Chem. Eng. Data 57 (2012) 3032. It is the standard ISO 20765-2.
    /// </summary>
    Gerg2008,

    /// <summary>
    /// EOS-LNG: GERG-2008 with other parameters for methane with n-butane, isobutane, n-pentane and isopentane. It is more accurate for
    /// the density of liquefied natural gases. M. Thol et al., J. Phys. Chem. Ref. Data 48 (2019) 033102.
    /// </summary>
    EosLng,
}
