using System.Globalization;
using System.Text.Json.Nodes;
using CoolPropSharp.Data;
using CoolPropSharp.Tables.Grids;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>Tables on disk give the same numbers as new ones, and are replaced when they do not fit.</summary>
[TestClass]
public sealed class GridStoreTests
{
    private static readonly GridTableOptions s_grid = new() { ColumnCount = 25, RowCount = 20 };

    private string _folder = "";

    [TestInitialize]
    public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("CoolPropSharp-tables-").FullName;

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void Stored_tables_are_read_again_and_give_the_same_numbers()
    {
        GridTableModel first = Prepared("n-Propane");
        string[] files = Directory.GetFiles(_folder);
        DateTime[] written = Array.ConvertAll(files, File.GetLastWriteTimeUtc);

        GridTableModel second = Prepared("n-Propane");

        Assert.AreEqual(2, files.Length);
        CollectionAssert.AreEqual(files, Directory.GetFiles(_folder));
        CollectionAssert.AreEqual(written, Array.ConvertAll(files, File.GetLastWriteTimeUtc));
        AssertAreEqual(first.Tables.OfEnthalpy, second.Tables.OfEnthalpy);
        AssertAreEqual(first.Tables.OfTemperature, second.Tables.OfTemperature);
    }

    [TestMethod]
    [DataRow(0, DisplayName = "in the mark")]
    [DataRow(4, DisplayName = "in the version")]
    [DataRow(20, DisplayName = "in the fingerprint")]
    [DataRow(5000, DisplayName = "in the numbers")]
    public void A_damaged_file_is_replaced(int position)
    {
        GridTableModel first = Prepared("n-Propane");
        string file = Directory.GetFiles(_folder)[0];
        byte[] intact = File.ReadAllBytes(file);
        byte[] damaged = [.. intact];
        damaged[position] ^= 1;
        File.WriteAllBytes(file, damaged);

        GridTableModel second = Prepared("n-Propane");

        AssertAreEqual(first.Tables.OfEnthalpy, second.Tables.OfEnthalpy);
        AssertAreEqual(first.Tables.OfTemperature, second.Tables.OfTemperature);
        CollectionAssert.AreEqual(intact, File.ReadAllBytes(file));
    }

    [TestMethod]
    public void A_shortened_file_is_replaced()
    {
        Prepared("n-Propane");
        string file = Directory.GetFiles(_folder)[0];
        byte[] intact = File.ReadAllBytes(file);
        File.WriteAllBytes(file, intact[..100]);

        Prepared("n-Propane");

        CollectionAssert.AreEqual(intact, File.ReadAllBytes(file));
    }

    [TestMethod]
    public void A_table_whose_file_cannot_be_written_stays_in_memory()
    {
        double expected = DensityOf(Prepared("n-Propane"));
        string[] files = Directory.GetFiles(_folder);
        foreach (string file in files)
        {
            File.WriteAllText(file, "damaged");
            File.SetAttributes(file, FileAttributes.ReadOnly);
        }

        try
        {
            GridTableModel model = GridTableModel.Create(
                Fluid.LoadPure("n-Propane"), TableInterpolation.Bicubic, s_grid, _folder);

            Assert.AreEqual(expected, DensityOf(model));
            Assert.AreEqual(expected, DensityOf(model));
            CollectionAssert.AreEqual(files, Directory.GetFiles(_folder), "Nothing unfinished may be left.");
        }
        finally
        {
            Array.ForEach(files, file => File.SetAttributes(file, FileAttributes.Normal));
        }
    }

    [TestMethod]
    public void A_folder_that_disappears_does_not_matter()
    {
        string folder = Path.Combine(_folder, "inner");
        GridTableModel model = GridTableModel.Create(
            Fluid.LoadPure("n-Propane"), TableInterpolation.Bicubic, s_grid, folder);
        Directory.Delete(folder);

        Assert.AreEqual(DensityOf(Prepared("n-Propane")), DensityOf(model));
    }

    [TestMethod]
    public void A_path_that_cannot_be_a_folder_is_refused_before_anything_is_calculated()
    {
        string file = Path.Combine(_folder, "file");
        File.WriteAllText(file, "");
        foreach (string folder in new[] { file, "" })
        {
            var error = Assert.ThrowsException<InvalidTableOptionsException>(
                () => GridTableModel.Create(Fluid.LoadPure("n-Propane"), TableInterpolation.Bicubic, s_grid, folder));

            StringAssert.Contains(error.Message, $"'{folder}'");
            StringAssert.Contains(error.Message, nameof(Configuration.TableFolder));
        }
    }

    [TestMethod]
    public void Another_grid_fluid_or_reference_state_does_not_use_the_same_file()
    {
        PureFluidModel propane = Fluid.LoadPure("n-Propane");
        Prepared(propane, s_grid, _folder);
        Prepared(propane, s_grid with { ColumnCount = 26 }, _folder);
        Prepared(Fluid.LoadPure("n-Butane"), s_grid, _folder);
        Prepared(propane.WithReferenceState(ReferenceState.NormalBoilingPoint), s_grid, _folder);

        Assert.AreEqual(8, Directory.GetFiles(_folder).Length);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void A_model_that_refuses_frozen_liquids_does_not_use_tables_that_contain_them(bool isStrictModelFirst)
    {
        // Methane melts at this pressure when it is warmer than 107.28 K. The point of the table beside this state is frozen.
        const double Pressure = 104874217.1615126;
        const double Temperature = 107.28041436123026;
        var grid = new GridTableOptions { ColumnCount = 100, RowCount = 80 };
        PureFluidModel strict = Fluid.LoadPure("Methane");
        PureFluidModel loose = Fluid.LoadPure("Methane", PureFluidOptions.Default with { CheckLimits = false });
        GridTableModel first = Prepared(isStrictModelFirst ? strict : loose, grid, _folder);
        GridTableModel second = Prepared(isStrictModelFirst ? loose : strict, grid, _folder);
        (GridTableModel ofStrict, GridTableModel ofLoose) = isStrictModelFirst ? (first, second) : (second, first);

        Assert.AreEqual(4, Directory.GetFiles(_folder).Length);
        Assert.ThrowsException<OutOfRangeException>(() => ofStrict.StateAt(P, Pressure, T, Temperature));
        Assert.AreEqual(30182.74, ofLoose.StateAt(P, Pressure, T, Temperature).MolarDensity, 0.01);
    }

    /// <summary>The program of a colleague with another language must find the tables, too.</summary>
    [TestMethod]
    public void The_language_of_the_user_does_not_change_the_names_of_the_files()
    {
        Prepared("n-Propane");
        CultureInfo usual = CultureInfo.CurrentCulture;
        try
        {
            var withDecimalComma = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            withDecimalComma.NumberFormat.NumberDecimalSeparator = ",";
            CultureInfo.CurrentCulture = withDecimalComma;
            Prepared("n-Propane");
        }
        finally
        {
            CultureInfo.CurrentCulture = usual;
        }

        Assert.AreEqual(2, Directory.GetFiles(_folder).Length);
    }

    [TestMethod]
    public void A_fluid_with_another_melting_line_does_not_use_the_same_file()
    {
        // With the line of the publication, methane is frozen here. With the changed one it is not.
        const double Pressure = 1.5e8;
        const double Temperature = 115;
        JsonNode json = JsonNode.Parse(DataArchive.ReadText("fluids/Methane.json"))!;
        json["ANCILLARIES"]!["melting_line"]!["parts"]![0]!["a"] = 3.08e8;
        FluidLibrary library = FluidLibrary.Shipped.With(json.ToJsonString(), replaceExisting: true);
        var changed = new PureFluidModel(library.Find("Methane"), PureFluidOptions.Default, library);
        var grid = new GridTableOptions { ColumnCount = 100, RowCount = 80 };

        GridTableModel published = Prepared(Fluid.LoadPure("Methane"), grid, _folder);
        GridTableModel own = Prepared(changed, grid, _folder);

        Assert.ThrowsException<OutOfRangeException>(() => published.StateAt(P, Pressure, T, Temperature));
        double expected = changed.StateAt(P, Pressure, T, Temperature).MolarDensity;
        Assert.AreEqual(expected, own.StateAt(P, Pressure, T, Temperature).MolarDensity, 0.01);
    }

    [TestMethod]
    public void Without_a_folder_nothing_is_written()
    {
        string before = Directory.GetCurrentDirectory();
        Directory.SetCurrentDirectory(_folder);
        try
        {
            Prepared(Fluid.LoadPure("n-Propane"), s_grid, folder: null);
        }
        finally
        {
            Directory.SetCurrentDirectory(before);
        }

        Assert.AreEqual(0, Directory.GetFileSystemEntries(_folder).Length);
    }

    private static double DensityOf(GridTableModel model) => model.StateAt(P, 1e5, T, 350).MolarDensity;

    private GridTableModel Prepared(string fluid) => Prepared(Fluid.LoadPure(fluid), s_grid, _folder);

    private static GridTableModel Prepared(FluidModel source, GridTableOptions options, string? folder) =>
        GridTableModel.Create(source, TableInterpolation.Bicubic, options, folder).Prepare();

    private static void AssertAreEqual(UniformTable expected, UniformTable actual)
    {
        foreach (Property property in UniformTable.StoredProperties(expected.Variable))
        {
            CollectionAssert.AreEqual(expected.AllValuesOf(property), actual.AllValuesOf(property));
        }

        foreach (Property property in UniformTable.TransportProperties)
        {
            CollectionAssert.AreEqual(expected.AllTransportOf(property), actual.AllTransportOf(property));
        }
    }
}
