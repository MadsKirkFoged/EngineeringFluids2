namespace CoolPropSharp.Tests.Cubics;

/// <summary>
/// The smallest useful UNIFAC library. The parameters for acetone with n-pentane are those of a test in the source of CoolProp
/// 8.1.0, which names the example in B. E. Poling, J. M. Prausnitz and J. P. O'Connell, The Properties of Gases and Liquids,
/// 5th edition, as their origin. The book itself was not at hand. n-Hexane has the same groups as n-pentane.
/// </summary>
internal static class UnifacExample
{
    public const string Groups = """
        [
          {"sgi": 1, "mgi": 1, "R_k": 0.9011, "Q_k": 0.848},
          {"sgi": 2, "mgi": 1, "R_k": 0.6744, "Q_k": 0.540},
          {"sgi": 18, "mgi": 9, "R_k": 1.6724, "Q_k": 1.488}
        ]
        """;

    public const string Interactions = """
        [
          {"mgi1": 1, "mgi2": 9, "a_ij": 476.4, "a_ji": 26.76, "b_ij": 0, "b_ji": 0, "c_ij": 0, "c_ji": 0}
        ]
        """;

    public const string Components = """
        [
          {"name": "Acetone", "Tc": 508.1, "pc": 4700000, "acentric": 0.3071, "molemass": 0.05808,
           "groups": [{"count": 1, "sgi": 1}, {"count": 1, "sgi": 18}]},
          {"name": "n-Pentane", "Tc": 469.7, "pc": 3370000, "acentric": 0.251, "molemass": 0.07215,
           "groups": [{"count": 2, "sgi": 1}, {"count": 3, "sgi": 2}]},
          {"name": "n-Hexane", "Tc": 507.6, "pc": 3025000, "acentric": 0.3013, "molemass": 0.0861754,
           "groups": [{"count": 2, "sgi": 1}, {"count": 4, "sgi": 2}]}
        ]
        """;

    /// <summary>The library with the parameters of the example.</summary>
    public static UnifacLibrary Published { get; } = UnifacLibrary.Parse(Groups, Interactions, Components);

    /// <summary>
    /// The same with additional numbers that let the interactions depend on temperature in every possible way. They have no
    /// meaning. All recorded results of the original were calculated with them.
    /// </summary>
    public static UnifacLibrary Library { get; } = Published
        .WithInteraction(1, 9, new UnifacInteraction(476.4, 0.1, 0.0005))
        .WithInteraction(9, 1, new UnifacInteraction(26.76, -0.2, -0.0003));

    public static CubicModel AcetoneWithPentane(double acetone) => CubicModel.CreateVtpr(
        Library, [Library.Find("Acetone"), Library.Find("n-Pentane")], new Composition(acetone, 1 - acetone));
}
