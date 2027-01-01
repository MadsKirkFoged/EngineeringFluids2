namespace CoolPropSharp.Mixtures;

/// <summary>
/// The enthalpy of a saturated vapour minus that of a saturated liquid, both with the composition of the whole mixture.
/// </summary>
/// <remarks>
/// While a mixture evaporates completely, its temperature rises at constant pressure, and its pressure falls at constant temperature.
/// So these are two different numbers, and neither is the difference between the two phases that are in equilibrium in one state.
/// </remarks>
internal static class HeatOfVaporisation
{
    /// <summary>
    /// Relative error of a temperature or pressure that is allowed when bubble point and dew point are compared. They are the same at an
    /// azeotrope.
    /// </summary>
    private const double EquilibriumError = 1e-6;

    /// <summary>
    /// Returns the difference in the unit of the enthalpy. It takes the calculation of a bubble point and a dew point, unless the
    /// state is one of them.
    /// </summary>
    /// <param name="state">A state with a vapour quality.</param>
    /// <param name="heldConstant">Temperature or pressure.</param>
    /// <param name="enthalpy">
    /// The molar enthalpy. At constant temperature it can be the residual one, because that of the ideal gas is the same in both states.
    /// </param>
    /// <exception cref="PropertyNotAvailableException">
    /// The mixture does not boil, one of the two states does not exist, or the liquid cannot evaporate completely. The last one happens
    /// next to the highest pressure of the bubble line, where heating leads back to a liquid.
    /// </exception>
    public static double At(MixtureState state, Property heldConstant, Property enthalpy = Property.MolarEnthalpy)
    {
        if (state.Liquid is not { } liquid || state.Vapour is not { } vapour)
        {
            throw new PropertyNotAvailableException(
                $"The heat of vaporisation needs a saturated state, but the fluid is {state.Phase}. Create the state with a vapour "
                + $"quality as input.");
        }

        if (IsPure(state.Model.Composition))
        {
            return vapour[enthalpy] - liquid[enthalpy];
        }

        MixtureState bubblePoint = WithQuality(0);
        MixtureState dewPoint = WithQuality(1);
        double difference = dewPoint[enthalpy] - bubblePoint[enthalpy];
        bool isEvaporation = difference > 0
            && dewPoint.Temperature >= (1 - EquilibriumError) * bubblePoint.Temperature
            && dewPoint.Pressure <= (1 + EquilibriumError) * bubblePoint.Pressure;
        return isEvaporation
            ? difference
            : throw new PropertyNotAvailableException(
                $"There is no heat of vaporisation at constant {heldConstant}, because no evaporation leads from the bubble point "
                + $"at {bubblePoint.Temperature} K and {bubblePoint.Pressure} Pa to the dew point at {dewPoint.Temperature} K and "
                + $"{dewPoint.Pressure} Pa.");

        MixtureState WithQuality(double quality) =>
            state.VapourQuality == quality ? state : SaturatedState(state, heldConstant, quality);
    }

    /// <summary>Whether a mixture consists of one component only.</summary>
    public static bool IsPure(Composition composition) => composition.PresentComponents().Length == 1;

    private static MixtureState SaturatedState(MixtureState state, Property heldConstant, double quality)
    {
        try
        {
            return state.Model.StateAt(heldConstant, state[heldConstant], Property.MolarQuality, quality);
        }
        catch (FluidPropertyException error)
        {
            throw new PropertyNotAvailableException(
                $"There is no heat of vaporisation at constant {heldConstant}, because the mixture has no state with the vapour "
                + $"quality {quality} at the {heldConstant} {state[heldConstant]}. {error.Message}");
        }
    }
}
