using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;
using CoolPropSharp.PureFluids;
using CoolPropSharp.Water97;
using static CoolPropSharp.HumidAir.HumidAirConstants;

namespace CoolPropSharp.HumidAir;

/// <summary>
/// The liquid water or ice that humid air can be in contact with. It is ice up to 273.16 K and liquid above.
/// </summary>
/// <remarks>
/// Most properties of water come from the accurate equation of state, IAPWS-95. The industrial formulation IAPWS-IF97 is
/// used where the model wants the boiling pressure or the density of the liquid without a search.
/// </remarks>
/// <param name="water">The accurate equation of state.</param>
/// <param name="uncheckedWater">The same without checks of its range.</param>
internal sealed class CondensedWater(PureFluidModel water, PureFluidModel uncheckedWater)
{
    /// <summary>In K. The search for the temperature of ice goes no further.</summary>
    private const double ColdestIce = 100;

    /// <summary>
    /// Returns the pressure in Pa at which pure water boils, or at which ice sublimates, at a temperature in K.
    /// </summary>
    public double SaturationPressureAt(double temperature) => temperature >= TriplePointTemperature
        ? SaturationLine.PressureAt(temperature)
        : IceState.SublimationPressureAt(temperature);

    /// <summary>The inverse of <see cref="SaturationPressureAt"/>.</summary>
    /// <param name="pressure">In Pa, from 1e-9 Pa to the critical pressure of water.</param>
    public double SaturationTemperatureAt(double pressure)
    {
        if (pressure >= SaturationPressureAt(TriplePointTemperature))
        {
            return SaturationLine.TemperatureAt(pressure);
        }

        return TemperatureOfIceNearEstimate(pressure) ?? BracketedRoot.Brent(
            temperature => Math.Log(SaturationPressureAt(temperature) / pressure), ColdestIce, TriplePointTemperature)
            .Require($"the temperature of ice in equilibrium with vapour of {pressure} Pa");
    }

    /// <summary>
    /// The logarithm of the vapour pressure of ice is nearly a straight line over the inverse temperature, so a few steps along
    /// this line are enough. Returns null if they are not.
    /// </summary>
    private static double? TemperatureOfIceNearEstimate(double pressure)
    {
        const double Slope = -6140; // In K: the heat of sublimation divided by the gas constant.
        double start = 1 / TriplePointTemperature
            + Math.Log(pressure / IceState.SublimationPressureAt(TriplePointTemperature)) / Slope;
        RootResult inverse = RootNearGuess.Secant(
            x => Math.Log(IceState.SublimationPressureAt(1 / x) / pressure),
            start,
            firstStep: 1e-3 * start,
            residualTolerance: 1e-9,
            lowest: 1 / TriplePointTemperature,
            highest: 1 / ColdestIce);
        return inverse.Found ? 1 / inverse.Root : null;
    }

    /// <summary>
    /// Returns the boiling temperature in K of liquid water. Below the triple point, where water would be ice, the
    /// curve is continued.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    public double BoilingTemperatureAt(double pressure) =>
        uncheckedWater.StateAt(Property.Pressure, pressure, Property.MolarQuality, 0).Temperature;

    /// <summary>
    /// Returns the enthalpy in J/kg of water that is condensed at a temperature in K and pressure in Pa.
    /// </summary>
    /// <param name="phase">The result of <see cref="PhaseAt"/> for the same temperature and pressure.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <remarks>
    /// The density of the liquid comes from IF97, but its enthalpy from IAPWS-95. Close to boiling this density can be
    /// a little too small for a liquid. The state then contains some vapour, whose effect is negligible.
    /// </remarks>
    public double EnthalpyOf(CondensedPhase phase, double temperature, double pressure) => phase.MassEnthalpy
        ?? water.StateAt(
            Property.Temperature, temperature,
            Property.MassDensity, IndustrialFormulation.LiquidAt(temperature, pressure).Density).MassEnthalpy;

    /// <summary>Returns what the enhancement factor needs to know about the condensed phase.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">Total pressure in Pa.</param>
    public CondensedPhase PhaseAt(double temperature, double pressure)
    {
        if (temperature <= TriplePointTemperature)
        {
            IceState ice = IceState.At(temperature, pressure);
            return new CondensedPhase(
                IceState.SublimationPressureAt(temperature),
                ice.SpecificVolume * MolarMassOfWater,
                ice.IsothermalCompressibility,
                AirSolubility: 0,
                ice.MassEnthalpy);
        }

        PhasePoint boiling = water.Equations.Saturation.AtTemperature(temperature).Liquid;
        if (pressure < boiling.Pressure)
        {
            // There is no liquid that could be compressed or dissolve air.
            return new CondensedPhase(
                boiling.Pressure, 1 / boiling.Density, Compressibility: 0, AirSolubility: 0, MassEnthalpy: null);
        }

        double density = IndustrialFormulation.LiquidAt(temperature, pressure).Density / water.MolarMass;
        HomogeneousState liquid = water.Equations.Equation.At(temperature, density);
        return new CondensedPhase(
            boiling.Pressure,
            1 / boiling.Density,
            liquid[Property.IsothermalCompressibility],
            AirSolubility.At(temperature, SaturationLine.PressureAt(temperature)),
            density > boiling.Density ? liquid.Enthalpy / water.MolarMass : null);
    }
}

/// <summary>Liquid water or ice at the surface of which humid air is saturated.</summary>
/// <param name="VapourPressure">Of pure water, in Pa.</param>
/// <param name="MolarVolume">In m³/mol.</param>
/// <param name="Compressibility">Relative decrease of volume with pressure, in 1/Pa.</param>
/// <param name="AirSolubility">
/// Mole fraction of dissolved air divided by the partial pressure of the air, in 1/Pa.
/// </param>
/// <param name="MassEnthalpy">
/// In J/kg, or null if it takes a calculation of its own: see <see cref="CondensedWater.EnthalpyOf"/>.
/// </param>
internal readonly record struct CondensedPhase(
    double VapourPressure, double MolarVolume, double Compressibility, double AirSolubility, double? MassEnthalpy);
