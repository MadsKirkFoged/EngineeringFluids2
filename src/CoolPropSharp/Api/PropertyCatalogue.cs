namespace CoolPropSharp.Api;

/// <summary>
/// The names, units and meaning of every property: the dictionary between text and <see cref="Property"/>.
/// </summary>
/// <remarks>
/// Names are case sensitive, because "p" and "P" or "h" and "H" mean different things to many users. Every name
/// also works entirely in upper case. The names are those of CoolProp 8.1.0. Where it does not have the property, the name follows its
/// pattern.
/// </remarks>
internal static class PropertyCatalogue
{
    private static readonly PropertyDescription[] s_descriptions =
    [
        // ---- Properties that can define a state. ----
        Input(Property.Temperature, "T", "K", "Temperature"),
        Input(Property.Pressure, "P", "Pa", "Pressure"),
        Input(Property.MolarQuality, "Q", "mol/mol", "Vapour quality, amount basis"),
        Input(Property.MassQuality, "Qmass", "kg/kg", "Vapour quality, mass basis"),
        Output(Property.Tau, "Tau", "-", "Inverse reduced temperature, T_reducing / T"),
        Output(Property.Delta, "Delta", "-", "Reduced density, rho / rho_reducing"),
        Input(Property.MolarDensity, "Dmolar", "mol/m^3", "Molar density"),
        Input(Property.MassDensity, "Dmass", "kg/m^3", "Mass density", "D"),
        Input(Property.MolarEnthalpy, "Hmolar", "J/mol", "Molar enthalpy"),
        Input(Property.MassEnthalpy, "Hmass", "J/kg", "Specific enthalpy", "H"),
        Input(Property.MolarEntropy, "Smolar", "J/mol/K", "Molar entropy"),
        Input(Property.MassEntropy, "Smass", "J/kg/K", "Specific entropy", "S"),
        Input(Property.MolarInternalEnergy, "Umolar", "J/mol", "Molar internal energy"),
        Input(Property.MassInternalEnergy, "Umass", "J/kg", "Specific internal energy", "U"),

        // ---- Energies and heat capacities. ----
        Output(Property.MolarGibbsEnergy, "Gmolar", "J/mol", "Molar Gibbs energy"),
        Output(Property.MassGibbsEnergy, "Gmass", "J/kg", "Specific Gibbs energy", "G"),
        Output(Property.MolarHelmholtzEnergy, "Helmholtzmolar", "J/mol", "Molar Helmholtz energy"),
        Output(Property.MassHelmholtzEnergy, "Helmholtzmass", "J/kg", "Specific Helmholtz energy"),
        Output(Property.MolarIsobaricHeatCapacity, "Cpmolar", "J/mol/K", "Molar heat capacity at constant pressure"),
        Output(Property.MassIsobaricHeatCapacity, "Cpmass", "J/kg/K", "Heat capacity at constant pressure", "C"),
        Output(Property.MolarIsochoricHeatCapacity, "Cvmolar", "J/mol/K", "Molar heat capacity at constant volume"),
        Output(Property.MassIsochoricHeatCapacity, "Cvmass", "J/kg/K", "Heat capacity at constant volume", "O"),
        Output(Property.IdealGasMolarIsobaricHeatCapacity, "Cp0molar", "J/mol/K",
            "Molar heat capacity of the ideal gas at constant pressure"),
        Output(Property.IdealGasMassIsobaricHeatCapacity, "Cp0mass", "J/kg/K",
            "Heat capacity of the ideal gas at constant pressure"),

        // ---- Ideal-gas and residual parts. ----
        Output(Property.IdealGasMolarEnthalpy, "Hmolar_idealgas", "J/mol", "Molar enthalpy of the ideal gas"),
        Output(Property.IdealGasMassEnthalpy, "Hmass_idealgas", "J/kg", "Specific enthalpy of the ideal gas"),
        Output(Property.IdealGasMolarEntropy, "Smolar_idealgas", "J/mol/K", "Molar entropy of the ideal gas"),
        Output(Property.IdealGasMassEntropy, "Smass_idealgas", "J/kg/K", "Specific entropy of the ideal gas"),
        Output(Property.IdealGasMolarInternalEnergy, "Umolar_idealgas", "J/mol",
            "Molar internal energy of the ideal gas"),
        Output(Property.IdealGasMassInternalEnergy, "Umass_idealgas", "J/kg",
            "Specific internal energy of the ideal gas"),
        Output(Property.IdealGasMolarIsochoricHeatCapacity, "Cv0molar", "J/mol/K",
            "Molar heat capacity of the ideal gas at constant volume"),
        Output(Property.IdealGasMassIsochoricHeatCapacity, "Cv0mass", "J/kg/K",
            "Heat capacity of the ideal gas at constant volume"),
        Output(Property.IdealGasMolarGibbsEnergy, "Gmolar_idealgas", "J/mol", "Molar Gibbs energy of the ideal gas"),
        Output(Property.IdealGasMassGibbsEnergy, "Gmass_idealgas", "J/kg", "Specific Gibbs energy of the ideal gas"),
        Output(Property.IdealGasMolarHelmholtzEnergy, "Helmholtzmolar_idealgas", "J/mol",
            "Molar Helmholtz energy of the ideal gas"),
        Output(Property.IdealGasMassHelmholtzEnergy, "Helmholtzmass_idealgas", "J/kg",
            "Specific Helmholtz energy of the ideal gas"),
        Output(Property.IdealGasSpeedOfSound, "speed_of_sound_idealgas", "m/s", "Speed of sound in the ideal gas"),
        Output(Property.ResidualMolarEnthalpy, "Hmolar_residual", "J/mol", "Residual molar enthalpy"),
        Output(Property.ResidualMolarEntropy, "Smolar_residual", "J/mol/K", "Residual molar entropy"),
        Output(Property.ResidualMolarGibbsEnergy, "Gmolar_residual", "J/mol", "Residual molar Gibbs energy"),
        Output(Property.ResidualMassEnthalpy, "Hmass_residual", "J/kg", "Residual specific enthalpy"),
        Output(Property.ResidualMassEntropy, "Smass_residual", "J/kg/K", "Residual specific entropy"),
        Output(Property.ResidualMassGibbsEnergy, "Gmass_residual", "J/kg", "Residual specific Gibbs energy"),
        Output(Property.ResidualMolarInternalEnergy, "Umolar_residual", "J/mol", "Residual molar internal energy"),
        Output(Property.ResidualMassInternalEnergy, "Umass_residual", "J/kg", "Residual specific internal energy"),
        Output(Property.ResidualMolarHelmholtzEnergy, "Helmholtzmolar_residual", "J/mol",
            "Residual molar Helmholtz energy"),
        Output(Property.ResidualMassHelmholtzEnergy, "Helmholtzmass_residual", "J/kg",
            "Residual specific Helmholtz energy"),
        Output(Property.ResidualMolarIsochoricHeatCapacity, "Cvmolar_residual", "J/mol/K",
            "Residual molar heat capacity at constant volume"),
        Output(Property.ResidualMassIsochoricHeatCapacity, "Cvmass_residual", "J/kg/K",
            "Residual heat capacity at constant volume"),
        Output(Property.ResidualMolarIsobaricHeatCapacity, "Cpmolar_residual", "J/mol/K",
            "Residual molar heat capacity at constant pressure"),
        Output(Property.ResidualMassIsobaricHeatCapacity, "Cpmass_residual", "J/kg/K",
            "Residual heat capacity at constant pressure"),
        Output(Property.ResidualPressure, "P_residual", "Pa", "Residual pressure"),

        // ---- Derived properties. ----
        Output(Property.SpeedOfSound, "speed_of_sound", "m/s", "Speed of sound", "A"),
        Output(Property.IsothermalCompressibility, "isothermal_compressibility", "1/Pa", "Isothermal compressibility"),
        Output(Property.IsobaricExpansionCoefficient, "isobaric_expansion_coefficient", "1/K",
            "Isobaric expansion coefficient"),
        Output(Property.IsentropicExpansionCoefficient, "isentropic_expansion_coefficient", "-",
            "Isentropic expansion coefficient"),
        Output(Property.FundamentalDerivativeOfGasDynamics, "fundamental_derivative_of_gas_dynamics", "-",
            "Fundamental derivative of gas dynamics"),
        Output(Property.CompressibilityFactor, "Z", "-", "Compressibility factor"),
        Output(Property.PhaseIdentificationParameter, "PIP", "-", "Phase identification parameter"),
        Output(Property.HeatCapacityRatio, "heat_capacity_ratio", "-",
            "Heat capacity at constant pressure divided by that at constant volume"),
        Output(Property.JouleThomsonCoefficient, "joule_thomson_coefficient", "K/Pa", "Joule-Thomson coefficient"),
        Output(Property.MolarIsothermalThrottlingCoefficient, "isothermal_throttling_coefficient_molar", "J/mol/Pa",
            "Pressure derivative of the molar enthalpy at constant temperature"),
        Output(Property.MassIsothermalThrottlingCoefficient, "isothermal_throttling_coefficient", "J/kg/Pa",
            "Pressure derivative of the enthalpy at constant temperature"),
        Output(Property.IsentropicCompressibility, "isentropic_compressibility", "1/Pa", "Isentropic compressibility"),
        Output(Property.IsothermalBulkModulus, "isothermal_bulk_modulus", "Pa", "Isothermal bulk modulus"),
        Output(Property.IsentropicBulkModulus, "isentropic_bulk_modulus", "Pa", "Isentropic bulk modulus"),
        Output(Property.InternalPressure, "internal_pressure", "Pa",
            "Volume derivative of the internal energy at constant temperature"),
        Output(Property.Phase, "Phase", "-", "Phase as a number"),

        // The original gives "-" as units of the virial coefficients, although the values have units.
        Output(Property.SecondVirialCoefficient, "Bvirial", "m^3/mol", "Second virial coefficient"),
        Output(Property.ThirdVirialCoefficient, "Cvirial", "m^6/mol^2", "Third virial coefficient"),
        Output(Property.SecondVirialCoefficientTemperatureDerivative, "dBvirial_dT", "m^3/mol/K",
            "Temperature derivative of the second virial coefficient"),
        Output(Property.ThirdVirialCoefficientTemperatureDerivative, "dCvirial_dT", "m^6/mol^2/K",
            "Temperature derivative of the third virial coefficient"),
        Output(Property.SecondVirialCoefficientSecondTemperatureDerivative, "d2Bvirial_dT2", "m^3/mol/K^2",
            "Second temperature derivative of the second virial coefficient"),
        Output(Property.ThirdVirialCoefficientSecondTemperatureDerivative, "d2Cvirial_dT2", "m^6/mol^2/K^2",
            "Second temperature derivative of the third virial coefficient"),
        Output(Property.FourthVirialCoefficient, "Dvirial", "m^9/mol^3", "Fourth virial coefficient"),
        Output(Property.FifthVirialCoefficient, "Evirial", "m^12/mol^4", "Fifth virial coefficient"),
        Output(Property.SecondAcousticVirialCoefficient, "Bvirial_acoustic", "m^3/mol",
            "Second acoustic virial coefficient, of the series in density"),
        Output(Property.ThirdAcousticVirialCoefficient, "Cvirial_acoustic", "m^6/mol^2",
            "Third acoustic virial coefficient, of the series in density"),
        Output(Property.CrossSecondVirialCoefficient, "B12virial", "m^3/mol",
            "Second virial coefficient of the two different molecules in a binary mixture"),

        // ---- Properties of the saturation curve. ----
        Output(Property.MolarHeatOfVaporisation, "Hmolar_vaporization", "J/mol",
            "Molar heat of vaporisation at constant pressure"),
        Output(Property.MassHeatOfVaporisation, "Hmass_vaporization", "J/kg",
            "Heat of vaporisation at constant pressure"),
        Output(Property.MolarHeatOfVaporisationAtConstantTemperature, "Hmolar_vaporization_constT", "J/mol",
            "Molar heat of vaporisation at constant temperature"),
        Output(Property.MassHeatOfVaporisationAtConstantTemperature, "Hmass_vaporization_constT", "J/kg",
            "Heat of vaporisation at constant temperature"),
        Output(Property.SaturationPressureSlope, "dPsat_dT", "Pa/K", "Slope of the vapour pressure"),
        Output(Property.MolarSaturationHeatCapacity, "Csatmolar", "J/mol/K",
            "Molar heat capacity along the saturation curve"),
        Output(Property.MassSaturationHeatCapacity, "Csatmass", "J/kg/K", "Heat capacity along the saturation curve"),

        // ---- Transport properties. ----
        Output(Property.Viscosity, "viscosity", "Pa-s", "Dynamic viscosity", "V"),
        Output(Property.ThermalConductivity, "conductivity", "W/m/K", "Thermal conductivity", "L"),
        Output(Property.SurfaceTension, "surface_tension", "N/m", "Surface tension", "I"),
        Output(Property.PrandtlNumber, "Prandtl", "-", "Prandtl number"),
        Output(Property.KinematicViscosity, "kinematic_viscosity", "m^2/s", "Kinematic viscosity"),
        Output(Property.ThermalDiffusivity, "thermal_diffusivity", "m^2/s", "Thermal diffusivity"),

        // ---- Electrical properties. The original has none. ----
        Output(Property.DielectricConstant, "dielectric_constant", "-", "Static dielectric constant"),

        // ---- The reduced Helmholtz energy: "alpha0" is the ideal-gas part and "alphar" the residual part. ----
        Output(Property.ResidualHelmholtz, "alphar", "-", "Residual reduced Helmholtz energy"),
        Output(Property.ResidualHelmholtzTau, "dalphar_dtau_constdelta", "-", "First tau derivative of alphar"),
        Output(Property.ResidualHelmholtzDelta, "dalphar_ddelta_consttau", "-", "First delta derivative of alphar"),
        Output(Property.IdealHelmholtz, "alpha0", "-", "Ideal-gas reduced Helmholtz energy"),
        Output(Property.IdealHelmholtzTau, "dalpha0_dtau_constdelta", "-", "First tau derivative of alpha0"),
        Output(Property.IdealHelmholtzDelta, "dalpha0_ddelta_consttau", "-", "First delta derivative of alpha0"),
        Output(Property.IdealHelmholtzDeltaDelta, "d2alpha0_ddelta2_consttau", "-",
            "Second delta derivative of alpha0"),
        Output(Property.IdealHelmholtzDeltaDeltaDelta, "d3alpha0_ddelta3_consttau", "-",
            "Third delta derivative of alpha0"),

        // ---- Constants of the fluid. ----
        Constant(Property.MolarMass, "molar_mass", "kg/mol", "Molar mass", "M", "molarmass", "molemass"),
        Constant(Property.GasConstant, "gas_constant", "J/mol/K", "Molar gas constant"),
        Constant(Property.AcentricFactor, "acentric", "-", "Acentric factor"),
        Constant(Property.CriticalTemperature, "T_critical", "K", "Critical temperature", "Tcrit"),
        Constant(Property.CriticalPressure, "p_critical", "Pa", "Critical pressure", "pcrit", "Pcrit"),
        Constant(Property.CriticalMolarDensity, "rhomolar_critical", "mol/m^3", "Critical molar density"),
        Constant(Property.CriticalMassDensity, "rhomass_critical", "kg/m^3", "Critical mass density", "rhocrit"),
        Constant(Property.ReducingTemperature, "T_reducing", "K", "Temperature of the reducing point"),
        Constant(Property.ReducingPressure, "p_reducing", "Pa", "Pressure of the reducing point"),
        Constant(Property.ReducingMolarDensity, "rhomolar_reducing", "mol/m^3", "Molar density of the reducing point"),
        Constant(Property.ReducingMassDensity, "rhomass_reducing", "kg/m^3", "Mass density of the reducing point"),
        Constant(Property.TriplePointTemperature, "T_triple", "K", "Triple-point temperature", "Ttriple"),
        Constant(Property.TriplePointPressure, "p_triple", "Pa", "Triple-point pressure", "ptriple"),
        Constant(Property.MinimumTemperature, "T_min", "K", "Lowest temperature of the model", "Tmin"),
        Constant(Property.MaximumTemperature, "T_max", "K", "Highest temperature of the model", "Tmax"),
        Constant(Property.MinimumPressure, "P_min", "Pa", "Lowest pressure of the model", "pmin"),
        Constant(Property.MaximumPressure, "P_max", "Pa", "Highest pressure of the model", "pmax"),
        Constant(Property.DipoleMoment, "dipole_moment", "C-m", "Dipole moment"),
        Constant(Property.EnthalpyOfFormation, "HFORMATION", "J/mol",
            "Enthalpy of formation of the ideal gas at 298.15 K"),
        Constant(Property.MinimumFraction, "fraction_min", "-", "Lowest fraction of an incompressible solution"),
        Constant(Property.MaximumFraction, "fraction_max", "-", "Highest fraction of an incompressible solution"),
        Constant(Property.FreezingTemperature, "T_freeze", "K", "Freezing temperature of an incompressible solution"),
        Constant(Property.GlobalWarmingPotential20, "GWP20", "-", "Global warming potential over 20 years"),
        Constant(Property.GlobalWarmingPotential100, "GWP100", "-", "Global warming potential over 100 years"),
        Constant(Property.GlobalWarmingPotential500, "GWP500", "-", "Global warming potential over 500 years"),
        Constant(Property.OzoneDepletionPotential, "ODP", "-", "Ozone depletion potential"),
        Constant(Property.FlammabilityHazard, "FH", "-", "Flammability hazard class"),
        Constant(Property.HealthHazard, "HH", "-", "Health hazard class"),
        Constant(Property.PhysicalHazard, "PH", "-", "Physical hazard class"),
    ];

    // Every program needs these at its first call. A frozen dictionary would take longer to create than it could ever save.
    private static readonly Dictionary<string, PropertyDescription> s_byName = IndexByName();

    private static readonly Dictionary<Property, PropertyDescription> s_byProperty =
        s_descriptions.ToDictionary(description => description.Property);

    /// <summary>Every accepted name, including aliases and upper-case forms, in ordinal order.</summary>
    public static IReadOnlyList<string> AllNames { get; } =
        Array.AsReadOnly(s_byName.Keys.Order(StringComparer.Ordinal).ToArray());

    public static PropertyDescription Describe(Property property) => s_byProperty[property];

    /// <exception cref="UnknownPropertyException">There is no property with this name.</exception>
    public static PropertyDescription Describe(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return s_byName.GetValueOrDefault(name)
            ?? throw new UnknownPropertyException($"There is no property named '{name}'. Names are case sensitive.");
    }

    public static bool TryFind(string name, out Property property)
    {
        bool found = s_byName.TryGetValue(name, out PropertyDescription? description);
        property = found ? description!.Property : default;
        return found;
    }

    public static bool IsConstant(Property property) => Describe(property).IsConstant;

    private static Dictionary<string, PropertyDescription> IndexByName()
    {
        var index = new Dictionary<string, PropertyDescription>(StringComparer.Ordinal);
        foreach (PropertyDescription description in s_descriptions)
        {
            foreach (string name in description.Aliases.Prepend(description.Name))
            {
                index[name] = description;
                index[name.ToUpperInvariant()] = description;
            }
        }

        return index;
    }

    private static PropertyDescription Input(
        Property property, string name, string units, string meaning, params string[] aliases) =>
        new(property, name, units, meaning, IsInput: true, IsConstant: false, Array.AsReadOnly(aliases));

    private static PropertyDescription Output(
        Property property, string name, string units, string meaning, params string[] aliases) =>
        new(property, name, units, meaning, IsInput: false, IsConstant: false, Array.AsReadOnly(aliases));

    private static PropertyDescription Constant(
        Property property, string name, string units, string meaning, params string[] aliases) =>
        new(property, name, units, meaning, IsInput: false, IsConstant: true, Array.AsReadOnly(aliases));
}
