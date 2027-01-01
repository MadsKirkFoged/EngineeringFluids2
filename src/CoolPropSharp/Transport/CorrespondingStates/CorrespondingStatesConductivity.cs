using CoolPropSharp.Data;

namespace CoolPropSharp.Transport.CorrespondingStates;

/// <summary>Conductivity from <see cref="ReferenceFluidModel">extended corresponding states</see>.</summary>
/// <param name="data">The coefficients.</param>
/// <param name="molecule">The molecule of the fluid of interest.</param>
/// <param name="reference">The model of the reference fluid.</param>
/// <param name="critical">Enhancement near the critical point, or null.</param>
internal sealed class CorrespondingStatesConductivity(
    CorrespondingStatesConductivityData data,
    Molecule molecule,
    ReferenceFluidModel reference,
    TransportCorrelation? critical)
{
    /// <summary>Returns the conductivity in W/(m·K).</summary>
    public double At(TransportState state)
    {
        double molarMass = state.Fluid.MolarMass;
        double background = reference.BackgroundAt(state) * Math.Sqrt(reference.MolarMass / molarMass);

        // Some files of CoolProp contain a cut-off wave number for the enhancement, but the original always uses the default
        // values: see 04-16.3 in docs/DIFFERENCES.md.
        return DiluteGas(state) + background + (critical?.Invoke(state) ?? 0);
    }

    /// <summary>
    /// The heat that the molecules of a dilute gas carry: by their motion and, corrected with the function f_int, by
    /// their rotation and vibration.
    /// </summary>
    private double DiluteGas(TransportState state)
    {
        double molarMass = state.Fluid.MolarMass;
        double gasConstant = state.Fluid.GasConstant;
        double viscosity = molecule.DiluteViscosity(state.Temperature, molarMass);
        double internalHeatCapacity = state.Uniform[Property.IdealGasMolarIsobaricHeatCapacity] - 2.5 * gasConstant;

        // The unit of f_int is that of the publication, g/kg.
        double internalFactor = data.InternalRows.At(state.Temperature / data.InternalReducingTemperature) * 1000;
        return (15.0 / 4 * gasConstant + internalFactor * internalHeatCapacity) * viscosity / molarMass;
    }
}
