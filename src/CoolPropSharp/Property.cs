namespace CoolPropSharp;

/// <summary>
/// Everything that can be asked of a fluid. All values are in SI units.
/// </summary>
/// <remarks>
/// The short names used by <c>PropsSI</c>, such as "D" or "Hmass", are translated to these values by the
/// <c>Api</c> layer.
/// </remarks>
public enum Property
{
    // ---- Properties that describe a condition. Most of them can also be used as input. ----

    /// <summary>Temperature in K.</summary>
    Temperature,

    /// <summary>Pressure in Pa.</summary>
    Pressure,

    /// <summary>Vapour quality in mol/mol: 0 is saturated liquid, 1 is saturated vapour.</summary>
    MolarQuality,

    /// <summary>Vapour quality in kg/kg: 0 is saturated liquid, 1 is saturated vapour.</summary>
    MassQuality,

    /// <summary>Density in mol/m³.</summary>
    MolarDensity,

    /// <summary>Density in kg/m³.</summary>
    MassDensity,

    /// <summary>Enthalpy in J/mol.</summary>
    MolarEnthalpy,

    /// <summary>Enthalpy in J/kg.</summary>
    MassEnthalpy,

    /// <summary>Entropy in J/(mol·K).</summary>
    MolarEntropy,

    /// <summary>Entropy in J/(kg·K).</summary>
    MassEntropy,

    /// <summary>Internal energy in J/mol.</summary>
    MolarInternalEnergy,

    /// <summary>Internal energy in J/kg.</summary>
    MassInternalEnergy,

    /// <summary>Inverse reduced temperature tau = T_reducing / T.</summary>
    Tau,

    /// <summary>Reduced density delta = rho / rho_reducing.</summary>
    Delta,

    /// <summary>The <see cref="CoolPropSharp.Phase"/> as a number.</summary>
    Phase,

    // ---- Energies and heat capacities. ----

    /// <summary>Gibbs energy in J/mol.</summary>
    MolarGibbsEnergy,

    /// <summary>Gibbs energy in J/kg.</summary>
    MassGibbsEnergy,

    /// <summary>Helmholtz energy in J/mol.</summary>
    MolarHelmholtzEnergy,

    /// <summary>Helmholtz energy in J/kg.</summary>
    MassHelmholtzEnergy,

    /// <summary>Heat capacity at constant pressure in J/(mol·K).</summary>
    MolarIsobaricHeatCapacity,

    /// <summary>Heat capacity at constant pressure in J/(kg·K).</summary>
    MassIsobaricHeatCapacity,

    /// <summary>Heat capacity at constant volume in J/(mol·K).</summary>
    MolarIsochoricHeatCapacity,

    /// <summary>Heat capacity at constant volume in J/(kg·K).</summary>
    MassIsochoricHeatCapacity,

    /// <summary>Heat capacity of the ideal gas at constant pressure in J/(mol·K).</summary>
    IdealGasMolarIsobaricHeatCapacity,

    /// <summary>Heat capacity of the ideal gas at constant pressure in J/(kg·K).</summary>
    IdealGasMassIsobaricHeatCapacity,

    // ---- Split into ideal-gas and residual part, at the same temperature and density. ----

    /// <summary>Enthalpy of the ideal gas in J/mol.</summary>
    IdealGasMolarEnthalpy,

    /// <summary>Enthalpy of the ideal gas in J/kg.</summary>
    IdealGasMassEnthalpy,

    /// <summary>Entropy of the ideal gas in J/(mol·K).</summary>
    IdealGasMolarEntropy,

    /// <summary>Entropy of the ideal gas in J/(kg·K).</summary>
    IdealGasMassEntropy,

    /// <summary>Internal energy of the ideal gas in J/mol.</summary>
    IdealGasMolarInternalEnergy,

    /// <summary>Internal energy of the ideal gas in J/kg.</summary>
    IdealGasMassInternalEnergy,

    /// <summary>Heat capacity of the ideal gas at constant volume in J/(mol·K).</summary>
    IdealGasMolarIsochoricHeatCapacity,

    /// <summary>Heat capacity of the ideal gas at constant volume in J/(kg·K).</summary>
    IdealGasMassIsochoricHeatCapacity,

    /// <summary>Gibbs energy of the ideal gas in J/mol.</summary>
    IdealGasMolarGibbsEnergy,

    /// <summary>Gibbs energy of the ideal gas in J/kg.</summary>
    IdealGasMassGibbsEnergy,

    /// <summary>Helmholtz energy of the ideal gas in J/mol.</summary>
    IdealGasMolarHelmholtzEnergy,

    /// <summary>Helmholtz energy of the ideal gas in J/kg.</summary>
    IdealGasMassHelmholtzEnergy,

    /// <summary>Speed of sound in the ideal gas in m/s.</summary>
    IdealGasSpeedOfSound,

    /// <summary>Enthalpy minus that of the ideal gas, in J/mol.</summary>
    ResidualMolarEnthalpy,

    /// <summary>Entropy minus that of the ideal gas, in J/(mol·K).</summary>
    ResidualMolarEntropy,

    /// <summary>Gibbs energy minus that of the ideal gas, in J/mol.</summary>
    ResidualMolarGibbsEnergy,

    /// <summary>Enthalpy minus that of the ideal gas, in J/kg.</summary>
    ResidualMassEnthalpy,

    /// <summary>Entropy minus that of the ideal gas, in J/(kg·K).</summary>
    ResidualMassEntropy,

    /// <summary>Gibbs energy minus that of the ideal gas, in J/kg.</summary>
    ResidualMassGibbsEnergy,

    /// <summary>Internal energy minus that of the ideal gas, in J/mol.</summary>
    ResidualMolarInternalEnergy,

    /// <summary>Internal energy minus that of the ideal gas, in J/kg.</summary>
    ResidualMassInternalEnergy,

    /// <summary>Helmholtz energy minus that of the ideal gas, in J/mol.</summary>
    ResidualMolarHelmholtzEnergy,

    /// <summary>Helmholtz energy minus that of the ideal gas, in J/kg.</summary>
    ResidualMassHelmholtzEnergy,

    /// <summary>Heat capacity at constant volume minus that of the ideal gas, in J/(mol·K).</summary>
    ResidualMolarIsochoricHeatCapacity,

    /// <summary>Heat capacity at constant volume minus that of the ideal gas, in J/(kg·K).</summary>
    ResidualMassIsochoricHeatCapacity,

    /// <summary>Heat capacity at constant pressure minus that of the ideal gas, in J/(mol·K).</summary>
    ResidualMolarIsobaricHeatCapacity,

    /// <summary>Heat capacity at constant pressure minus that of the ideal gas, in J/(kg·K).</summary>
    ResidualMassIsobaricHeatCapacity,

    /// <summary>Pressure minus that of the ideal gas, rho·R·T, in Pa.</summary>
    ResidualPressure,

    // ---- Derived properties. ----

    /// <summary>Speed of sound in m/s.</summary>
    SpeedOfSound,

    /// <summary>Relative decrease of volume with pressure at constant temperature, in 1/Pa.</summary>
    IsothermalCompressibility,

    /// <summary>Relative increase of volume with temperature at constant pressure, in 1/K.</summary>
    IsobaricExpansionCoefficient,

    /// <summary>(rho/p)·(dp/drho) at constant entropy.</summary>
    IsentropicExpansionCoefficient,

    /// <summary>Fundamental derivative of gas dynamics.</summary>
    FundamentalDerivativeOfGasDynamics,

    /// <summary>Compressibility factor Z = p / (rho·R·T).</summary>
    CompressibilityFactor,

    /// <summary>Phase identification parameter of Venkatarathnam and Oellrich.</summary>
    PhaseIdentificationParameter,

    /// <summary>Heat capacity at constant pressure divided by that at constant volume.</summary>
    HeatCapacityRatio,

    /// <summary>
    /// Joule-Thomson coefficient (dT/dp) at constant enthalpy, in K/Pa. A fluid that expands through a valve becomes colder where it is
    /// positive.
    /// </summary>
    JouleThomsonCoefficient,

    /// <summary>Isothermal throttling coefficient (dh/dp) at constant temperature, in J/(mol·Pa).</summary>
    MolarIsothermalThrottlingCoefficient,

    /// <summary>Isothermal throttling coefficient (dh/dp) at constant temperature, in J/(kg·Pa).</summary>
    MassIsothermalThrottlingCoefficient,

    /// <summary>Relative decrease of volume with pressure at constant entropy, in 1/Pa. Also called adiabatic compressibility.</summary>
    IsentropicCompressibility,

    /// <summary>rho·(dp/drho) at constant temperature, in Pa.</summary>
    IsothermalBulkModulus,

    /// <summary>rho·(dp/drho) at constant entropy, in Pa. Also called adiabatic bulk modulus.</summary>
    IsentropicBulkModulus,

    /// <summary>Internal pressure (du/dv) at constant temperature, which is T·(dp/dT) - p, in Pa. It is 0 for an ideal gas.</summary>
    InternalPressure,

    /// <summary>Second virial coefficient in m³/mol.</summary>
    SecondVirialCoefficient,

    /// <summary>Third virial coefficient in m⁶/mol².</summary>
    ThirdVirialCoefficient,

    /// <summary>Temperature derivative of the second virial coefficient in m³/(mol·K).</summary>
    SecondVirialCoefficientTemperatureDerivative,

    /// <summary>Temperature derivative of the third virial coefficient in m⁶/(mol²·K).</summary>
    ThirdVirialCoefficientTemperatureDerivative,

    /// <summary>Second temperature derivative of the second virial coefficient in m³/(mol·K²).</summary>
    SecondVirialCoefficientSecondTemperatureDerivative,

    /// <summary>Second temperature derivative of the third virial coefficient in m⁶/(mol²·K²).</summary>
    ThirdVirialCoefficientSecondTemperatureDerivative,

    /// <summary>Fourth virial coefficient D in m⁹/mol³, from Z = 1 + B·rho + C·rho² + D·rho³ + E·rho⁴ + ...</summary>
    FourthVirialCoefficient,

    /// <summary>Fifth virial coefficient E in m¹²/mol⁴.</summary>
    FifthVirialCoefficient,

    /// <summary>
    /// Second acoustic virial coefficient in m³/mol: the factor b in w² = w0²·(1 + b·rho + c·rho² + ...), where w is the speed of
    /// sound and w0 that in the ideal gas. In the series with p/(R·T) instead of the density, b is the same.
    /// </summary>
    SecondAcousticVirialCoefficient,

    /// <summary>
    /// Third acoustic virial coefficient in m⁶/mol²: the factor c in w² = w0²·(1 + b·rho + c·rho² + ...). In the series with
    /// p/(R·T) instead of the density it is c - b·B, where B is the second virial coefficient.
    /// </summary>
    ThirdAcousticVirialCoefficient,

    /// <summary>
    /// Second virial coefficient B12 in m³/mol of two different molecules: (B - x1²·B11 - x2²·B22)/(2·x1·x2). Only for mixtures of
    /// two components, where B is that of the mixture and B11 and B22 are those of the pure components in the same equation.
    /// </summary>
    /// <remarks>
    /// In reality it depends on the temperature alone. In most equations for mixtures it also depends a little on the composition, so
    /// the value belongs to the composition of the state.
    /// </remarks>
    CrossSecondVirialCoefficient,

    // ---- Properties of the saturation curve. They need a state with a vapour quality. ----

    /// <summary>
    /// Heat of vaporisation at constant pressure in J/mol: enthalpy of the saturated vapour minus that of the saturated liquid at the
    /// pressure of the state. In a mixture both have the composition of the whole mixture, and they have different temperatures.
    /// </summary>
    MolarHeatOfVaporisation,

    /// <summary>Heat of vaporisation at constant pressure in J/kg. See <see cref="MolarHeatOfVaporisation"/>.</summary>
    MassHeatOfVaporisation,

    /// <summary>
    /// Heat of vaporisation at constant temperature in J/mol: the same at the temperature of the state. The liquid of a mixture then has
    /// a higher pressure than the vapour. For a pure fluid there is no difference to <see cref="MolarHeatOfVaporisation"/>.
    /// </summary>
    MolarHeatOfVaporisationAtConstantTemperature,

    /// <summary>
    /// Heat of vaporisation at constant temperature in J/kg. See <see cref="MolarHeatOfVaporisationAtConstantTemperature"/>.
    /// </summary>
    MassHeatOfVaporisationAtConstantTemperature,

    /// <summary>
    /// Slope of the vapour pressure in Pa/K. For a mixture, that of the bubble line (quality 0) or the dew line (quality 1) at constant
    /// composition.
    /// </summary>
    SaturationPressureSlope,

    /// <summary>
    /// Heat capacity T·(ds/dT) in J/(mol·K) of a liquid (quality 0) or a vapour (quality 1) that stays saturated while it is heated. That
    /// of a vapour is often negative.
    /// </summary>
    MolarSaturationHeatCapacity,

    /// <summary>Heat capacity along the saturation curve in J/(kg·K). See <see cref="MolarSaturationHeatCapacity"/>.</summary>
    MassSaturationHeatCapacity,

    // ---- Transport properties. ----

    /// <summary>Dynamic viscosity in Pa·s.</summary>
    Viscosity,

    /// <summary>Thermal conductivity in W/(m·K).</summary>
    ThermalConductivity,

    /// <summary>Surface tension in N/m. Exists only where liquid and vapour meet.</summary>
    SurfaceTension,

    /// <summary>Prandtl number.</summary>
    PrandtlNumber,

    /// <summary>Kinematic viscosity in m²/s: dynamic viscosity divided by density.</summary>
    KinematicViscosity,

    /// <summary>Thermal diffusivity in m²/s: thermal conductivity divided by density and heat capacity at constant pressure.</summary>
    ThermalDiffusivity,

    // ---- Electrical properties. ----

    /// <summary>
    /// Static dielectric constant, also called relative permittivity: 1 for the vacuum, without units. A liquid and its vapour have
    /// different ones. CoolProp does not have this property.
    /// </summary>
    DielectricConstant,

    // ---- The reduced Helmholtz energy itself, for users who build on the equation of state. ----

    /// <summary>Residual reduced Helmholtz energy.</summary>
    ResidualHelmholtz,

    /// <summary>First derivative of the residual reduced Helmholtz energy with respect to tau.</summary>
    ResidualHelmholtzTau,

    /// <summary>First derivative of the residual reduced Helmholtz energy with respect to delta.</summary>
    ResidualHelmholtzDelta,

    /// <summary>Ideal-gas reduced Helmholtz energy.</summary>
    IdealHelmholtz,

    /// <summary>First derivative of the ideal-gas reduced Helmholtz energy with respect to tau.</summary>
    IdealHelmholtzTau,

    /// <summary>First derivative of the ideal-gas reduced Helmholtz energy with respect to delta.</summary>
    IdealHelmholtzDelta,

    /// <summary>Second derivative of the ideal-gas reduced Helmholtz energy with respect to delta.</summary>
    IdealHelmholtzDeltaDelta,

    /// <summary>Third derivative of the ideal-gas reduced Helmholtz energy with respect to delta.</summary>
    IdealHelmholtzDeltaDeltaDelta,

    // ---- Constants of the fluid. They do not depend on the state. ----

    /// <summary>Molar mass in kg/mol.</summary>
    MolarMass,

    /// <summary>Molar gas constant used by the equation of state, in J/(mol·K).</summary>
    GasConstant,

    /// <summary>Acentric factor.</summary>
    AcentricFactor,

    /// <summary>Critical temperature in K.</summary>
    CriticalTemperature,

    /// <summary>Critical pressure in Pa.</summary>
    CriticalPressure,

    /// <summary>Critical density in mol/m³.</summary>
    CriticalMolarDensity,

    /// <summary>Critical density in kg/m³.</summary>
    CriticalMassDensity,

    /// <summary>Temperature that reduces the equation of state, in K. Often, but not always, critical.</summary>
    ReducingTemperature,

    /// <summary>Pressure at the reducing point in Pa.</summary>
    ReducingPressure,

    /// <summary>Density that reduces the equation of state, in mol/m³.</summary>
    ReducingMolarDensity,

    /// <summary>Density that reduces the equation of state, in kg/m³.</summary>
    ReducingMassDensity,

    /// <summary>Triple-point temperature in K.</summary>
    TriplePointTemperature,

    /// <summary>Triple-point pressure in Pa.</summary>
    TriplePointPressure,

    /// <summary>Lowest temperature of the model in K.</summary>
    MinimumTemperature,

    /// <summary>Highest temperature of the model in K.</summary>
    MaximumTemperature,

    /// <summary>Lowest pressure of the model in Pa.</summary>
    MinimumPressure,

    /// <summary>Highest pressure of the model in Pa.</summary>
    MaximumPressure,

    /// <summary>Dipole moment in C·m.</summary>
    DipoleMoment,

    /// <summary>Enthalpy of formation of the ideal gas at 298.15 K in J/mol.</summary>
    EnthalpyOfFormation,

    /// <summary>Lowest allowed fraction of an incompressible solution.</summary>
    MinimumFraction,

    /// <summary>Highest allowed fraction of an incompressible solution.</summary>
    MaximumFraction,

    /// <summary>Freezing temperature of an incompressible solution in K.</summary>
    FreezingTemperature,

    /// <summary>Global warming potential over 20 years.</summary>
    GlobalWarmingPotential20,

    /// <summary>Global warming potential over 100 years.</summary>
    GlobalWarmingPotential100,

    /// <summary>Global warming potential over 500 years.</summary>
    GlobalWarmingPotential500,

    /// <summary>Ozone depletion potential relative to R11.</summary>
    OzoneDepletionPotential,

    /// <summary>Flammability hazard class.</summary>
    FlammabilityHazard,

    /// <summary>Health hazard class.</summary>
    HealthHazard,

    /// <summary>Physical hazard class.</summary>
    PhysicalHazard,
}

/// <summary>Kinds of properties.</summary>
internal static class PropertyKinds
{
    /// <summary>Whether a property belongs to a fluid and not to a state.</summary>
    /// <remarks>
    /// These are the last ones of the enumeration <see cref="Property"/>, from <see cref="Property.MolarMass"/> on. A new property of
    /// a state must stand before it.
    /// </remarks>
    public static bool IsConstantOfFluid(this Property property) => property >= Property.MolarMass;
}
