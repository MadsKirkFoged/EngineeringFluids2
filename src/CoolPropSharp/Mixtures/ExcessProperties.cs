namespace CoolPropSharp;

/// <summary>
/// How much the properties of a mixture differ from those of an ideal mixture at the same temperature and pressure.
/// </summary>
/// <remarks>
/// <para>
/// In an ideal mixture the components do not notice that their neighbours are other molecules. Its volume and energy are the
/// sums over the pure components, and only the entropy rises, by -R·sum x_i·ln x_i. The excess enthalpy is therefore the heat
/// that is needed to mix the components, and the excess volume the change of volume.
/// </para>
/// <para>
/// Each pure component has the phase that is stable at the temperature and pressure of the mixture, which may be another one
/// than that of the mixture. A gas dissolved in a liquid then has an excess enthalpy that contains its condensation.
/// </para>
/// <para>
/// In a <see cref="MultiFluidModel"/> the mixture has another gas constant than each component, as in the original. For a gas at
/// low pressure this difference is larger than the effect of mixing, above all in the volume. Use
/// <see cref="MixtureOptions.UseUniversalGasConstant"/> = false there. All other models have only one gas constant.
/// </para>
/// </remarks>
public sealed class ExcessProperties
{
    private readonly MixtureState _mixture;
    private readonly (double Fraction, FluidState State)[] _pure;

    /// <summary>sum x_i·ln x_i times the gas constant: the negative entropy of ideal mixing in J/(mol·K).</summary>
    private readonly double _orderLost;

    /// <param name="mixture">The state of the mixture.</param>
    /// <exception cref="PropertyNotAvailableException">The model has no equations for its pure components.</exception>
    /// <exception cref="OutOfRangeException">
    /// A pure component does not exist at the temperature and pressure of the mixture, for example because it is solid, or the
    /// mixture is a stretched liquid with a negative pressure.
    /// </exception>
    /// <exception cref="SolutionNotFoundException">
    /// A pure component has no single state there, for example because it boils. The components of <see cref="AmmoniaWaterModel"/> and
    /// <see cref="CubicModel"/> are the exception: one that boils exactly at this pressure is taken for liquid or vapour.
    /// </exception>
    internal ExcessProperties(MixtureState mixture)
    {
        if (mixture.Pressure <= 0)
        {
            throw new OutOfRangeException(
                $"There are no excess properties at a pressure of {mixture.Pressure} Pa. The pure components would need the same "
                + $"pressure, and it must be positive for them.");
        }

        MixtureModel model = mixture.Model;
        _mixture = mixture;
        _pure = [.. model.Composition.PresentComponents().Select(i => (model.Composition[i], PureStateOf(mixture, i)))];
        _orderLost = model.Constant(Property.GasConstant) * _pure.Sum(part => part.Fraction * Math.Log(part.Fraction));
    }

    /// <summary>Excess volume in m³/mol.</summary>
    public double MolarVolume => DifferenceOf(state => 1 / state.MolarDensity);

    /// <summary>Excess enthalpy in J/mol: the heat of mixing.</summary>
    public double MolarEnthalpy => DifferenceOf(Property.MolarEnthalpy);

    /// <summary>Excess internal energy in J/mol.</summary>
    public double MolarInternalEnergy => DifferenceOf(Property.MolarInternalEnergy);

    /// <summary>Excess entropy in J/(mol·K).</summary>
    public double MolarEntropy => DifferenceOf(Property.MolarEntropy) + _orderLost;

    /// <summary>Excess Gibbs energy in J/mol.</summary>
    public double MolarGibbsEnergy => DifferenceOf(Property.MolarGibbsEnergy) - _mixture.Temperature * _orderLost;

    /// <summary>Excess Helmholtz energy in J/mol.</summary>
    public double MolarHelmholtzEnergy => MolarInternalEnergy - _mixture.Temperature * MolarEntropy;

    /// <summary>Excess volume in m³/kg.</summary>
    public double MassVolume => MolarVolume / _mixture.Model.MolarMass;

    /// <summary>Excess enthalpy in J/kg.</summary>
    public double MassEnthalpy => MolarEnthalpy / _mixture.Model.MolarMass;

    /// <summary>Excess internal energy in J/kg.</summary>
    public double MassInternalEnergy => MolarInternalEnergy / _mixture.Model.MolarMass;

    /// <summary>Excess entropy in J/(kg·K).</summary>
    public double MassEntropy => MolarEntropy / _mixture.Model.MolarMass;

    /// <summary>Excess Gibbs energy in J/kg.</summary>
    public double MassGibbsEnergy => MolarGibbsEnergy / _mixture.Model.MolarMass;

    /// <summary>Excess Helmholtz energy in J/kg.</summary>
    public double MassHelmholtzEnergy => MolarHelmholtzEnergy / _mixture.Model.MolarMass;

    /// <summary>One component alone. An error says which one it is, because the mixture itself has a state.</summary>
    private static FluidState PureStateOf(MixtureState mixture, int component)
    {
        FluidModel pure = mixture.Model.PureComponent(component);
        string problem = FormattableString.Invariant(
            $"There are no excess properties at {mixture.Temperature} K and {mixture.Pressure} Pa, because the pure component ")
            + mixture.Model.Components[component];
        try
        {
            return pure.StateAt(Property.Temperature, mixture.Temperature, Property.Pressure, mixture.Pressure);
        }
        catch (AmbiguousStateException)
        {
            throw new AmbiguousStateException($"{problem} boils there. It can be liquid or vapour.");
        }
        catch (OutOfRangeException reason)
        {
            throw new OutOfRangeException($"{problem} does not exist there. {reason.Message}");
        }
        catch (SolutionNotFoundException reason)
        {
            throw new SolutionNotFoundException($"{problem} has no state there. {reason.Message}", reason);
        }
    }

    private double DifferenceOf(Property property) => DifferenceOf(state => state[property]);

    /// <summary>The value of the mixture minus the average of the pure components.</summary>
    private double DifferenceOf(Func<FluidState, double> valueOf) =>
        valueOf(_mixture) - _pure.Sum(part => part.Fraction * valueOf(part.State));
}
