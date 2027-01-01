using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Surfaces;

/// <summary>Tables of the kind SVDSBTL are created with a fluid string, as in the original.</summary>
[TestClass]
public sealed class SurfaceFluidStringTests
{
    private const string TinyGrid = """?{"grid": {"NT": 10, "NR": 14, "rank": 6}}""";

    [TestMethod]
    [DataRow("SVDSBTL&HEOS::Water")]
    [DataRow("SVDSBTL&IF97::Water")]
    [DataRow("SVDSBTL&IF97::H2O")]
    public void A_fluid_string_creates_tables(string fluid)
    {
        var model = (SurfaceModel)Fluid.Load(fluid + TinyGrid);

        Assert.AreEqual((10, 14, 6), (model.Options.NodesAcross, model.Options.NodesAlong, model.Options.Rank));
        Assert.AreEqual(1500, model.StateAt(Property.Pressure, 1e5, Property.Temperature, 1500).Temperature);
    }

    [TestMethod]
    [DataRow("SVDSBTL::Water")]
    [DataRow("SVDSBTL&HEOS::Methane[0.5]&Ethane[0.5]")]
    [DataRow("SVDSBTL&IF97::Propane")]
    public void A_wrong_fluid_string_is_refused(string fluid) =>
        Assert.ThrowsException<UnknownFluidException>(() => Fluid.Load(fluid));

    [TestMethod]
    public void A_mistake_in_the_options_is_not_reported_as_an_unknown_fluid()
    {
        var inText = Assert.ThrowsException<InvalidTableOptionsException>(
            () => Fluid.Load("""SVDSBTL&HEOS::Water?{"grid": {"NT": 1}}"""));
        var inRecord = Assert.ThrowsException<InvalidTableOptionsException>(
            () => SurfaceModel.Create(Fluid.Load("Water"), new SurfaceOptions { NodesAcross = 1 }));

        StringAssert.EndsWith(inText.Message, inRecord.Message);
    }

    [TestMethod]
    public void The_option_prebuild_calculates_all_tables_at_once()
    {
        string folder = Directory.CreateTempSubdirectory("CoolPropSharp-surfaces-").FullName;
        try
        {
            var configuration = new Configuration { TableFolder = folder };
            const string Options = """{"prebuild": true, "grid": {"NT": 10, "NR": 14, "rank": 6}}""";

            Fluid.Load("SVDSBTL&HEOS::Propane?" + Options, configuration);

            Assert.AreEqual(4, Directory.GetFiles(folder).Length);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("SVDSBTL&SRK::Propane")]
    [DataRow("SVDSBTL&PCSAFT::PROPANE")]
    public void Other_equations_cannot_be_the_source(string fluid) =>
        Assert.ThrowsException<UnsupportedModelException>(() => Fluid.Load(fluid));

    [TestMethod]
    public void The_states_next_to_the_critical_point_can_come_from_another_backend()
    {
        var model = (SurfaceModel)Fluid.Load(
            """SVDSBTL&HEOS::Water?{"critical_patch": {"mode": "fixed", "source": "IF97"}}""");

        Assert.IsInstanceOfType<Water97Model>(model.Options.CriticalPatch.Source);
    }

    /// <summary>
    /// At 25 000 Pa deuterium melts at a higher temperature than it boils. The search for such a liquid has to end with
    /// an <see cref="OutOfRangeException"/>, because the tables take only that for a hole.
    /// </summary>
    [TestMethod]
    [DataRow("Deuterium")]
    [DataRow("OrthoDeuterium")]
    [DataRow("ParaDeuterium")]
    public void Deuterium_has_tables_although_it_does_not_boil_at_all_pressures(string fluid)
    {
        SurfaceModel deuterium = SampleSurfaces.Create(fluid, SampleSurfaces.TinyGrid).Prepare();

        Assert.AreEqual(100, deuterium.StateAt(Property.Pressure, 1e5, Property.Temperature, 100).Temperature);
        double boiling = deuterium.Source.StateAt(
            Property.Pressure, 2.5e4, Property.MassQuality, 0)[Property.MassEnthalpy];
        Assert.ThrowsException<OutOfRangeException>(
            () => deuterium.Source.StateAt(Property.Pressure, 2.5e4, Property.MassEnthalpy, boiling - 1000));
    }
}
