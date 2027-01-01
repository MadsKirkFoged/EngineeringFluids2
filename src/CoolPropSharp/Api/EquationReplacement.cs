using CoolPropSharp.Cubics;
using CoolPropSharp.Data;

namespace CoolPropSharp;

/// <summary>
/// Replaces the accurate equation of a fluid by a simple one, for example to see how much the choice of the equation matters:
/// <code>
/// PureFluidModel simple = Fluid.LoadPure("Propane").WithEquation(GeneralisedEquation.PengRobinson);
/// </code>
/// </summary>
/// <remarks>
/// <para>
/// The residual part is replaced. The ideal gas, the equations for viscosity and conductivity, and the limits of temperature
/// and pressure stay those of the fluid. The critical point and the boiling pressures, also that at the triple point, are
/// those of the new equation. For a few fluids a cubic equation has no accurate boiling curve down to the triple point, and
/// then the lowest temperature rises.
/// </para>
/// <para>
/// "Propane-PengRobinson" as the name of a fluid gives the same model. There is one exception: a blend with such a name, for
/// example "Air-SRK", keeps the fitted bubble and dew pressures of the blend, as in the original. Here the result boils like a
/// pure fluid, and liquid and vapour are in equilibrium in the new equation.
/// </para>
/// <para>
/// A <see cref="CubicModel"/> has other constants and treats mixtures in another way.
/// </para>
/// </remarks>
public static class EquationReplacement
{
    /// <summary>Returns the same fluid with another equation of state. The given model is not changed.</summary>
    /// <param name="fluid">The fluid.</param>
    /// <param name="equation">The new equation.</param>
    public static PureFluidModel WithEquation(this PureFluidModel fluid, GeneralisedEquation equation)
    {
        ArgumentNullException.ThrowIfNull(fluid);
        return fluid.WithData(Replace(fluid.Data, equation));
    }

    /// <summary>
    /// Returns the same mixture with another equation of state for one component. The parameters for its pairs with the other
    /// components stay as they are. The given model is not changed.
    /// </summary>
    /// <param name="mixture">The mixture.</param>
    /// <param name="component">Index of the component.</param>
    /// <param name="equation">The new equation.</param>
    /// <exception cref="ArgumentOutOfRangeException">The mixture has no component with this index.</exception>
    public static MultiFluidModel WithEquation(
        this MultiFluidModel mixture, int component, GeneralisedEquation equation)
    {
        ArgumentNullException.ThrowIfNull(mixture);
        return mixture.WithData(component, Replace(mixture.DataOf(component), equation));
    }

    /// <summary>
    /// Always starts from the accurate equation, so a second replacement gives the same as if there had been no first one.
    /// </summary>
    private static FluidData Replace(FluidData current, GeneralisedEquation equation)
    {
        FluidData fluid = current.BeforeReplacement?.WithCaloricShift(current.EquationOfState.CaloricShift) ?? current;
        string name = fluid.Identity.Name;
        return equation switch
        {
            GeneralisedEquation.SoaveRedlichKwong =>
                CubicVariant.Create(fluid, $"{name}-SRK", CubicEquation.SoaveRedlichKwong),
            GeneralisedEquation.PengRobinson =>
                CubicVariant.Create(fluid, $"{name}-PengRobinson", CubicEquation.PengRobinson),
            GeneralisedEquation.XiangDeiters => XiangDeitersVariant.Create(fluid, $"{name}-XiangDeiters"),
            _ => throw new ArgumentOutOfRangeException(nameof(equation), equation, "There is no such equation."),
        };
    }

}
