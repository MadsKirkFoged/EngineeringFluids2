namespace CoolPropSharp.Water97;

/// <summary>The state for an enthalpy and an entropy.</summary>
/// <remarks>
/// IAPWS SR2-01(2014) and SR4-04(2014). One equation per region gives the pressure. Then the temperature follows from
/// pressure and enthalpy.
/// </remarks>
internal static class EnthalpyEntropyFlash
{
    // Entropies in J/(kg·K) and enthalpies in J/kg at which the regions change. They can be calculated from the equations
    // of regions 1 and 2, which give the same digits. A unit test does that.

    /// <summary>
    /// That of the liquid at 623.15 K and 100 MPa. Up to here the liquid belongs to region 1 at every pressure.
    /// </summary>
    internal const double LowestEntropyOfRegion3 = 3397.782955;

    /// <summary>That of the saturated vapour at 623.15 K. From here on there is an equation for mixtures.</summary>
    internal const double EntropyOfVapourAtRegion3 = 5210.887825;

    // The lowest and highest values on the border between regions 2 and 3.
    internal const double LowestEntropyBetween2And3 = 5048.096828;
    internal const double HighestEntropyBetween2And3 = 5260.578707;
    internal const double LowestEnthalpyBetween2And3 = 2563592.004;
    internal const double HighestEnthalpyBetween2And3 = 2812942.061;

    // Liquid and vapour at the triple point, as in the original. The equations of regions 1 and 2 give -6.2e-5 and
    // 9155.4915 J/(kg·K), 0.612 and 2500910.995 J/kg. The difference only decides which states count as ice.
    private const double EntropyOfLiquidAtTriplePoint = -4.09187776773977e-4;
    private const double EntropyOfVapourAtTriplePoint = 9155.492076509681;
    private const double EnthalpyOfLiquidAtTriplePoint = 0.516837786577998;
    private const double EnthalpyOfVapourAtTriplePoint = 2500910.9532932;

    /// <summary>
    /// In K. Enthalpy and entropy of the result differ from the input by the errors of the published equations. Divided
    /// by the heat capacity these errors are temperatures. In 300 000 random states of all regions, the critical point
    /// included, they were never larger than 0.032 K.
    /// </summary>
    private const double LargestErrorOfTemperature = 0.05;

    private static readonly Dictionary<string, BackwardEquation> s_pressures = BackwardEquation.ReadPressures();

    private static readonly Dictionary<string, BackwardEquation> s_temperatures =
        BackwardEquation.ReadTemperaturesFromEnthalpyAndEntropy();

    private static readonly BackwardEquation s_temperatureOfMixture = s_temperatures["mixture of liquid and vapour"];

    private static readonly BackwardEquation s_temperatureBetween2And3 =
        s_temperatures["boundary between regions 2 and 3"];

    /// <param name="enthalpy">In J/kg.</param>
    /// <param name="entropy">In J/(kg·K).</param>
    /// <exception cref="OutOfRangeException">The formulation has no state with these properties.</exception>
    public static WaterCondition Solve(double enthalpy, double entropy)
    {
        RequireNoIce(enthalpy, entropy);
        return FindMixture(enthalpy, entropy) is { } boiling
            ? WaterCondition.OfBoiling(boiling)
            : SolveSinglePhase(enthalpy, entropy);
    }

    /// <summary>Returns liquid and vapour, or null when the state is a single phase.</summary>
    private static BoilingWater? FindMixture(double enthalpy, double entropy)
    {
        if (entropy < EntropyOfVapourAtRegion3)
        {
            return MixtureSearch.Find(enthalpy, entropy);
        }

        if (entropy >= EntropyOfVapourAtTriplePoint || enthalpy >= SaturationEnthalpy.At(entropy))
        {
            return null;
        }

        double temperature = s_temperatureOfMixture.At(enthalpy, entropy);
        BoilingWater boiling = BoilingWater.At(SaturationLine.PressureAt(temperature), 0);
        return boiling with { Quality = boiling.QualityWhere(water => water.Enthalpy, enthalpy) };
    }

    private static WaterCondition SolveSinglePhase(double enthalpy, double entropy)
    {
        double pressure = LimitPressure(s_pressures[SubregionOf(enthalpy, entropy)].At(enthalpy, entropy))
            ?? throw OutOfRange(enthalpy, entropy);
        WaterCondition condition = PressureCaloricFlash.FromEnthalpy.SolveSinglePhase(pressure, enthalpy);
        UniformWater water = condition.Uniform!;

        // Outside of its region, an equation returns arbitrary values. Then the state does not have the properties it
        // was asked for.
        double enthalpyError = Math.Abs(water.Enthalpy - enthalpy) / water.IsobaricHeatCapacity;
        double entropyError = Math.Abs(water.Entropy - entropy) / water.IsobaricHeatCapacity * water.Temperature;
        return enthalpyError <= LargestErrorOfTemperature && entropyError <= LargestErrorOfTemperature
            ? condition
            : throw OutOfRange(enthalpy, entropy);
    }

    /// <summary>
    /// Returns the name of the subregion of a single phase. From low to high entropy these are liquid, the
    /// surroundings of the critical point, and vapour.
    /// </summary>
    private static string SubregionOf(double h, double s) => s switch
    {
        // Here a line of constant temperature, 623.15 K, separates the regions.
        < LowestEntropyOfRegion3 => "1",
        <= SaturationEnthalpy.EntropyOfLiquidAtRegion3 => h < SaturationEnthalpy.Between1And3At(s) ? "1" : "3a",

        <= WaterConstants.CriticalEntropy => "3a",
        <= LowestEntropyBetween2And3 => "3b",
        <= HighestEntropyBetween2And3 => IsNearCritical(h, s) ? "3b" : "2c",
        <= RegionBoundaries.EntropyBetween2bAnd2c => "2c",
        _ => h > RegionBoundaries.EnthalpyBetween2aAnd2b(s) ? "2b" : "2a",
    };

    /// <summary>
    /// Whether a state belongs to region 3 and not to region 2, in the range of entropy where both exist.
    /// </summary>
    private static bool IsNearCritical(double h, double s) =>
        h < LowestEnthalpyBetween2And3
        || (h <= HighestEnthalpyBetween2And3
            && s_pressures["2c"].At(h, s) > RegionBoundaries.PressureBetween2And3(s_temperatureBetween2And3.At(h, s)));

    /// <summary>
    /// A state at the lowest or the highest pressure may get a pressure slightly out of range because of the error of
    /// the equation. It is moved to the end of the range. A pressure further away gives null.
    /// </summary>
    private static double? LimitPressure(double pressure)
    {
        // The equation of the liquid has an error of 0.6 % at the lowest pressure and of 0.02 % at the highest.
        const double Lowest = WaterConstants.MinimumPressure;
        const double Highest = WaterConstants.MaximumPressure;
        return pressure is >= 0.99 * Lowest and <= 1.0002 * Highest ? Math.Clamp(pressure, Lowest, Highest) : null;
    }

    /// <summary>
    /// Mixtures of liquid and vapour exist only above the triple point. Below its line in the diagram of enthalpy and
    /// entropy there is ice.
    /// </summary>
    private static void RequireNoIce(double enthalpy, double entropy)
    {
        double quality = (entropy - EntropyOfLiquidAtTriplePoint)
            / (EntropyOfVapourAtTriplePoint - EntropyOfLiquidAtTriplePoint);
        double lowest = EnthalpyOfLiquidAtTriplePoint
            + quality * (EnthalpyOfVapourAtTriplePoint - EnthalpyOfLiquidAtTriplePoint);
        if (!double.IsFinite(quality) || (quality is >= 0 and < 1 && enthalpy < lowest))
        {
            throw OutOfRange(enthalpy, entropy);
        }
    }

    private static OutOfRangeException OutOfRange(double enthalpy, double entropy) => new(
        $"The industrial formulation has no state of water with an enthalpy of {enthalpy} J/kg and an entropy of "
        + $"{entropy} J/(kg·K). It is valid from {WaterConstants.MinimumTemperature} K to "
        + $"{WaterConstants.MaximumTemperature} K and from {WaterConstants.MinimumPressure} Pa to "
        + $"{WaterConstants.MaximumPressure} Pa.");
}
