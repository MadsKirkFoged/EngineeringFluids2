using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

/// <summary>
/// Wrong text and wrong numbers cause a <see cref="FluidPropertyException"/>. A null argument is a mistake in the program, and
/// the exception names the argument.
/// </summary>
[TestClass]
public class WrongArgumentTests
{
    private static readonly double[] s_one = [1];

    private static IEnumerable<(string Argument, Action Call)> CallsWithNull =>
    [
        ("output", () => CoolProp.PropsSI(null!, "T", 300, "P", 1e5, "Water")),
        ("name1", () => CoolProp.PropsSI("D", null!, 300, "P", 1e5, "Water")),
        ("name2", () => CoolProp.PropsSI("D", "T", 300, null!, 1e5, "Water")),
        ("fluid", () => CoolProp.PropsSI("D", "T", 300, "P", 1e5, (string)null!)),
        ("fluid", () => CoolProp.PropsSI("D", "T", 300, "P", 1e5, (FluidModel)null!)),
        ("fluid", () => CoolProp.TryPropsSI("D", "T", 300, "P", 1e5, (string)null!, out _)),
        ("outputs", () => CoolProp.PropsSImulti(null!, "T", s_one, "P", s_one, "Water")),
        ("name1", () => CoolProp.PropsSImulti(["D"], null!, s_one, "P", s_one, "Water")),
        ("values1", () => CoolProp.PropsSImulti(["D"], "T", null!, "P", s_one, "Water")),
        ("name2", () => CoolProp.PropsSImulti(["D"], "T", s_one, null!, s_one, "Water")),
        ("values2", () => CoolProp.PropsSImulti(["D"], "T", s_one, "P", null!, "Water")),
        ("fluid", () => CoolProp.PropsSImulti(["D"], "T", s_one, "P", s_one, (FluidModel)null!)),
        ("name1", () => CoolProp.PhaseSI(null!, 300, "P", 1e5, "Water")),
        ("fluid", () => CoolProp.PhaseSI("T", 300, "P", 1e5, (string)null!)),
        ("fluid", () => CoolProp.Props1SI((string)null!, "Tcrit")),
        ("output", () => CoolProp.Props1SI("Water", null!)),
        ("fluid", () => CoolProp.Props1SI((FluidModel)null!, "Tcrit")),
        ("name", () => CoolProp.DescribeProperty(null!)),
        ("fluid", () => CoolProp.DescribeFluid(null!)),
        ("fluid", () => CoolProp.IsValidFluid(null!)),
        ("fluid", () => CoolProp.LoadModel(null!)),
        ("fluid", () => CoolProp.SetReferenceState(null!, "IIR")),
        ("reference", () => CoolProp.SetReferenceState("Water", (string)null!)),
        ("reference", () => CoolProp.SetReferenceState("Water", (ReferenceState)null!)),
        ("json", () => CoolProp.AddFluids(null!)),
        ("output", () => CoolProp.SaturationAncillary("Water", null!, 0, "T", 300)),
        ("input", () => CoolProp.SaturationAncillary("Water", "P", 0, null!, 300)),
        ("fluid", () => CoolProp.IsSolid(null!, 200, 1e5)),
        ("output", () => CoolProp.HAPropsSI(null!, "T", 300, "P", 1e5, "R", 0.5)),
        ("name3", () => CoolProp.HAPropsSI("W", "T", 300, "P", 1e5, null!, 0.5)),
        ("fluid", () => Fluid.Load(null!)),
        ("name", () => Fluid.LoadPure(null!)),
        ("names", () => Fluid.LoadMixture(null!, new Composition(1))),
        ("name", () => Fluid.DataFileOf(null!)),
        ("reference", () => Fluid.LoadPure("Water").WithReferenceState(null!)),
        ("name", () => CubicFluid.Find(null!)),
        ("name", () => IncompressibleLiquid.Find(null!)),
        ("name", () => PcSaftComponent.Find(null!)),
        ("value", () => _ = new Configuration { Mixtures = null! }),
        ("value", () => _ = new Configuration { GridTables = null! }),
        ("source", () => GridTableModel.Create(null!, TableInterpolation.Bicubic)),
        ("source", () => SurfaceModel.Create(null!)),
        ("value", () => _ = new SurfaceOptions { CriticalPatch = null! }),
        ("fluid", () => CubicModel.Create(CubicEquation.PengRobinson, CubicFluid.Find("Propane")).WithFluid(0, null!)),
    ];

    [TestMethod]
    public void The_exception_names_the_argument_that_is_null()
    {
        int number = 0;
        foreach ((string argument, Action call) in CallsWithNull)
        {
            var error = Assert.ThrowsException<ArgumentNullException>(call, $"Call {number}");
            Assert.AreEqual(argument, error.ParamName, $"Call {number}");
            number++;
        }
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("  ")]
    [DataRow("NoSuchFluid")]
    [DataRow("NoSuchBackend::Water")]
    [DataRow("REFPROP::Water")]
    [DataRow("BICUBIC&HEOS::Water", DisplayName = "tables in a one-line call")]
    [DataRow("BICUBIC&HEOS::Water?{", DisplayName = "options that are no JSON")]
    [DataRow("VTPR::Acetone", DisplayName = "no folder with parameters")]
    [DataRow("Methane[0.5]&Ethane[0.6]")]
    [DataRow("Methane[0.5&Ethane]0.5[")]
    [DataRow("INCOMP::MEG-NaN%")]
    [DataRow("INCOMP::MEG-1e999%")]
    public void One_kind_of_exception_reports_every_wrong_fluid(string fluid)
    {
        try
        {
            CoolProp.PropsSI("D", "T", 300, "P", 1e5, fluid);
        }
        catch (FluidPropertyException error)
        {
            Assert.AreNotEqual("", error.Message);
            return;
        }

        Assert.Fail($"'{fluid}' was accepted.");
    }

    [TestMethod]
    public void A_file_with_options_that_cannot_be_read_is_named()
    {
        string path = Path.GetTempFileName();
        try
        {
            using FileStream locked = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            var error = Assert.ThrowsException<InvalidTableOptionsException>(
                () => Fluid.Load($"BICUBIC&HEOS::Water?@{path}"));

            StringAssert.Contains(error.Message, path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [DataRow("R454C")]
    [DataRow("r454c")]
    [DataRow("r454c.mix")]
    public void The_message_leads_to_a_mixture_with_the_wanted_name(string name)
    {
        var error = Assert.ThrowsException<UnknownFluidException>(() => Fluid.Load(name));

        Assert.AreEqual($"There is no fluid named '{name}'. There is a mixture with this name: 'R454C.mix'.", error.Message);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void An_impossible_option_of_a_mixture_is_refused_at_once(double value)
    {
        foreach (Func<MixtureOptions> create in new Func<MixtureOptions>[]
        {
            () => new() { UniversalGasConstant = value },
            () => new() { EnvelopeStartingPressure = value },
            () => new() { LowestReducedCriticalDensity = value },
        })
        {
            Assert.ThrowsException<ArgumentOutOfRangeException>(create);
        }
    }
}
