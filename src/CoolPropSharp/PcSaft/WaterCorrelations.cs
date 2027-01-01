namespace CoolPropSharp.PcSaft;

/// <summary>
/// Water changes its structure with temperature. PC-SAFT describes that with a segment diameter that depends on
/// temperature: D. Fuchs, J. Fischer, F. Tumakaka and G. Sadowski, Ind. Eng. Chem. Res. 45 (2006) 6578, and C. Held, L.
/// F. Cameretti and G. Sadowski, Fluid Phase Equilib. 270 (2008) 87.
/// </summary>
internal static class WaterSegment
{
    /// <summary>Lowest temperature of the correlation in K. The equation has been fitted from 273.16 K on.</summary>
    public const double LowestTemperature = 273;

    /// <summary>Highest temperature of the correlation in K.</summary>
    public const double HighestTemperature = 473.16;

    /// <summary>Returns the diameter sigma in angstrom.</summary>
    /// <param name="temperature">In K.</param>
    public static Differentiable DiameterAt(Differentiable temperature) =>
        3.8395
        + 1.2828 * Differentiable.Exp(-0.0074944 * temperature)
        - 1.3939 * Differentiable.Exp(-0.00056029 * temperature);
}

/// <summary>
/// The relative permittivity (dielectric constant) of water at 1 bar: a polynomial fitted by the authors of the
/// original to data of D. G. Archer and P. Wang, J. Phys. Chem. Ref. Data 19 (1990) 371.
/// </summary>
internal static class WaterPermittivity
{
    public const double LowestTemperature = 263.15;
    public const double HighestTemperature = 443.15;

    /// <summary>In K. Below and above it a different polynomial applies. They differ by 2e-4 of the value here.</summary>
    private const double TemperatureBetweenFits = 368.15;

    /// <param name="temperature">In K.</param>
    public static Differentiable At(Differentiable temperature) => temperature.Value <= TemperatureBetweenFits
        ? 7.6555618295e-4 * temperature * temperature - 0.81783881423 * temperature + 254.19616803
        : 5.003272124e-4 * temperature * temperature - 0.6285556029 * temperature + 220.4467027;
}
