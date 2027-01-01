using CoolPropSharp.PcSaft;
using CoolPropSharp.PcSaft.Contributions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.PcSaft;

/// <summary>
/// The schemes of hydrogen bonds. For a pure substance the part of the sites that is free has a closed formula: S. H. Huang and
/// M. Radosz, Ind. Eng. Chem. Res. 29 (1990) 2284, table VII. The library solves the law of mass action instead.
/// </summary>
[TestClass]
public class AssociationSchemeTests
{
    [TestMethod]
    [DataRow(300.0, 12000.0)]
    [DataRow(400.0, 3000.0)]
    public void Every_scheme_agrees_with_its_closed_formula(double temperature, double density)
    {
        double k = MassActionConstant(temperature, density);

        // X is the part of the equal sites that is free. In "3B" and "4B" one site of the other kind is left.
        double SelfBonding(int count) => (-1 + Math.Sqrt(1 + 4 * count * k)) / (2 * count * k);
        double threeB = (-(1 - k) + Math.Sqrt((1 + k) * (1 + k) + 4 * k)) / (4 * k);
        double fourB = (-(1 - 2 * k) + Math.Sqrt((1 + 2 * k) * (1 + 2 * k) + 4 * k)) / (6 * k);
        (string Scheme, double Expected)[] cases =
        [
            ("2A", 2 * Part(SelfBonding(2))),
            ("3A", 3 * Part(SelfBonding(3))),
            ("4A", 4 * Part(SelfBonding(4))),
            ("2B", 2 * Part(SelfBonding(1))),
            ("3B", 2 * Part(threeB) + Part(2 * threeB - 1)),
            ("4B", 3 * Part(fourB) + Part(3 * fourB - 2)),
            ("4C", 4 * Part(SelfBonding(2))),
            ("2B+2B", 4 * Part(SelfBonding(2))),
        ];
        foreach ((string scheme, double expected) in cases)
        {
            Assert.AreEqual(expected, EnergyOf(scheme, temperature, density), 1e-12 * Math.Abs(expected), scheme);
        }
    }

    /// <summary>What a site contributes to A/(n R T) if the part X of these sites is free.</summary>
    private static double Part(double x) => Math.Log(x) - x / 2 + 0.5;

    /// <summary>rho Delta. A single site with X² rho Delta = 1 - X tells it.</summary>
    private static double MassActionConstant(double temperature, double density)
    {
        double energy = EnergyOf("1", temperature, density);
        (double low, double high) = (0, 1);
        for (int i = 0; i < 100; i++)
        {
            double middle = (low + high) / 2;
            (low, high) = Part(middle) < energy ? (middle, high) : (low, middle);
        }

        return (1 - low) / (low * low);
    }

    private static double EnergyOf(string scheme, double temperature, double density)
    {
        var component = new PcSaftComponent
        {
            Name = "TEST",
            CasNumber = "0-0-0",
            MolarMass = 0.05,
            SegmentNumber = 2,
            SegmentDiameter = 3.4,
            DispersionEnergy = 220,
            Association = new PcSaftAssociation(1800, 0.02, scheme),
        };
        var equation = new PcSaftEquation([component], new PcSaftInteraction[1, 1]);
        return new Association().EnergyOf(equation.CreateMixture(temperature, density, [1])).Value;
    }
}
