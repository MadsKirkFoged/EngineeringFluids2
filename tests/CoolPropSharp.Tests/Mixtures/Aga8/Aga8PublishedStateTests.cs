using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Aga8;

/// <summary>The DETAIL equation against the values of NIST, https://github.com/usnistgov/AGA8.</summary>
[TestClass]
public class Aga8PublishedStateTests
{
    private static readonly MixtureOptions s_withoutLimits = new() { CheckLimits = false };

    /// <summary>The mole fractions of the check value in the programs of NIST, in the order of the components.</summary>
    internal static readonly Composition GasWithAllComponents = new(
        0.77824, 0.02, 0.06, 0.08, 0.03, 0.0015, 0.003, 0.0005, 0.00165, 0.00215, 0.00088,
        0.00024, 0.00015, 0.00009, 0.004, 0.005, 0.002, 0.0001, 0.0025, 0.007, 0.001);

    [TestMethod]
    [DataRow(Property.MolarDensity, 12807.92403648801)]
    [DataRow(Property.CompressibilityFactor, 1.173801364147326)]
    [DataRow(Property.MolarInternalEnergy, -2739.134175817231)]
    [DataRow(Property.MolarEnthalpy, 1164.699096269404)]
    [DataRow(Property.MolarEntropy, -38.54882684677111)]
    [DataRow(Property.MolarIsochoricHeatCapacity, 39.12076154430332)]
    [DataRow(Property.MolarIsobaricHeatCapacity, 58.54617672380667)]
    [DataRow(Property.SpeedOfSound, 712.6393684057903)]
    [DataRow(Property.MolarGibbsEnergy, 16584.22983497785)]
    [DataRow(Property.IsentropicExpansionCoefficient, 2.672509225184606)]
    [DataRow(Property.MolarMass, 0.02054333051)]
    public void A_gas_of_all_components_has_the_check_value(Property property, double expected)
    {
        MixtureState state = CheckState();

        Assert.AreEqual(expected, state[property], 2e-14 * Math.Abs(expected));
    }

    [TestMethod]
    public void The_derivatives_have_the_check_values()
    {
        MixtureState state = CheckState();

        double jouleThomson = state.PartialDerivative(Property.Temperature, Property.Pressure, Property.MolarEnthalpy);
        double slope = state.PartialDerivative(Property.Pressure, Property.MolarDensity, Property.Temperature);

        Assert.AreEqual(7.432969304794577e-8, jouleThomson, 1e-21);
        Assert.AreEqual(6971.387690924090, slope, 1e-9);
    }

    /// <summary>Every pair of the 21 components is there, so a wrong parameter of a pair would be noticed.</summary>
    [TestMethod]
    public void Every_pair_of_components_agrees_with_NIST()
    {
        // The table has 8 digits.
        const double Tolerance = 5e-7;
        var pairs = new HashSet<string>();
        foreach (string[] line in Lines("BinaryMixtures.txt").Select(line => line.Split(',')))
        {
            pairs.Add(line[0] + line[1]);
            var gas = Aga8DetailModel.Create([line[0], line[1]], new Composition(0.5, 0.5), s_withoutLimits);

            AssertState(gas, [.. line.Skip(2).Select(Number)], Tolerance, 0, string.Join(' ', line));
        }

        Assert.AreEqual(21 * 20 / 2, pairs.Count);
    }

    [TestMethod]
    public void Natural_gases_agree_with_NIST()
    {
        // The table has 4 decimals.
        const double Tolerance = 5e-6;
        const double Rounding = 1e-4;
        Aga8DetailModel? gas = null;
        foreach (string line in Lines("NaturalGases.txt"))
        {
            if (line.StartsWith("gas", StringComparison.Ordinal))
            {
                string[][] parts = [.. line.Split(": ")[1].Split(", ").Select(part => part.Split(' '))];
                gas = Aga8DetailModel.Create(
                    [.. parts.Select(part => part[0])],
                    Composition.FromAmounts([.. parts.Select(part => Number(part[1]))]),
                    s_withoutLimits);
            }
            else
            {
                AssertState(gas!, [.. line.Split(',').Select(Number)], Tolerance, Rounding, line);
            }
        }
    }

    internal static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    internal static IEnumerable<string> Lines(string file) =>
        File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Mixtures", "Aga8", file)).Where(line => !line.StartsWith('#'));

    private static MixtureState CheckState() => Aga8DetailModel
        .Create(Aga8DetailModel.AllComponents, GasWithAllComponents)
        .StateAt(Property.Temperature, 400, Property.Pressure, 50e6, Phase.Gas);

    /// <param name="gas">The gas.</param>
    /// <param name="numbers">T in K, density in mol/L, p in MPa, cv and cp in J/(mol·K), speed of sound in m/s.</param>
    /// <param name="tolerance">The relative tolerance.</param>
    /// <param name="rounding">What is allowed in addition, in the units of the numbers.</param>
    /// <param name="message">Tells which state it is.</param>
    private static void AssertState(
        Aga8DetailModel gas, double[] numbers, double tolerance, double rounding, string message)
    {
        // Most of these states are not gases, so the phase must be imposed.
        MixtureState state = gas.StateAt(
            Property.Temperature, numbers[0], Property.MolarDensity, numbers[1] * 1000, Phase.Gas);

        AssertClose(numbers[2], state.Pressure / 1e6);
        AssertClose(numbers[3], state[Property.MolarIsochoricHeatCapacity]);

        // Where the pressure hardly rises with the density, these two depend on digits that the table does not have.
        double slope = state.PartialDerivative(Property.Pressure, Property.MolarDensity, Property.Temperature);
        if (rounding == 0 || slope > 0.2 * 8.31451 * state.Temperature)
        {
            AssertClose(numbers[4], state[Property.MolarIsobaricHeatCapacity]);
            if (numbers[5] > 0)
            {
                AssertClose(numbers[5], state.SpeedOfSound);
            }
        }

        void AssertClose(double expected, double actual) =>
            Assert.AreEqual(expected, actual, tolerance * Math.Abs(expected) + rounding, message);
    }
}
