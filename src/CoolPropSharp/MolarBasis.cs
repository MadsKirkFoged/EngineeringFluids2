using System.Collections.Frozen;

namespace CoolPropSharp;

/// <summary>
/// Relates a property per kilogram to the same property per mole. Most equations work per mole, those of
/// <see cref="Water97"/> and <see cref="HighPressureWater"/> per kilogram.
/// </summary>
internal static class MolarBasis
{
    /// <summary>The mass-based form of each molar property.</summary>
    private static readonly FrozenDictionary<Property, Property> s_massForms = Enum.GetValues<Property>()
        .Where(property => Of(property, molarMass: 1).Molar != property)
        .ToFrozenDictionary(property => Of(property, molarMass: 1).Molar);

    /// <summary>The opposite of <see cref="Of"/>: returns the mass-based form of a molar property.</summary>
    /// <param name="property">Any property. One that has no mass-based form is returned with the factor 1.</param>
    /// <param name="molarMass">In kg/mol.</param>
    /// <returns>The factor is the same: value per kilogram = factor times value per mole.</returns>
    public static (Property Mass, double Factor) OfMolar(Property property, double molarMass) =>
        s_massForms.TryGetValue(property, out Property mass) ? (mass, Of(mass, molarMass).Factor) : (property, 1);

    /// <summary>
    /// Returns the molar form of a property and the factor that leads back:
    /// value per kilogram = factor times value per mole.
    /// </summary>
    /// <param name="property">Any property. One that has no mass-based form is returned with the factor 1.</param>
    /// <param name="molarMass">In kg/mol.</param>
    /// <remarks>
    /// The mass quality is not covered. It depends on the molar masses of liquid and vapour, which differ in a mixture.
    /// </remarks>
    public static (Property Molar, double Factor) Of(Property property, double molarMass) => property switch
    {
        // Everything else is an amount per kilogram, but a density is kilograms per volume.
        Property.MassDensity => (Property.MolarDensity, molarMass),
        Property.CriticalMassDensity => (Property.CriticalMolarDensity, molarMass),
        Property.ReducingMassDensity => (Property.ReducingMolarDensity, molarMass),

        Property.MassEnthalpy => (Property.MolarEnthalpy, 1 / molarMass),
        Property.MassEntropy => (Property.MolarEntropy, 1 / molarMass),
        Property.MassInternalEnergy => (Property.MolarInternalEnergy, 1 / molarMass),
        Property.MassGibbsEnergy => (Property.MolarGibbsEnergy, 1 / molarMass),
        Property.MassHelmholtzEnergy => (Property.MolarHelmholtzEnergy, 1 / molarMass),
        Property.MassIsobaricHeatCapacity => (Property.MolarIsobaricHeatCapacity, 1 / molarMass),
        Property.MassIsochoricHeatCapacity => (Property.MolarIsochoricHeatCapacity, 1 / molarMass),
        Property.IdealGasMassIsobaricHeatCapacity => (Property.IdealGasMolarIsobaricHeatCapacity, 1 / molarMass),
        Property.IdealGasMassEnthalpy => (Property.IdealGasMolarEnthalpy, 1 / molarMass),
        Property.IdealGasMassEntropy => (Property.IdealGasMolarEntropy, 1 / molarMass),
        Property.IdealGasMassInternalEnergy => (Property.IdealGasMolarInternalEnergy, 1 / molarMass),
        Property.IdealGasMassIsochoricHeatCapacity => (Property.IdealGasMolarIsochoricHeatCapacity, 1 / molarMass),
        Property.IdealGasMassGibbsEnergy => (Property.IdealGasMolarGibbsEnergy, 1 / molarMass),
        Property.IdealGasMassHelmholtzEnergy => (Property.IdealGasMolarHelmholtzEnergy, 1 / molarMass),

        Property.ResidualMassEnthalpy => (Property.ResidualMolarEnthalpy, 1 / molarMass),
        Property.ResidualMassEntropy => (Property.ResidualMolarEntropy, 1 / molarMass),
        Property.ResidualMassGibbsEnergy => (Property.ResidualMolarGibbsEnergy, 1 / molarMass),
        Property.ResidualMassInternalEnergy => (Property.ResidualMolarInternalEnergy, 1 / molarMass),
        Property.ResidualMassHelmholtzEnergy => (Property.ResidualMolarHelmholtzEnergy, 1 / molarMass),
        Property.ResidualMassIsochoricHeatCapacity => (Property.ResidualMolarIsochoricHeatCapacity, 1 / molarMass),
        Property.ResidualMassIsobaricHeatCapacity => (Property.ResidualMolarIsobaricHeatCapacity, 1 / molarMass),

        Property.MassIsothermalThrottlingCoefficient => (Property.MolarIsothermalThrottlingCoefficient, 1 / molarMass),
        Property.MassHeatOfVaporisation => (Property.MolarHeatOfVaporisation, 1 / molarMass),
        Property.MassHeatOfVaporisationAtConstantTemperature =>
            (Property.MolarHeatOfVaporisationAtConstantTemperature, 1 / molarMass),
        Property.MassSaturationHeatCapacity => (Property.MolarSaturationHeatCapacity, 1 / molarMass),

        _ => (property, 1),
    };
}
