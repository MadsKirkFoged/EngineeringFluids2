using System.Collections.Immutable;
using CoolPropSharp.Data;

namespace CoolPropSharp.Mixtures;

/// <summary>
/// Gives a mixture another zero of enthalpy and entropy by changing its components. The equations of the mixture then need no
/// extra term, and chemical potentials and excess properties agree with everything else.
/// </summary>
internal static class ComponentReference
{
    /// <summary>Returns the components with the reference state of a mixture.</summary>
    /// <param name="fluids">The components as they are now.</param>
    /// <param name="reference">The state at which the mixture shall have agreed values.</param>
    /// <param name="model">The mixture.</param>
    /// <param name="components">Its components with the molar masses that it uses.</param>
    public static ImmutableArray<FluidData> Change(
        ImmutableArray<FluidData> fluids,
        ReferenceState reference,
        MixtureModel model,
        ImmutableArray<MixtureComponent> components)
    {
        CaloricShift? change = reference.ShiftFor(model);
        return [.. fluids.Zip(components, (fluid, component) => fluid.WithCaloricShift(
            ShiftOf(component.MolarMass, fluid.EquationOfState.CaloricShift, change, model)))];
    }

    /// <summary>Returns the complete change of one component compared to its data file, in J/mol of this component.</summary>
    /// <param name="molarMass">Of the component in kg/mol.</param>
    /// <param name="present">The change that it already has.</param>
    /// <param name="change">What has to be added per mole of the mixture, or null to return to the data file.</param>
    /// <param name="model">The mixture.</param>
    public static CaloricShift ShiftOf(double molarMass, CaloricShift present, CaloricShift? change, MixtureModel model) =>
        change is { } more ? present + more * (molarMass / model.MolarMass) : default;
}
