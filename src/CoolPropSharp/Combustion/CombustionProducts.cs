using CoolPropSharp.Data;

namespace CoolPropSharp.Combustion;

/// <summary>Enthalpies in J/mol of oxygen and of what a fuel becomes when it burns completely.</summary>
/// <param name="CarbonDioxide">As an ideal gas.</param>
/// <param name="WaterVapour">As an ideal gas.</param>
/// <param name="LiquidWater">At 101325 Pa.</param>
/// <param name="SulfurDioxide">As an ideal gas.</param>
/// <param name="Nitrogen">As an ideal gas.</param>
/// <param name="Oxygen">As an ideal gas.</param>
internal sealed record CombustionProducts(
    double CarbonDioxide, double WaterVapour, double LiquidWater, double SulfurDioxide, double Nitrogen, double Oxygen)
{
    private const double StandardPressure = 101325;

    private static readonly IdealGasEnthalpy s_carbonDioxide = Compound("CarbonDioxide");
    private static readonly IdealGasEnthalpy s_water = Compound("Water");
    private static readonly IdealGasEnthalpy s_sulfurDioxide = Compound("SulfurDioxide");
    private static readonly IdealGasEnthalpy s_nitrogen = Compound("Nitrogen");
    private static readonly IdealGasEnthalpy s_oxygen = Compound("Oxygen");

    /// <summary>At 0 °C, liquid water at atmospheric pressure is slightly below the triple point.</summary>
    private static readonly PureFluidModel s_realWater = new(
        FluidLibrary.Shipped.Find("Water"), PureFluidOptions.Default with { CheckLimits = false }, FluidLibrary.Shipped);

    /// <param name="temperature">In K, at which water can be liquid.</param>
    public static CombustionProducts At(double temperature)
    {
        double vapour = s_water.At(temperature);
        return new CombustionProducts(
            s_carbonDioxide.At(temperature),
            vapour,
            vapour - EnthalpyOfCondensation(temperature),
            s_sulfurDioxide.At(temperature),
            s_nitrogen.At(temperature),
            s_oxygen.At(temperature));
    }

    /// <summary>The enthalpy of water as an ideal gas minus that of the liquid, both from one equation of state.</summary>
    private static double EnthalpyOfCondensation(double temperature)
    {
        FluidState liquid = s_realWater.StateAt(
            Property.Temperature, temperature, Property.Pressure, StandardPressure, Phase.Liquid);
        return liquid[Property.IdealGasMolarEnthalpy] - liquid[Property.MolarEnthalpy];
    }

    private static IdealGasEnthalpy Compound(string name)
    {
        FluidData fluid = FluidLibrary.Shipped.Find(name);
        return new IdealGasEnthalpy(fluid, fluid.FormationEnthalpy!.Value);
    }
}
