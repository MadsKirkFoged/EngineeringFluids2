using static CoolPropSharp.HumidAir.HumidAirConstants;

namespace CoolPropSharp.HumidAir;

/// <summary>The numbers that decide where enthalpy and entropy of humid air are zero.</summary>
/// <remarks>
/// <para>
/// Both are zero for dry air of 0 °C and 101325 Pa, and the part of the water is zero for liquid water at the triple
/// point. The equations of state of air and water have other zeros. So each gas gets the enthalpy and entropy given here
/// at <see cref="Temperature"/>, and an equation of state is only used for differences from there.
/// </para>
/// <para>
/// All numbers are from the source code of CoolProp 8.1.0, which does not say where they come from. Those called "shift"
/// move the zero; the others are the values of the equation of state with its usual zero. That they are right is seen
/// from the published tables of RP-1485, which are reproduced: see <c>PublishedHumidAirTests</c>.
/// </para>
/// </remarks>
internal static class ZeroPoints
{
    /// <summary>
    /// In K. The temperature itself has no influence, as long as the numbers below belong to it. It is 200 °C, one of the
    /// temperatures of the published tables.
    /// </summary>
    private const double Temperature = 473.15;

    // Enthalpies in J/mol.
    private const double EnthalpyOfAir = 13782.240592933371;
    private const double EnthalpyShiftOfAir = -7914.149298;
    private const double EnthalpyOfWater = 51885.582451893446;
    private const double EnthalpyShiftOfWater = -0.01102303806;

    // Entropies in J/(mol·K). That of air belongs to a volume in m³/mol, that of water to the pressure of one atmosphere.
    private const double EntropyOfAir = 212.22365283759311;
    private const double VolumeOfAir = 0.038837605637863169;
    private const double EntropyShiftOfAir = -196.1375815;
    private const double EntropyOfWater = 141.18297895840303;

    /// <summary>
    /// In J/(mol·K). It is added to the entropy of the mixture, whatever its composition, and not to that of one gas. Water
    /// has no shift of its own.
    /// </summary>
    public const double EntropyShiftOfMixture = 0.02366427495;

    public static GasComponent.Convention Air { get; } = new(
        EnthalpyGasConstant: GasConstantOfAir,
        EntropyGasConstant: GasConstantOfAir,
        ReferenceTemperature: Temperature,
        ReferenceDensity: 1 / VolumeOfAir,
        ReferenceEnthalpy: EnthalpyShiftOfAir + EnthalpyOfAir,
        ReferenceEntropy: EntropyShiftOfAir + EntropyOfAir);

    public static GasComponent.Convention Water { get; } = new(
        EnthalpyGasConstant: GasConstant,
        EntropyGasConstant: GasConstantOfWater,
        ReferenceTemperature: Temperature,
        ReferenceDensity: AtmosphericPressure / (GasConstantOfWater * Temperature),
        ReferenceEnthalpy: EnthalpyShiftOfWater + EnthalpyOfWater,
        ReferenceEntropy: EntropyOfWater);
}
