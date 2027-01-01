using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures;

/// <summary>
/// Derivatives along the bubble line or the dew line of a mixture, on which the composition of the mixture stays the same.
/// </summary>
/// <remarks>
/// <para>
/// A saturated phase has the composition z of the mixture, and the first bubble or drop beside it has another one, w. Each
/// component has the same fugacity in both, and this stays so along the line:
/// <code>
/// d ln f_i (T, p, z) = d ln f_i (T, p, w)
/// </code>
/// On the left z is constant, but on the right w changes, too. According to Gibbs and Duhem, the effect of this change
/// vanishes in the sum over all components, weighted with w_i. What remains is one equation for dp/dT. For a pure fluid it is
/// that of Clapeyron.
/// </para>
/// </remarks>
/// <param name="saturated">Properties of the saturated phase.</param>
/// <param name="saturatedParts">What its components contribute.</param>
/// <param name="other">What the components contribute in the first bubble or drop.</param>
/// <param name="otherComposition">The composition of the bubble or drop.</param>
internal sealed class BoilingLine(
    HomogeneousState saturated, PartialProperties saturatedParts, PartialProperties other, Composition otherComposition)
{
    /// <summary>dp/dT in Pa/K.</summary>
    /// <remarks>
    /// The fugacities are used and not their coefficients, whose derivative contains 1/p. It is the same in both phases, but the
    /// equation gives the pressure of a cold liquid as a tiny difference between large terms, so it would not cancel.
    /// </remarks>
    public double Slope => -Difference((phase, i) => phase.LogCoefficientPerTemperature(i))
        / Difference((phase, i) => phase.LogFugacityPerPressure(i));

    /// <summary>The derivative of a property of the saturated phase along the line.</summary>
    /// <param name="of">The property that changes.</param>
    /// <param name="withRespectTo">Temperature or pressure.</param>
    /// <exception cref="PropertyNotAvailableException">The derivative was asked for with respect to another property.</exception>
    public double Derivative(Property of, Property withRespectTo)
    {
        double slope = Slope;
        double withTemperature =
            saturated.PartialDerivative(of, Property.Temperature, Property.Pressure)
            + saturated.PartialDerivative(of, Property.Pressure, Property.Temperature) * slope;
        return withRespectTo switch
        {
            Property.Temperature => withTemperature,
            Property.Pressure => withTemperature / slope,
            _ => throw new PropertyNotAvailableException(
                $"Along the saturation curve, a derivative is taken with respect to pressure or temperature, not "
                + $"{withRespectTo}."),
        };
    }

    private double Difference(Func<PartialProperties, int, double> derivative) =>
        otherComposition.Average(i => derivative(saturatedParts, i) - derivative(other, i));
}
