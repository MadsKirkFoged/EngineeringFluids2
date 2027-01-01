using System.Collections.Immutable;
using CoolPropSharp.PcSaft;
using CoolPropSharp.PcSaft.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PcSaft;

/// <summary>The fast searches for boiling substances must find what the thorough ones find, or nothing.</summary>
[TestClass]
public class PcSaftFastSearchTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property Q = Property.MolarQuality;

    private static readonly double[] s_onlyComponent = [1];

    [TestMethod]
    public void The_fast_search_for_a_vapour_pressure_agrees_with_the_thorough_one()
    {
        int missing = 0;
        int missingNextToCriticalPoint = 0;
        foreach (PcSaftEquation equation in NeutralSubstances())
        {
            double highest = PureCriticalPoint.Find(equation)?.Temperature ?? equation.TemperatureRange.Highest;
            foreach (double part in new[] { 0.3, 0.45, 0.6, 0.8, 0.95, 0.999, 1 - 1e-6 })
            {
                double temperature = part * highest;
                if (temperature < equation.TemperatureRange.Lowest)
                {
                    continue;
                }

                ImmutableArray<IsothermBranch> branches = new Isotherm(equation, temperature, s_onlyComponent).Branches;
                PhasePair? thorough = PureSaturation.FindThoroughly(branches[0], branches[1]);
                if (PureSaturation.FindFast(branches[0], branches[1]) is not { } fast)
                {
                    (part < 0.9999 ? ref missing : ref missingNextToCriticalPoint)++;
                }
                else
                {
                    string what = $"{equation.Components[0].Name} at {temperature} K";
                    double tolerance = part < 0.99 ? 1e-9 : 1e-7;
                    AssertAreClose(thorough!.Pressure, fast.Pressure, 1e-9, what);
                    AssertAreClose(thorough.Vapour.Density, fast.Vapour.Density, tolerance, what);
                    AssertAreClose(thorough.Liquid.Density, fast.Liquid.Density, tolerance, what);
                }
            }
        }

        // Next to the critical point the steps do not become small enough. This shows that the thorough search is still needed.
        Assert.IsTrue(missing < 20, $"{missing}");
        Assert.IsTrue(missingNextToCriticalPoint > 0);
    }

    [TestMethod]
    public void The_fast_search_for_a_boiling_temperature_agrees_with_the_vapour_pressure()
    {
        int found = 0;
        int all = 0;
        foreach (PcSaftEquation equation in NeutralSubstances())
        {
            if (PureCriticalPoint.Find(equation) is not { } critical)
            {
                continue;
            }

            foreach (double part in new[] { 0.45, 0.6, 0.8, 0.95, 0.9999 })
            {
                double temperature = part * critical.Temperature;
                double pressure = PureSaturation.FindAt(equation, temperature)!.Pressure;
                all++;
                if (PureBoilingPoint.Find(equation, critical, pressure, critical.Temperature) is { } fast)
                {
                    found++;
                    AssertAreClose(temperature, fast.Liquid.Temperature, 1e-10, equation.Components[0].Name);
                    AssertAreClose(pressure, fast.Pressure, 1e-11, equation.Components[0].Name);
                }
            }
        }

        Assert.IsTrue(found > 0.95 * all, $"{found} of {all}");
    }

    [TestMethod]
    [DataRow("PROPANE")]
    [DataRow("METHANOL")]
    [DataRow("ACETONE")]
    public void Below_the_range_of_the_fast_search_the_thorough_one_finds_the_boiling_temperature(string name)
    {
        PcSaftModel model = PcSaftModel.Create(name);
        PcSaftEquation equation = model.Equation;
        UniformPhase critical = PureCriticalPoint.Find(equation)!;
        double temperature = 0.35 * critical.Temperature;
        double pressure = model.StateAt(T, temperature, Q, 0).Pressure;

        Assert.IsNull(PureBoilingPoint.Find(equation, critical, pressure, critical.Temperature));
        AssertAreClose(temperature, model.StateAt(P, pressure, Q, 0).Temperature, 1e-10);
    }

    [TestMethod]
    public void A_pressure_above_the_critical_one_is_left_to_the_thorough_search()
    {
        PcSaftModel model = PcSaftModel.Create("PROPANE");
        UniformPhase critical = PureCriticalPoint.Find(model.Equation)!;
        double pressure = 1.001 * critical.Pressure;

        Assert.IsNull(PureBoilingPoint.Find(model.Equation, critical, pressure, critical.Temperature));
        Assert.ThrowsException<SolutionNotFoundException>(() => model.StateAt(P, pressure, Q, 0));
    }

    /// <summary>
    /// Close to the critical point of such a substance, a step of the fast search leads to a density at which the segments would
    /// overlap. The thorough search must still get its turn.
    /// </summary>
    [TestMethod]
    [DataRow(1.128, 3.923, 352.1, 1922, 0.00132, "2A", 133.14086503619194, 207.49857227076623)]
    [DataRow(1.391, 3.145, 354.5, 2177, 0.0152, "4B", 5.240150428628406, 231.09769098106045)]
    public void A_step_beyond_the_closest_packing_does_not_end_the_search(
        double segments, double diameter, double dispersion, double bond, double volume, string scheme, double pressure, double temperature)
    {
        var substance = new PcSaftComponent
        {
            Name = "TEST",
            CasNumber = "0-00-0",
            MolarMass = 0.05,
            SegmentNumber = segments,
            SegmentDiameter = diameter,
            DispersionEnergy = dispersion,
            Association = new PcSaftAssociation(bond, volume, scheme),
        };
        PcSaftModel model = PcSaftModel.Create([substance], new Composition(1));

        AssertAreClose(temperature, model.StateAt(P, pressure, Q, 0.5).Temperature, 1e-9);
    }

    /// <summary>
    /// The gas over cold acetic acid is so thin that an isotherm has no point there, but its molecules still form bonds. The
    /// deviation from an ideal gas falls with the square root of density or faster, without a jump.
    /// </summary>
    [TestMethod]
    public void A_very_thin_gas_with_strong_bonds_is_not_taken_for_ideal()
    {
        PcSaftModel model = PcSaftModel.Create("ACETIC ACID");
        double previous = 1;
        for (double temperature = 200; temperature > 110; temperature -= 5)
        {
            PhasePair pair = PureSaturation.FindAt(model.Equation, temperature)!;
            double deviation = 1 - pair.Vapour.CompressibilityFactor;

            Assert.IsTrue(deviation > 0.2 * previous * (previous < 1 ? 1 : 0) && deviation < previous, $"{temperature} K");
            AssertAreClose(pair.Pressure, pair.Vapour.Pressure, 1e-12);
            previous = deviation;
        }
    }

    [TestMethod]
    public void Equal_sites_of_a_molecule_can_be_counted_or_listed()
    {
        // Two donors and two acceptors with the constant K each, or one of each kind with a count of two: X (1 + 2 K X) = 1.
        const double Constant = 3.7;
        var listed = new Differentiable[4, 4];
        var counted = new Differentiable[2, 2];
        for (int a = 0; a < 4; a++)
        {
            for (int b = 0; b < 4; b++)
            {
                listed[a, b] = a / 2 != b / 2 ? Constant * Differentiable.Variable(1) : 0;
            }
        }

        counted[0, 1] = counted[1, 0] = 2 * Constant * Differentiable.Variable(1);

        Differentiable one = CoolPropSharp.PcSaft.Contributions.UnbondedSites.Solve(listed)[3];
        Differentiable other = CoolPropSharp.PcSaft.Contributions.UnbondedSites.Solve(counted)[1];

        AssertAreClose((Math.Sqrt(1 + 8 * Constant) - 1) / (4 * Constant), other.Value, 1e-14);
        AssertAreClose(one.Value, other.Value, 1e-14);
        AssertAreClose(one.First, other.First, 1e-13);
        AssertAreClose(one.Second, other.Second, 1e-13);
    }

    private static IEnumerable<PcSaftEquation> NeutralSubstances() => PcSaftComponent.All
        .Where(component => !component.IsIon)
        .Select(component => new PcSaftEquation([component], new PcSaftInteraction[1, 1]));
}
