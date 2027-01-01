namespace ReferenceComparison.Suites;

/// <summary>
/// Every output of the original, by its main name. Source: table 5.1 of docs/behaviour/05-high-level-api.md.
/// </summary>
internal static class ParameterTable
{
    /// <summary>Outputs that belong to the fluid and need no condition.</summary>
    public static readonly string[] Constants =
    [
        "gas_constant", "molar_mass", "acentric", "rhomolar_reducing", "rhomolar_critical", "T_reducing", "T_critical",
        "rhomass_reducing", "rhomass_critical", "p_critical", "p_reducing", "T_triple", "p_triple", "T_min", "T_max",
        "P_max", "P_min", "dipole_moment", "HFORMATION", "fraction_min", "fraction_max", "T_freeze",
        "GWP20", "GWP100", "GWP500", "FH", "HH", "PH", "ODP",
    ];

    /// <summary>Outputs that follow from the equation of state at a condition.</summary>
    public static readonly string[] StateProperties =
    [
        "T", "P", "Q", "Qmass", "Tau", "Delta", "Dmolar", "Hmolar", "Smolar", "Cpmolar", "Cp0molar", "Cvmolar",
        "Umolar", "Gmolar", "Helmholtzmolar", "Hmolar_residual", "Smolar_residual", "Gmolar_residual",
        "Hmolar_idealgas", "Smolar_idealgas", "Umolar_idealgas", "Dmass", "Hmass", "Smass", "Cpmass", "Cp0mass",
        "Cvmass", "Umass", "Gmass", "Helmholtzmass", "Hmass_idealgas", "Smass_idealgas", "Umass_idealgas",
        "speed_of_sound", "isothermal_compressibility", "isobaric_expansion_coefficient",
        "isentropic_expansion_coefficient", "fundamental_derivative_of_gas_dynamics", "alphar",
        "dalphar_dtau_constdelta", "dalphar_ddelta_consttau", "alpha0", "dalpha0_dtau_constdelta",
        "dalpha0_ddelta_consttau", "d2alpha0_ddelta2_consttau", "d3alpha0_ddelta3_consttau",
        "Bvirial", "Cvirial", "dBvirial_dT", "dCvirial_dT", "Z", "PIP", "Phase",
    ];

    /// <summary>Outputs that come from separate transport correlations.</summary>
    public static readonly string[] TransportProperties = ["viscosity", "conductivity", "Prandtl", "surface_tension"];

    /// <summary>Short and alternative names of the outputs above.</summary>
    public static readonly string[] Aliases =
    [
        "M", "molarmass", "molemass", "Tcrit", "rhocrit", "pcrit", "Pcrit", "Ttriple", "ptriple", "Tmin", "Tmax",
        "pmax", "pmin", "D", "H", "S", "C", "O", "U", "G", "V", "L", "I", "A",
    ];

    /// <summary>Main names and aliases, each also in the upper-case form that the original accepts.</summary>
    public static IEnumerable<string> AllNames =>
        new[] { Constants, StateProperties, TransportProperties, Aliases }
            .SelectMany(names => names)
            .SelectMany(name => new[] { name, name.ToUpperInvariant() })
            .Distinct();
}
