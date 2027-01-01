namespace CoolPropSharp.Water97;

/// <summary>The state for a pressure and either enthalpy or entropy.</summary>
/// <param name="known">The property that is given.</param>
/// <param name="other">The other one of enthalpy and entropy.</param>
/// <remarks>
/// A single phase has two temperatures here. The published equation gives the first one, which may be up to 25 mK on the
/// wrong side of the saturation line. The second one is moved back to the right side, and is the temperature of the
/// state. As in the original, only the other property is taken at the first temperature. Next to the saturation line it
/// therefore differs from that at the temperature of the state: up to 21.5 MPa by at most 0.34 J/(kg·K) or 220 J/kg, but
/// by more close to the critical pressure.
/// </remarks>
internal sealed class PressureCaloricFlash(CaloricInput known, CaloricInput other)
{
    /// <summary>
    /// The error of a backward equation can move the temperature to the wrong side of the saturation line, where the
    /// density is completely different. So the temperature of a single phase stays this far away from it, in K.
    /// </summary>
    private const double DistanceFromSaturation = 1e-6;

    /// <summary>
    /// In Pa. Up to here the entropy that the original gives for a mixture is wrong by less than 0.2 J/(kg·K), and the
    /// enthalpy by less than 200 J/kg. Above, the errors grow to 1800 J/(kg·K) and 1e9 J/kg.
    /// </summary>
    private const double HighestPressureOfOriginalMixture = 21.9e6;

    public static PressureCaloricFlash FromEnthalpy { get; } = new(CaloricInput.Enthalpy, CaloricInput.Entropy);

    public static PressureCaloricFlash FromEntropy { get; } = new(CaloricInput.Entropy, CaloricInput.Enthalpy);

    /// <param name="pressure">In Pa.</param>
    /// <param name="value">Enthalpy in J/kg or entropy in J/(kg·K).</param>
    /// <exception cref="OutOfRangeException">The formulation has no state with these properties.</exception>
    public WaterCondition Solve(double pressure, double value)
    {
        IndustrialFormulation.RequirePressureInRange(pressure);

        BoilingWater? boiling = BoilingAt(pressure);
        if (boiling is not null && IsMixture(boiling, value))
        {
            boiling = boiling with { Quality = boiling.QualityWhere(known.ValueOf, value) };
            return WithOther(WaterCondition.OfBoiling(boiling), OtherOfMixture(boiling));
        }

        Location found = Locate(pressure, value, boiling);
        RequireInRange(pressure, value, found.Region);
        WaterCondition condition = ConditionAt(found.Temperature, pressure);

        // Mostly the temperature needed no correction. Then the first temperature has the same state, unless a border between two
        // regions leads to another equation. Region 3 also needs to know the side, so its equation is evaluated again.
        bool isSameState = found.Temperature == found.UncorrectedTemperature
            && found.Region != Region.NearCritical
            && found.Region == IndustrialFormulation.RegionAt(found.Temperature, pressure);
        return isSameState ? condition : WithOther(condition, other.ValueOf(IndustrialFormulation.InRegion(
            found.Region, found.UncorrectedTemperature, pressure, known.SideOfCriticalPoint(pressure, value))));
    }

    /// <summary>Finds a state that is known to be a single phase. The pressure may have a small error.</summary>
    /// <remarks>Enthalpy and entropy of the result are those at its pressure and temperature.</remarks>
    public WaterCondition SolveSinglePhase(double pressure, double value)
    {
        BoilingWater? boiling = BoilingAt(pressure);
        Location found = Locate(pressure, value, boiling);
        if (boiling is null || !IsMixture(boiling, value))
        {
            return ConditionAt(found.Temperature, pressure);
        }

        // Only the error of the pressure has led to a mixture. So the pressure is moved back to the right side.
        const double Margin = 1e-9;
        double temperature = found.UncorrectedTemperature;
        double saturation = SaturationLine.PressureAt(Math.Min(temperature, WaterConstants.CriticalTemperature));
        pressure = found.Side == Side.Liquid
            ? Math.Max(pressure, saturation * (1 + Margin))
            : Math.Min(pressure, saturation * (1 - Margin));
        return ConditionAt(temperature, pressure);
    }

    /// <summary>Where a single phase was found.</summary>
    /// <param name="Region">Region 1, 2 or 3.</param>
    /// <param name="Side">The side of the saturation line. It has no meaning above the critical pressure.</param>
    /// <param name="UncorrectedTemperature">The result of the published equation in K.</param>
    /// <param name="Temperature">The same on the right side of the saturation line.</param>
    private readonly record struct Location(
        Region Region, Side Side, double UncorrectedTemperature, double Temperature);

    private Location Locate(double pressure, double value, BoilingWater? boiling)
    {
        Side side = boiling is null ? Side.Vapour : SideOf(boiling, value);
        Region region = RegionOf(pressure, value, side);
        double uncorrected = known.TemperatureIn(region, pressure, value);

        // At exactly the critical pressure the original does not correct the temperature. There is nothing to gain,
        // because the density changes steadily with the temperature.
        double temperature = boiling is null || pressure == WaterConstants.CriticalPressure ? uncorrected
            : side == Side.Liquid ? Math.Min(uncorrected, boiling.Liquid.Temperature - DistanceFromSaturation)
            : Math.Max(uncorrected, boiling.Liquid.Temperature + DistanceFromSaturation);
        return new Location(region, side, uncorrected, temperature);
    }

    /// <summary>Returns liquid and vapour at a pressure in Pa, or null above the critical pressure.</summary>
    private static BoilingWater? BoilingAt(double pressure) =>
        pressure <= WaterConstants.CriticalPressure ? BoilingWater.At(pressure, 0) : null;

    private bool IsMixture(BoilingWater boiling, double value) =>
        value >= known.ValueOf(boiling.Liquid) && value <= known.ValueOf(boiling.Vapour);

    private Side SideOf(BoilingWater boiling, double value) =>
        boiling.QualityWhere(known.ValueOf, value) < 0.5 ? Side.Liquid : Side.Vapour;

    /// <param name="pressure">In Pa.</param>
    /// <param name="value">That of a single phase.</param>
    /// <param name="region">Region 1, 2 or 3, as <see cref="RegionOf"/> gives it for the same numbers.</param>
    private void RequireInRange(double pressure, double value, Region region)
    {
        double Lowest() => known.ValueOf(IndustrialFormulation.LiquidAt(WaterConstants.MinimumTemperature, pressure));
        double Highest() => known.ValueOf(IndustrialFormulation.VapourAt(WaterConstants.MaximumTemperature, pressure));

        // Liquid can only be too cold, vapour only too hot, and region 3 lies between them. So both limits are rarely needed.
        bool isInRange = region switch
        {
            Region.Liquid => value >= Lowest(),
            Region.Vapour => value <= Highest(),
            _ => true,
        };
        if (isInRange)
        {
            return;
        }

        // A state at an end of the range is accepted although its value may contain a rounding error.
        const double Rounding = 1e-12;
        double lowest = Lowest();
        double highest = Highest();
        double margin = Rounding * highest;
        if (value < lowest - margin || value > highest + margin)
        {
            string name = known == CaloricInput.Enthalpy ? "enthalpy" : "entropy";
            string unit = known == CaloricInput.Enthalpy ? "J/kg" : "J/(kg·K)";
            throw new OutOfRangeException(
                $"At {pressure} Pa the {name} of water is from {lowest} {unit} to {highest} {unit} in the range of the "
                + $"equations, {WaterConstants.MinimumTemperature} K to {WaterConstants.MaximumTemperature} K. The "
                + $"value {value} {unit} is outside.");
        }
    }

    /// <summary>
    /// Compares the value with those on the borders of region 3. Below the pressures of this region, liquid and vapour
    /// have one region each.
    /// </summary>
    private Region RegionOf(double pressure, double value, Side side)
    {
        if (pressure <= WaterConstants.MinimumPressureOfNearCritical)
        {
            return side == Side.Liquid ? Region.Liquid : Region.Vapour;
        }

        UniformWater endOfLiquid = IndustrialFormulation.LiquidAt(
            WaterConstants.MinimumTemperatureOfNearCritical, pressure);
        if (value <= known.ValueOf(endOfLiquid))
        {
            return Region.Liquid;
        }

        UniformWater startOfVapour = IndustrialFormulation.VapourAt(
            RegionBoundaries.TemperatureBetween2And3(pressure), pressure);
        return value >= known.ValueOf(startOfVapour) ? Region.Vapour : Region.NearCritical;
    }

    private static WaterCondition ConditionAt(double temperature, double pressure)
    {
        bool isLiquid = pressure <= WaterConstants.CriticalPressure
            && temperature < SaturationLine.TemperatureAt(pressure);
        return WaterCondition.OfSinglePhase(
            IndustrialFormulation.At(temperature, pressure),
            WaterPhases.At(temperature, pressure, isLiquid ? Side.Liquid : Side.Vapour));
    }

    /// <summary>
    /// Returns entropy from enthalpy, or the reverse, for a mixture. The original takes the values of liquid and vapour
    /// not at the boiling temperature but at the temperatures from the backward equations, which differ by up to 25 mK.
    /// Close to the critical pressure this makes the result useless, so there the boiling temperature is taken. See
    /// 07-B10.1 in docs/DIFFERENCES.md.
    /// </summary>
    private double OtherOfMixture(BoilingWater boiling)
    {
        if (boiling.Liquid.Pressure > HighestPressureOfOriginalMixture)
        {
            return boiling.Total(other.ValueOf);
        }

        double ValueFor(UniformWater saturated, Side side)
        {
            Region region = IndustrialFormulation.SaturatedRegionAt(saturated.Pressure, side);
            double temperature = known.TemperatureIn(region, saturated.Pressure, known.ValueOf(saturated));
            return other.ValueOf(IndustrialFormulation.InRegion(region, temperature, saturated.Pressure, side));
        }

        return (1 - boiling.Quality) * ValueFor(boiling.Liquid, Side.Liquid)
            + boiling.Quality * ValueFor(boiling.Vapour, Side.Vapour);
    }

    private WaterCondition WithOther(WaterCondition condition, double value) => other == CaloricInput.Entropy
        ? condition with { Entropy = value }
        : condition with { Enthalpy = value };
}
