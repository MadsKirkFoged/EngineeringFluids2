using CoolPropSharp.PcSaft;
using CoolPropSharp.PcSaft.Contributions;

namespace CoolPropSharp.Tests.PcSaft;

/// <summary>Mixtures that together need every contribution, alone and in combination with others.</summary>
internal static class SampleMixtures
{
    /// <summary>One mixture with a temperature in K, a density in mol/m³ and its mole fractions.</summary>
    public sealed record Sample(
        string Name, string[] Components, double[] Fractions, double Temperature, double Density)
    {
        public PcSaftModel Model { get; init; } =
            PcSaftModel.Create(
                [.. Components.Select(PcSaftComponent.Find)], new Composition(Fractions), InventedPairs(Fractions.Length));

        public PcSaftEquation Equation => Model.Equation;

        public override string ToString() => Name;
    }

    /// <summary>
    /// An interaction for every pair of components. It depends on temperature, so that this dependence is tested too.
    /// </summary>
    private static Dictionary<(int, int), PcSaftInteraction> InventedPairs(int componentCount) =>
        Enumerable.Range(0, componentCount).SelectMany(j => Enumerable.Range(0, j).Select(i => (i, j)))
            .ToDictionary(pair => pair, pair => new PcSaftInteraction(0.03 + 0.01 * pair.i, 1e-4));

    public static readonly Sample[] All =
    [
        new("short chain", ["METHANE"], [1], 180, 18000),
        new("chains", ["METHANE", "N-HEXANE"], [0.4, 0.6], 300, 8000),
        new("thin gas of chains", ["METHANE", "N-HEXANE"], [0.4, 0.6], 300, 1e-3),
        new("dipoles", ["DIMETHYL ETHER"], [1], 300, 14000),
        new("two kinds of dipoles", ["DIMETHYL ETHER", "ACETONE"], [0.4, 0.6], 300, 14500),
        new("dipoles and chains", ["ACETONE", "N-HEXANE"], [0.3, 0.7], 320, 9000),
        new("association", ["METHANOL"], [1], 310, 24000),
        new("association, two sites per kind", ["WATER"], [1], 325, 54794),
        new("cross-association", ["METHANOL", "1-PROPANOL"], [0.35, 0.65], 330, 15000),
        new("association in gas", ["METHANOL", "ACETIC ACID"], [0.5, 0.5], 400, 50),
        new("association with an inert substance", ["METHANOL", "CYCLOHEXANE"], [0.3, 0.7], 327, 10000),
        new("water with another associating substance", ["WATER", "ACETIC ACID"], [0.7, 0.3], 350, 30000),
        new("association and dipoles", ["METHANOL", "ACETONE"], [0.45, 0.55], 315, 16000),
        new("water, dipoles and chains", ["WATER", "ACETONE", "METHANE"], [0.5, 0.3, 0.2], 340, 20000),
        new("ions in water", ["Na+", "Cl-", "WATER"], [0.05, 0.05, 0.9], 320, 54000),
        new("ions of different charge in hot water", ["Ca2+", "Cl-", "WATER"], [0.02, 0.04, 0.94], 400, 50000),
        new("ions, association and chains", ["Na+", "Cl-", "WATER", "METHANOL"], [0.02, 0.02, 0.8, 0.16], 310, 45000),
        new("everything", ["Na+", "Cl-", "WATER", "ACETONE"], [0.01, 0.01, 0.85, 0.13], 330, 40000),
    ];

    public static readonly IContribution[] Contributions =
        [new HardChain(), new Dispersion(), new Dipole(), new Association(), new IonicAtmosphere()];
}
