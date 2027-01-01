using System.Collections.Immutable;
using CoolPropSharp.PcSaft;

namespace CoolPropSharp;

/// <summary>The parameters of one substance in PC-SAFT.</summary>
/// <remarks>
/// PC-SAFT sees a molecule as a chain of spherical segments. The segments attract each other, and a molecule can also
/// have a dipole moment, sites that form hydrogen bonds, or an electric charge.
/// </remarks>
public sealed record PcSaftComponent
{
    /// <summary>The CAS registry number of water, which has equations of its own for some parameters.</summary>
    internal const string WaterCasNumber = "7732-18-5";

    /// <summary>All 180 substances that come with the library, in the order of the data file.</summary>
    public static IReadOnlyList<PcSaftComponent> All => PcSaftLibrary.Shipped.Components;

    /// <summary>Main name in capital letters, for example "METHANE".</summary>
    public required string Name { get; init; }

    /// <summary>CAS registry number.</summary>
    public required string CasNumber { get; init; }

    /// <summary>Other names under which the substance can be found.</summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];

    /// <summary>In kg/mol.</summary>
    public required double MolarMass { get; init; }

    /// <summary>Number of segments m of a molecule. It is an average and does not have to be a whole number.</summary>
    public required double SegmentNumber { get; init; }

    /// <summary>
    /// Diameter sigma of a segment in angstrom (1e-10 m). Not used for water, whose diameter depends on temperature.
    /// </summary>
    public required double SegmentDiameter { get; init; }

    /// <summary>Depth of the attraction between two segments, divided by the Boltzmann constant: u/k in K.</summary>
    public required double DispersionEnergy { get; init; }

    /// <summary>Hydrogen bonds, or null when the substance forms none.</summary>
    public PcSaftAssociation? Association { get; init; }

    /// <summary>Dipole moment in debye (3.336e-30 C·m).</summary>
    public double DipoleMoment { get; init; }

    /// <summary>Number of dipoles of a molecule.</summary>
    public double DipoleNumber { get; init; }

    /// <summary>Electric charge in units of the charge of a proton.</summary>
    public double Charge { get; init; }

    /// <summary>Where the parameters were published, as a key of the BibTeX library of CoolProp.</summary>
    public string? Reference { get; init; }

    internal bool IsWater => CasNumber == WaterCasNumber;

    internal bool IsIon => Charge != 0;

    internal bool IsDipolar => DipoleMoment != 0 && DipoleNumber != 0;

    /// <summary>Finds one of the substances that come with the library.</summary>
    /// <param name="name">Name, alias or CAS number. Names are written in capital letters.</param>
    /// <exception cref="UnknownFluidException">There are no parameters for this substance.</exception>
    public static PcSaftComponent Find(string name) => PcSaftLibrary.Shipped.Find(name);

    /// <summary>The name of the substance.</summary>
    public override string ToString() => Name;
}

/// <summary>The parameters of the hydrogen bonds between two molecules of the same substance.</summary>
/// <param name="Energy">Strength of a bond, divided by the Boltzmann constant: u_AB/k in K.</param>
/// <param name="Volume">Volume kappa_AB in which two sites bond, relative to that of a segment.</param>
/// <param name="Scheme">
/// Number and kinds of the sites, in the notation of Huang and Radosz, Ind. Eng. Chem. Res. 29 (1990) 2284: "1", "2A",
/// "2B", "3A", "3B", "4A", "4B" or "4C". Several groups in one molecule are joined with a plus sign, as in "2B+2B".
/// </param>
public sealed record PcSaftAssociation(double Energy, double Volume, string Scheme)
{
    /// <summary>The sites of one molecule.</summary>
    internal ImmutableArray<AssociationSite> Sites { get; } = AssociationSites.Of(Scheme);
}

/// <summary>How much the attraction between two different substances differs from the average of both.</summary>
/// <param name="Kij">The interaction parameter k_ij at 0 K: the attraction is multiplied by 1 - k_ij.</param>
/// <param name="KijPerKelvin">Its change with temperature in 1/K.</param>
public sealed record PcSaftInteraction(double Kij, double KijPerKelvin = 0);
