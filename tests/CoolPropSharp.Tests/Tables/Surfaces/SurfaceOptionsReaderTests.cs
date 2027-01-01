using CoolPropSharp.Tables.Surfaces;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Surfaces;

/// <summary>The JSON options of a fluid string give the same options as the typed ones.</summary>
[TestClass]
public sealed class SurfaceOptionsReaderTests
{
    private static readonly FluidModel s_water = Fluid.Load("IF97::Water");

    [TestMethod]
    public void All_options_can_be_written_as_JSON()
    {
        const string Json = """
            {
                "schema": 1, "prebuild": true, "pmin": 1000,
                "grid": {"NT": 50, "NR": 60, "rank": 7},
                "properties": {"transport": "on"},
                "critical_patch": {
                    "mode": "fixed", "source": "IF97", "bbox": [0.9, 1.1, 0.8, 1.2], "tolerance": 1e-4, "metric": "D"
                }
            }
            """;

        (SurfaceOptions options, bool isPrebuilt) = SurfaceOptionsReader.Read(Json, FindSource);

        var expected = new SurfaceOptions
        {
            MinimumPressure = 1000,
            NodesAcross = 50,
            NodesAlong = 60,
            Rank = 7,
            CriticalPatch = new()
            {
                Mode = CriticalPatchMode.Fixed,
                Source = s_water,
                Box = new CriticalPatchBox(0.9, 1.1, 0.8, 1.2),
            },
        };
        Assert.AreEqual(expected, options);
        Assert.IsTrue(isPrebuilt);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("{}")]
    [DataRow("""{"critical_patch": {"source": null, "bbox": null, "mode": "auto"}}""")]
    public void Options_that_are_not_given_have_their_default(string? json) =>
        Assert.AreEqual((SurfaceOptions.Default, false), SurfaceOptionsReader.Read(json, FindSource));

    [TestMethod]
    [DataRow("{bad")]
    [DataRow("[1]")]
    [DataRow("""{"foo": 1}""")]
    [DataRow("""{"schema": 2}""")]
    [DataRow("""{"pmin": -1}""")]
    [DataRow("""{"pmin": "low"}""")]
    [DataRow("""{"prebuild": 1}""")]
    [DataRow("""{"grid": {"NT": 1}}""")]
    [DataRow("""{"grid": {"NT": 10.5}}""")]
    [DataRow("""{"grid": {"NT": 12, "NR": 16}}""")]
    [DataRow("""{"grid": {"NX": 12}}""")]
    [DataRow("""{"properties": {"transport": "maybe"}}""")]
    [DataRow("""{"critical_patch": {"mode": "x"}}""")]
    [DataRow("""{"critical_patch": {"mode": "\ud800"}}""", DisplayName = "half of a surrogate pair")]
    [DataRow("""{"critical_patch": {"tolerance": 0}}""")]
    [DataRow("""{"critical_patch": {"metric": "P"}}""")]
    [DataRow("""{"critical_patch": {"bbox": [1, 2, 3]}}""")]
    [DataRow("""{"critical_patch": {"bbox": [1.1, 0.9, 0.9, 1.1]}}""")]
    public void Wrong_options_are_refused_and_quoted(string json)
    {
        var error = Assert.ThrowsException<InvalidTableOptionsException>(() => SurfaceOptionsReader.Read(json, FindSource));

        StringAssert.Contains(error.Message, json);
    }

    private static FluidModel FindSource(string backend) =>
        backend == "IF97" ? s_water : throw new ArgumentException($"Unexpected backend {backend}.");
}
