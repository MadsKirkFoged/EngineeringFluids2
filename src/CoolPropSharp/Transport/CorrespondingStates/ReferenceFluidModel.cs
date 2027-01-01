using CoolPropSharp.Data;

namespace CoolPropSharp.Transport.CorrespondingStates;

/// <summary>
/// The method of extended corresponding states: the contribution of the density to a transport property of one fluid is
/// that of a well-known reference fluid at a corresponding state.
/// </summary>
/// <remarks>
/// <para>
/// S. A. Klein, M. O. McLinden and A. Laesecke, Int. J. Refrig. 20 (1997) 208, for the viscosity; M. O. McLinden, S. A.
/// Klein and R. A. Perkins, Int. J. Refrig. 23 (2000) 43, for the conductivity; M. L. Huber, A. Laesecke and R. A.
/// Perkins, Ind. Eng. Chem. Res. 42 (2003) 3163, for both.
/// </para>
/// <para>The derived classes differ in how they find the corresponding state of a gas.</para>
/// </remarks>
/// <param name="reference">The reference fluid.</param>
/// <param name="model">Viscosity or conductivity of the reference fluid.</param>
/// <param name="shapeFactor">The function psi, which corrects the density of the reference fluid.</param>
internal abstract class ReferenceFluidModel(
    TransportEquations reference, SumOfContributions model, ShapeFactorData shapeFactor)
{
    /// <summary>Molar mass of the reference fluid in kg/mol.</summary>
    public double MolarMass => reference.Fluid.MolarMass;

    /// <summary>The reference fluid.</summary>
    protected TransportEquations Reference => reference;

    /// <summary>
    /// Returns the contribution of the density, scaled from the size and the energy of the molecules of the reference
    /// fluid to those of the fluid of interest. The caller has to scale it with the masses, because the viscosity
    /// increases with the mass and the conductivity decreases.
    /// </summary>
    public abstract double BackgroundAt(TransportState state);

    /// <summary>Returns the contribution of the density for a corresponding state that is known.</summary>
    protected double BackgroundAt(TransportState state, ConformalState conformal)
    {
        double background = model.BackgroundAt(StateOfReference(state, conformal));

        // The equivalent substance reducing ratios f and h. Only the density of the reference fluid contains psi.
        double f = state.Temperature / conformal.Temperature;
        double h = conformal.MolarDensity / state.MolarDensity;
        return background * Math.Sqrt(f) * Math.Pow(h, -2.0 / 3);
    }

    /// <summary>The state at which the reference fluid is evaluated.</summary>
    protected TransportState StateOfReference(TransportState state, ConformalState conformal)
    {
        double psi = shapeFactor.Rows.At(state.MolarDensity / shapeFactor.ReducingDensity);
        return reference.StateAt(conformal.Temperature, conformal.MolarDensity * psi);
    }
}
