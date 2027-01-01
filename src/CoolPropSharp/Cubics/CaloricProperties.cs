using System.Collections.Frozen;

namespace CoolPropSharp.Cubics;

/// <summary>
/// The properties that depend on the heat capacity of the ideal gas. Pressure, fugacity and the residual properties do not.
/// </summary>
internal static class CaloricProperties
{
    private static readonly FrozenSet<Property> s_molar = new[]
    {
        Property.MolarEnthalpy,
        Property.MolarEntropy,
        Property.MolarInternalEnergy,
        Property.MolarGibbsEnergy,
        Property.MolarHelmholtzEnergy,
        Property.MolarIsobaricHeatCapacity,
        Property.MolarIsochoricHeatCapacity,
        Property.SpeedOfSound,
        Property.IsentropicExpansionCoefficient,
        Property.FundamentalDerivativeOfGasDynamics,
        Property.HeatCapacityRatio,
        Property.JouleThomsonCoefficient,
        Property.IsentropicCompressibility,
        Property.IsentropicBulkModulus,
        Property.SecondAcousticVirialCoefficient,
        Property.ThirdAcousticVirialCoefficient,
        Property.MolarHeatOfVaporisation,
        Property.MolarHeatOfVaporisationAtConstantTemperature,
        Property.MolarSaturationHeatCapacity,
        Property.IdealGasMolarIsobaricHeatCapacity,
        Property.IdealGasMolarEnthalpy,
        Property.IdealGasMolarEntropy,
        Property.IdealGasMolarInternalEnergy,
        Property.IdealGasMolarIsochoricHeatCapacity,
        Property.IdealGasMolarGibbsEnergy,
        Property.IdealGasMolarHelmholtzEnergy,
        Property.IdealGasSpeedOfSound,
        Property.IdealHelmholtz,
        Property.IdealHelmholtzTau,
    }.ToFrozenSet();

    /// <summary>Whether a property, per mole or per kilogram, is one of them.</summary>
    public static bool Contains(Property property) => s_molar.Contains(MolarBasis.Of(property, molarMass: 1).Molar);
}
