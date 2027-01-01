namespace CoolPropSharp.PcSaft;

/// <summary>Constants of nature in the units of PC-SAFT, with the values of the original.</summary>
internal static class PhysicalConstants
{
    /// <summary>In J/K. Exact by the definition of the kelvin since 2019.</summary>
    public const double Boltzmann = 1.380649e-23;

    /// <summary>In 1/mol. Exact by the definition of the mole since 2019.</summary>
    public const double Avogadro = 6.02214076e23;

    /// <summary>In J/(mol·K).</summary>
    public const double Gas = Boltzmann * Avogadro;

    /// <summary>In C. This is the value of CODATA 2014. That of 2019 differs by 1e-9 of it.</summary>
    public const double ElementaryCharge = 1.6021766208e-19;

    /// <summary>Permittivity of the vacuum in C/(V·angstrom).</summary>
    public const double VacuumPermittivity = 8.854187817e-22;

    /// <summary>Molecules per cubic angstrom that make one mol/m³.</summary>
    public const double MoleculesPerCubicAngstrom = Avogadro / 1e30;
}
