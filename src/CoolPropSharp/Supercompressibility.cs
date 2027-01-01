using CoolPropSharp.Mixtures;

namespace CoolPropSharp;

/// <summary>
/// The supercompressibility factor F_pv, by which the flow through an orifice meter is corrected because gas is not ideal.
/// </summary>
/// <remarks>
/// F_pv = sqrt(Z_b / Z). Z is the compressibility factor of the flowing gas and Z_b that at 60 °F and 14.73 psia. Its name in
/// <see cref="CoolProp.PropsSI(string, string, double, string, double, string)"/> is "FPV". For a dense mixture it takes some ten
/// milliseconds to find out whether it is a gas or a liquid.
/// </remarks>
public static class Supercompressibility
{
    private const double PascalPerPsi = 6894.757293168;

    /// <summary>60 °F in K, the temperature to which the factor refers.</summary>
    public const double BaseTemperature = 519.67 / 1.8;

    /// <summary>14.73 psia in Pa, the pressure to which the factor refers.</summary>
    public const double BasePressure = 14.73 * PascalPerPsi;

    /// <summary>The factor of a gas.</summary>
    /// <param name="state">The flowing gas.</param>
    /// <exception cref="OutOfRangeException">The fluid is not a gas, or it would not be one at the base conditions.</exception>
    public static double FactorOf(FluidState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ThrowIfNotGas(state);
        return Math.Sqrt(
            CompressibilityOfGas(state.Model, BaseTemperature, BasePressure) / state[Property.CompressibilityFactor]);
    }

    /// <exception cref="OutOfRangeException">The fluid is not a gas.</exception>
    internal static double CompressibilityOfGas(FluidModel gas, double temperature, double pressure)
    {
        FluidState state = gas.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
        ThrowIfNotGas(state);
        return state[Property.CompressibilityFactor];
    }

    private static void ThrowIfNotGas(FluidState state)
    {
        bool isGas = state.Phase switch
        {
            Phase.TwoPhase or Phase.SupercriticalLiquid => false,
            Phase.Liquid => state is MixtureState && !IsothermalExpansion.LeadsToBoiling(state),
            _ => true,
        };
        if (!isGas)
        {
            throw new OutOfRangeException(
                $"{state.Model.Name} is not a gas at {state.Temperature} K and {state.Pressure} Pa, but {state.Phase}.");
        }
    }
}
