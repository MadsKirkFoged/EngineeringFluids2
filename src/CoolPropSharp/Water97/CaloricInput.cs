namespace CoolPropSharp.Water97;

/// <summary>
/// Enthalpy or entropy as a known property next to pressure, with the equations that give the temperature.
/// </summary>
/// <remarks>
/// IAPWS R7-97(2012) for regions 1 and 2 and IAPWS SR3-03(2014) for region 3. The temperatures agree with the
/// equations of the regions within 25 mK. The original library uses them without any correction, and so does this one.
/// </remarks>
internal sealed class CaloricInput
{
    private readonly Dictionary<string, BackwardEquation> _temperatures;
    private readonly Func<double, double> _between2bAnd2c;
    private readonly Func<double, double> _between3aAnd3b;

    private CaloricInput(
        Func<UniformWater, double> value,
        Dictionary<string, BackwardEquation> temperatures,
        Func<double, double> between2bAnd2c,
        Func<double, double> between3aAnd3b)
    {
        ValueOf = value;
        _temperatures = temperatures;
        _between2bAnd2c = between2bAnd2c;
        _between3aAnd3b = between3aAnd3b;
    }

    public static CaloricInput Enthalpy { get; } = new(
        water => water.Enthalpy,
        BackwardEquation.ReadTemperatures("temperature-from-pressure-and-enthalpy", "h*"),
        RegionBoundaries.EnthalpyBetween2bAnd2c,
        RegionBoundaries.EnthalpyBetween3aAnd3b);

    public static CaloricInput Entropy { get; } = new(
        water => water.Entropy,
        BackwardEquation.ReadTemperatures("temperature-from-pressure-and-entropy", "s*"),
        _ => RegionBoundaries.EntropyBetween2bAnd2c,
        _ => WaterConstants.CriticalEntropy);

    /// <summary>Reads this property from a state.</summary>
    public Func<UniformWater, double> ValueOf { get; }

    /// <summary>
    /// The part of region 3 a value belongs to: subregion 3a on the liquid side or 3b on the vapour side.
    /// </summary>
    public Side SideOfCriticalPoint(double pressure, double value) =>
        value <= _between3aAnd3b(pressure) ? Side.Liquid : Side.Vapour;

    /// <summary>Returns the temperature in K, within the range of regions 1 to 3.</summary>
    /// <param name="region">Region 1, 2 or 3.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="value">Enthalpy in J/kg or entropy in J/(kg·K).</param>
    /// <remarks>
    /// At the edge of the range the error of an equation can lead beyond it, where the regions have no equation. The
    /// original does not limit the temperature: see 07-B6 in docs/DIFFERENCES.md.
    /// </remarks>
    public double TemperatureIn(Region region, double pressure, double value) => Math.Clamp(
        _temperatures[SubregionOf(region, pressure, value)].At(pressure, value),
        WaterConstants.MinimumTemperature,
        WaterConstants.MaximumTemperature);

    private string SubregionOf(Region region, double pressure, double value) => region switch
    {
        Region.Liquid => "1",
        Region.Vapour when pressure <= RegionBoundaries.MaximumPressureOf2a => "2a",
        Region.Vapour when pressure <= RegionBoundaries.MinimumPressureOf2c => "2b",
        Region.Vapour => value >= _between2bAnd2c(pressure) ? "2b" : "2c",
        Region.NearCritical => SideOfCriticalPoint(pressure, value) == Side.Liquid ? "3a" : "3b",
        _ => throw new ArgumentOutOfRangeException(nameof(region), region, "There is no equation for this region."),
    };
}
