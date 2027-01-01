using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>Tables of the kinds BICUBIC and TTSE are created with a fluid string, as in the original.</summary>
[TestClass]
public sealed class GridFluidStringTests
{
    [TestMethod]
    [DataRow("BICUBIC&HEOS::Water", TableInterpolation.Bicubic, typeof(PureFluidModel))]
    [DataRow("TTSE&HEOS::Water", TableInterpolation.TaylorSeries, typeof(PureFluidModel))]
    [DataRow("TTSE::R410A", TableInterpolation.TaylorSeries, typeof(PureFluidModel))]
    [DataRow("BICUBIC&SRK::Propane", TableInterpolation.Bicubic, typeof(CubicModel))]
    [DataRow("TTSE&PR::Propane", TableInterpolation.TaylorSeries, typeof(CubicModel))]
    public void A_fluid_string_creates_tables(string fluid, TableInterpolation interpolation, Type source)
    {
        var model = (GridTableModel)Fluid.Load(fluid);

        Assert.AreEqual(interpolation, model.Interpolation);
        Assert.AreEqual(source, model.Source.GetType());
    }

    [TestMethod]
    [DataRow("""BICUBIC&HEOS?{"grid": {"Nx": 30, "Ny": 20}}::Propane""")]
    [DataRow("""BICUBIC&HEOS::Propane?{"grid": {"Nx": 30, "Ny": 20}}""")]
    public void The_options_of_the_text_are_the_same_as_typed_ones(string fluid)
    {
        var usual = new Configuration { GridTables = new() { ColumnCount = 50, RowCount = 50 } };
        var typed = GridTableModel.Create(
            Fluid.LoadPure("Propane"), TableInterpolation.Bicubic, new() { ColumnCount = 30, RowCount = 20 });

        FluidModel model = Fluid.Load(fluid, usual);

        Assert.AreEqual(typed.StateAt(T, 350, P, 1e5).MolarDensity, model.StateAt(T, 350, P, 1e5).MolarDensity);
    }

    [TestMethod]
    public void The_configuration_decides_the_size_and_the_folder_of_the_tables()
    {
        string folder = Directory.CreateTempSubdirectory("CoolPropSharp-tables-").FullName;
        try
        {
            var configuration = new Configuration
            {
                GridTables = new() { ColumnCount = 25, RowCount = 20 },
                TableFolder = folder,
            };
            var model = (GridTableModel)Fluid.Load("BICUBIC&HEOS::Propane", configuration);

            Assert.AreEqual(configuration.GridTables, model.Options);
            Assert.AreEqual(25, model.Tables.OfTemperature.Columns.Count);
            Assert.AreEqual(20, model.Tables.OfTemperature.Rows.Count);
            Assert.AreEqual(1, Directory.GetFiles(folder).Length);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("BICUBIC&HEOS::Methane[0.6]&Ethane[0.4]")]
    [DataRow("BICUBIC&TTSE::Water")]
    public void A_wrong_fluid_string_is_refused(string fluid) =>
        Assert.ThrowsException<UnknownFluidException>(() => Fluid.Load(fluid));

    [TestMethod]
    [DataRow("""BICUBIC&HEOS::Water?{"grid": {"Nx": 1, "Ny": 1}}""")]
    [DataRow("""BICUBIC&HEOS::Water?{"rank": 7}""")]
    [DataRow("BICUBIC&HEOS::Water?@missing-file.json")]
    public void Wrong_options_are_not_reported_as_an_unknown_fluid(string fluid) =>
        Assert.ThrowsException<InvalidTableOptionsException>(() => Fluid.Load(fluid));

    [TestMethod]
    [DataRow("BICUBIC&IF97::Water")]
    [DataRow("BICUBIC&PCSAFT::PROPANE")]
    [DataRow("BICUBIC&GERG2008::Methane")]
    [DataRow("BICUBIC&HEOS::R410A.mix")]
    [DataRow("TTSE&INCOMP::Water")]
    public void Other_equations_cannot_be_the_source(string fluid) =>
        Assert.ThrowsException<UnsupportedModelException>(() => Fluid.Load(fluid));
}
