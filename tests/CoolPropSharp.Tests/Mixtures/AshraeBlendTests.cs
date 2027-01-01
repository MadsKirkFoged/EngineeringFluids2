using System.Globalization;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Mixtures.Interactions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>
/// Checks refrigerant blends against bubble and dew temperatures at 101325 Pa in the fact sheet "Update on New Refrigerants
/// Designations and Safety Classifications" of ASHRAE and UNEP, August 2023. It gives 0.1 K, and calculated values as well.
/// </summary>
[TestClass]
public sealed class AshraeBlendTests
{
    private const double KelvinAtZeroCelsius = 273.15;

    /// <summary>In K.</summary>
    private const double UsualTolerance = 0.65;

    /// <summary>
    /// Name, bubble temperature and dew temperature in degrees Celsius. In the row of R466A the columns are mixed up: -61.1 and
    /// -51.7 are the same temperature in two units, and so are -59.8 and -51.0. The dew temperature of R451B is that in degrees
    /// Fahrenheit, -23.1, because the other column repeats the bubble temperature.
    /// </summary>
    private const string Published = """
        407F -46.1 -39.7;407G -29.2 -27.2;407H -44.7 -37.6;407I -39.8 -33.0;417B -44.9 -41.5;417C -32.7 -29.2;419B -37.4 -31.5;
        422E -41.8 -36.4;427C -45.9 -39.4;436C -41.5 -39.5;439A -52.0 -51.8;440A -25.5 -24.3;441A -41.9 -20.4;442A -46.5 -39.9;
        443A -44.8 -41.2;444A -34.3 -24.3;444B -44.6 -34.9;445A -50.3 -23.5;446A -49.4 -44.0;447A -49.3 -44.2;447B -50.1 -46.0;
        448A -45.9 -39.8;448B -44.1 -37.4;449A -46.0 -39.9;449B -46.1 -40.2;449C -44.6 -38.1;450A -23.4 -22.8;451A -30.8 -30.5;
        451B -31.0 -30.6;452A -47.0 -43.2;452B -51.0 -50.3;452C -47.5 -44.2;453A -42.2 -35.0;454A -48.4 -41.6;454B -50.9 -50.0;
        454C -46.0 -37.8;455A -51.6 -39.1;456A -30.4 -25.6;457A -42.7 -35.5;457B -46.4 -40.4;457C -37.3 -32.1;457D -34.5 -31.0;
        458A -39.8 -32.4;459A -50.3 -48.6;459B -44.0 -36.1;460A -44.6 -37.2;460B -45.2 -37.1;460C -29.2 -26.0;461A -42.0 -37.0;
        462A -42.6 -36.6;463A -58.4 -46.9;464A -46.5 -36.9;465A -51.8 -40.0;466A -51.7 -51.0;467A -40.5 -33.3;468A -51.3 -39.0;
        468B -52.4 -36.8;468C -56.6 -46.2;469A -78.5 -61.5;470A -62.7 -35.6;470B -61.7 -31.4;471A -16.9 -13.8;472A -84.3 -61.5;
        472B -82.9 -54.8;473A -87.6 -83.0;474A -43.1 -36.4;475A -28.8 -28.3;476A -19.1 -16.1;477A -44.6 -37.2;477B -31.5 -23.1;
        478A -58.4 -37.4;479A -50.4 -44.7;480A -46.5 -21.7;481A -38.3 -30.5;482A -19.6 -17.0;483A -14.4 -4.8;484A -13.5 -4.1;
        511A -42.1 -42.1;512A -24.0 -24.0;513A -29.2 -29.2;513B -29.2 -29.2;514A 29.0 29.0;515A -18.9 -18.9;515B -19.0 -19.0;
        516A -29.4 -29.4
        """;

    /// <summary>
    /// Deviations of the bubble and the dew temperature in K, where one of them is larger than usual. It is not known which side is
    /// right. The largest ones are blends of carbon dioxide with R1234ze(E) or R227EA: a gas of which a little is dissolved.
    /// </summary>
    private static readonly Dictionary<string, (double Bubble, double Dew)> s_outliers = new()
    {
        ["443A"] = (-0.52, -1.01),
        ["444B"] = (0.02, 0.76),
        ["445A"] = (-8.67, 0.12),
        ["447B"] = (0.41, 1.11),
        ["451A"] = (1.11, 0.81),
        ["451B"] = (1.29, 0.90),
        ["457C"] = (0.80, 0.37),
        ["457D"] = (0.86, 0.35),
        ["459B"] = (-0.70, 0.23),
        ["460C"] = (1.49, 1.24),
        ["463A"] = (-1.55, 0.03),
        ["464A"] = (0.77, 1.49),
        ["470A"] = (-4.08, -0.15),
        ["470B"] = (-5.61, -0.27),
        ["474A"] = (3.14, 0.68),
        ["478A"] = (-2.15, 0.25),
        ["479A"] = (3.66, 2.09),
        ["480A"] = (-10.26, -0.20),
    };

    /// <summary>These need an estimate.</summary>
    private static readonly string[] s_incomplete =
        ["446A", "453A", "458A", "461A", "468A", "468B", "468C", "473A", "481A", "482A", "484A"];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Bubble_and_dew_temperatures_are_those_of_ASHRAE_except_for_named_blends()
    {
        int usual = 0;
        var errors = new List<string>();
        foreach ((string name, double bubble, double dew) in Rows().Where(row => !s_incomplete.Contains(row.Name)))
        {
            (double ofBubble, double ofDew) = Deviations(name, bubble, dew, estimate: null);
            TestContext.WriteLine($"R{name}: {ofBubble:F2} K, {ofDew:F2} K");
            bool isOutlier = s_outliers.TryGetValue(name, out (double Bubble, double Dew) known);
            double tolerance = isOutlier ? 0.02 : UsualTolerance;
            if (!(Math.Abs(ofBubble - known.Bubble) <= tolerance && Math.Abs(ofDew - known.Dew) <= tolerance))
            {
                errors.Add($"R{name} {ofBubble:F2} {ofDew:F2}");
            }

            usual += isOutlier ? 0 : 1;
        }

        Assert.AreEqual(string.Empty, string.Join("; ", errors));
        Assert.AreEqual(56, usual);
    }

    /// <summary>No estimate is the best one for all blends.</summary>
    [TestMethod]
    [DataRow("446A", InteractionEstimate.LemmonMcLinden, 0.6)]
    [DataRow("446A", InteractionEstimate.Linear, 1.2)]
    [DataRow("482A", InteractionEstimate.LemmonMcLinden, 0.3)]
    [DataRow("482A", InteractionEstimate.Linear, 0.6)]
    [DataRow("473A", InteractionEstimate.LemmonMcLinden, 1.5)]
    [DataRow("473A", InteractionEstimate.Linear, 1.4)]
    [DataRow("468C", InteractionEstimate.LemmonMcLinden, 3.4)]
    [DataRow("468C", InteractionEstimate.Linear, 3.0)]
    [DataRow("484A", InteractionEstimate.LemmonMcLinden, 5.2)]
    [DataRow("484A", InteractionEstimate.Linear, 2.9)]
    public void Estimates_come_this_close_to_ASHRAE(string name, InteractionEstimate estimate, double tolerance)
    {
        (_, double bubble, double dew) = Rows().Single(row => row.Name == name);
        (double ofBubble, double ofDew) = Deviations(name, bubble, dew, estimate);

        TestContext.WriteLine($"{ofBubble:F2} K, {ofDew:F2} K");
        Assert.AreEqual(0, ofBubble, tolerance);
        Assert.AreEqual(0, ofDew, tolerance);
    }

    [TestMethod]
    public void Mole_fractions_and_molar_masses_of_the_added_blends_follow_from_the_published_mass_fractions()
    {
        DataNode[] blends = [.. Read("added_predefined_mixtures.json").Single().Children("mixtures")];
        string[] ofCoolProp = [.. Read("predefined_mixtures.json").Select(node => node.Text("name"))];

        Assert.AreEqual(36, blends.Length);
        foreach (DataNode blend in blends)
        {
            string name = blend.Text("name");
            Assert.IsFalse(ofCoolProp.Any(other => other.StartsWith(name, StringComparison.OrdinalIgnoreCase)), name);
            double[] percent = [.. blend.Numbers("mass_percent")];
            double[] molarMasses = [.. blend.Texts("fluids").Select(fluid => Fluid.LoadPure(fluid).Constant(Property.MolarMass))];
            Assert.AreEqual(100, percent.Sum(), 1e-10, name);

            double molarMass = 100 / percent.Zip(molarMasses, (share, mass) => share / mass).Sum();
            PredefinedMixture mixture = PredefinedMixtures.Find($"{name}.mix")!;
            for (int i = 0; i < percent.Length; i++)
            {
                Assert.AreEqual(percent[i] / 100 / molarMasses[i] * molarMass, mixture.Composition[i], 1e-12, name);
            }

            Assert.AreEqual(1, mixture.Composition.Sum(), 1e-14, name);
        }
    }

    private static IEnumerable<DataNode> Read(string file) => DataNode.ParseAll(DataArchive.ReadText($"mixtures/{file}"), file);

    private static IEnumerable<(string Name, double Bubble, double Dew)> Rows() =>
        from row in Published.Split(';', StringSplitOptions.TrimEntries)
        let parts = row.Split(' ')
        select (parts[0], Number(parts[1]), Number(parts[2]));

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    private static (double Bubble, double Dew) Deviations(
        string name, double bubble, double dew, InteractionEstimate? estimate)
    {
        PredefinedMixture blend = PredefinedMixtures.Find($"R{name}.mix")!;
        var model = MultiFluidModel.Create(
            blend.Fluids, blend.Composition, new MixtureOptions { EstimateForUnknownPairs = estimate });
        return (At(0) - bubble, At(1) - dew);

        double At(double quality) =>
            model.StateAt(Property.Pressure, 101325, Property.MolarQuality, quality).Temperature - KelvinAtZeroCelsius;
    }
}
