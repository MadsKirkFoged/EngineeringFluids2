namespace CoolPropSharp;

/// <summary>
/// Properties that are products or quotients of others. States that know nothing more exact than these others calculate them here.
/// </summary>
internal static class CombinedProperties
{
    /// <summary>Returns a property, or null if it is not one of them.</summary>
    /// <param name="state">The state, which is asked for the factors.</param>
    /// <param name="property">The wanted property.</param>
    /// <exception cref="PropertyNotAvailableException">
    /// The state does not have one of the factors, for example because liquid and vapour are both present.
    /// </exception>
    public static double? Find(FluidState state, Property property) => property switch
    {
        Property.KinematicViscosity => state.Viscosity / state.MassDensity,
        Property.ThermalDiffusivity =>
            state.ThermalConductivity / (state.MassDensity * state.MassIsobaricHeatCapacity),
        Property.HeatCapacityRatio => state.MassIsobaricHeatCapacity / state.MassIsochoricHeatCapacity,
        Property.IsentropicBulkModulus => state.MassDensity * state.SpeedOfSound * state.SpeedOfSound,
        Property.IsentropicCompressibility => 1 / (state.MassDensity * state.SpeedOfSound * state.SpeedOfSound),
        _ => null,
    };
}
