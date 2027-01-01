using System.Collections.Immutable;

namespace CoolPropSharp.PcSaft;

/// <summary>The kind of a place on a molecule where a hydrogen bond can form.</summary>
internal enum AssociationSite
{
    /// <summary>Bonds with every other site.</summary>
    Any,

    /// <summary>Gives a hydrogen atom, so it bonds with acceptors.</summary>
    Donor,

    /// <summary>Has a free pair of electrons, so it bonds with donors.</summary>
    Acceptor,
}

/// <summary>
/// The association schemes of S. H. Huang and M. Radosz, Ind. Eng. Chem. Res. 29 (1990) 2284, table VII.
/// </summary>
internal static class AssociationSites
{
    private const AssociationSite Any = AssociationSite.Any;
    private const AssociationSite Donor = AssociationSite.Donor;
    private const AssociationSite Acceptor = AssociationSite.Acceptor;

    /// <summary>Returns the sites of a molecule.</summary>
    /// <param name="schemes">One scheme such as "2B", or several that are joined with a plus sign.</param>
    /// <exception cref="ArgumentException">There is no such scheme.</exception>
    public static ImmutableArray<AssociationSite> Of(string schemes) =>
        [.. schemes.Split('+').SelectMany(OfGroup)];

    public static bool CanBond(AssociationSite a, AssociationSite b) => a == Any || b == Any || a != b;

    private static AssociationSite[] OfGroup(string scheme) => scheme switch
    {
        "1" => [Any],
        "2A" => [Any, Any],
        "3A" => [Any, Any, Any],
        "4A" => [Any, Any, Any, Any],
        "2B" => [Acceptor, Donor],
        "3B" => [Acceptor, Acceptor, Donor],
        "4B" => [Acceptor, Donor, Donor, Donor], // Ammonia: three hydrogen atoms and one pair of electrons.
        "4C" => [Acceptor, Acceptor, Donor, Donor], // Water: two of each.
        _ => throw new ArgumentException($"There is no association scheme '{scheme}'.", nameof(scheme)),
    };
}
