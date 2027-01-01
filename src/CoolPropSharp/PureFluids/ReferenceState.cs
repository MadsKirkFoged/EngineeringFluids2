using CoolPropSharp.Data;

namespace CoolPropSharp;

/// <summary>
/// The state at which enthalpy and entropy have agreed values. Only differences of these two have a meaning, so their
/// zero is a matter of convention, and tables of different publishers use different ones.
/// </summary>
/// <seealso cref="PureFluidModel.WithReferenceState"/>
/// <seealso cref="MixtureModel.WithReferenceState"/>
public abstract class ReferenceState
{
    private ReferenceState(string name) => Name = name;

    /// <summary>The convention of the fluid's own data file, or of the files of all components of a mixture.</summary>
    public static ReferenceState Default { get; } = new OriginalReference();

    /// <summary>
    /// The International Institute of Refrigeration: 200 kJ/kg and 1 kJ/(kg·K) for the saturated liquid at 0 °C.
    /// </summary>
    public static ReferenceState Iir { get; } = new SaturatedLiquidReference(
        "IIR", Property.Temperature, 273.15, massEnthalpy: 200_000, massEntropy: 1_000);

    /// <summary>ASHRAE: zero for the saturated liquid at -40 °C.</summary>
    public static ReferenceState Ashrae { get; } = new SaturatedLiquidReference(
        "ASHRAE", Property.Temperature, 233.15, massEnthalpy: 0, massEntropy: 0);

    /// <summary>Zero for the saturated liquid at the normal boiling point, 101325 Pa.</summary>
    public static ReferenceState NormalBoilingPoint { get; } = new SaturatedLiquidReference(
        "NBP", Property.Pressure, 101_325, massEnthalpy: 0, massEntropy: 0);

    /// <summary>Short name of the convention, for example "IIR".</summary>
    public string Name { get; }

    /// <summary>Any state with chosen values.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="molarDensity">In mol/m³.</param>
    /// <param name="molarEnthalpy">Enthalpy at this state in J/mol.</param>
    /// <param name="molarEntropy">Entropy at this state in J/(mol·K).</param>
    /// <exception cref="OutOfRangeException">Enthalpy or entropy is not a finite number.</exception>
    public static ReferenceState Custom(
        double temperature, double molarDensity, double molarEnthalpy, double molarEntropy) =>
        double.IsFinite(molarEnthalpy) && double.IsFinite(molarEntropy)
            ? new CustomReference(temperature, molarDensity, molarEnthalpy, molarEntropy)
            : throw new OutOfRangeException(
                $"The enthalpy {molarEnthalpy} J/mol and the entropy {molarEntropy} J/(mol·K) of a reference state must be finite.");

    /// <inheritdoc/>
    public override string ToString() => Name;

    /// <summary>
    /// Returns how much enthalpy and entropy have to grow per mole of a pure fluid or a mixture, or null to return to the values
    /// of the data file.
    /// </summary>
    /// <exception cref="OutOfRangeException">The fluid has no such state.</exception>
    internal abstract CaloricShift? ShiftFor(FluidModel fluid);

    private sealed class OriginalReference() : ReferenceState("DEF")
    {
        internal override CaloricShift? ShiftFor(FluidModel fluid) => null;
    }

    private sealed class SaturatedLiquidReference(
        string name, Property property, double value, double massEnthalpy, double massEntropy) : ReferenceState(name)
    {
        internal override CaloricShift? ShiftFor(FluidModel fluid)
        {
            FluidState liquid = fluid is MixtureModel mixture ? LiquidOf(mixture) : LiquidOfPure(fluid);
            return new CaloricShift(
                (massEnthalpy - liquid.MassEnthalpy) * fluid.MolarMass,
                (massEntropy - liquid.MassEntropy) * fluid.MolarMass);
        }

        private FluidState LiquidOfPure(FluidModel fluid)
        {
            Property lowest = property == Property.Temperature
                ? Property.TriplePointTemperature
                : Property.TriplePointPressure;
            return fluid.Constant(lowest) <= value
                ? fluid.StateAt(property, value, Property.MolarQuality, 0)
                : throw NotPossible(fluid, $"but the triple point is at {fluid.Constant(lowest)}.");
        }

        /// <remarks>A mixture has no triple point, but its equation has a lowest temperature.</remarks>
        private FluidState LiquidOf(MixtureModel mixture)
        {
            FluidState liquid;
            try
            {
                liquid = mixture.StateAt(property, value, Property.MolarQuality, 0);
            }
            catch (FluidPropertyException reason) when (reason is OutOfRangeException or SolutionNotFoundException)
            {
                throw NotPossible(mixture, $"which was not found. {reason.Message}");
            }

            double lowest = mixture.Constant(Property.MinimumTemperature);
            return liquid.Temperature >= lowest
                ? liquid
                : throw NotPossible(
                    mixture, $"which has {liquid.Temperature} K, but the equations are only valid from {lowest} K.");
        }

        private OutOfRangeException NotPossible(FluidModel fluid, InvariantText reason) => new(
            $"The reference state {Name} cannot be used for {fluid.Name}. It needs a saturated liquid with "
            + $"{property} = {value}, {InvariantText.Of(reason)}");
    }

    private sealed class CustomReference(
        double temperature, double molarDensity, double molarEnthalpy, double molarEntropy) : ReferenceState("custom")
    {
        internal override CaloricShift? ShiftFor(FluidModel fluid)
        {
            FluidState state = fluid.StateAt(
                Property.Temperature, temperature, Property.MolarDensity, molarDensity);
            return new CaloricShift(
                molarEnthalpy - state[Property.MolarEnthalpy],
                molarEntropy - state[Property.MolarEntropy]);
        }
    }
}
