using CoolPropSharp.Tables.Surfaces;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Surfaces;

/// <summary>Tables in a folder give the same numbers as new ones, and are replaced when they do not fit.</summary>
[TestClass]
public sealed class SurfaceStoreTests
{
    private string _folder = "";

    [TestInitialize]
    public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("CoolPropSharp-surfaces-").FullName;

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void Stored_tables_are_read_again_and_give_the_same_numbers()
    {
        double expected = DensityFrom(Propane());
        string file = Directory.GetFiles(_folder).Single();
        DateTime written = File.GetLastWriteTimeUtc(file);

        double actual = DensityFrom(Propane());

        Assert.AreEqual(expected, actual);
        StringAssert.StartsWith(Path.GetFileName(file), "n-Propane-HEOS-PressureEnthalpy-10x14x6-");
        Assert.AreEqual(written, File.GetLastWriteTimeUtc(file));
    }

    [TestMethod]
    public void A_model_with_other_settings_has_files_of_its_own()
    {
        PureFluidOptions[] settings = [PureFluidOptions.Default, PureFluidOptions.Default with { CheckLimits = false }];
        foreach (PureFluidOptions options in settings)
        {
            DensityFrom(Create(Fluid.LoadPure("n-Propane", options)));
        }

        Assert.AreEqual(settings.Length, Directory.GetFiles(_folder).Length);
    }

    [TestMethod]
    [DataRow(0, DisplayName = "in the mark")]
    [DataRow(4, DisplayName = "in the version")]
    [DataRow(20, DisplayName = "in the fingerprint")]
    [DataRow(5000, DisplayName = "in the numbers")]
    public void A_damaged_file_is_replaced(int position)
    {
        double expected = DensityFrom(Propane());
        string file = Directory.GetFiles(_folder).Single();
        byte[] intact = File.ReadAllBytes(file);
        byte[] damaged = [.. intact];
        damaged[position] ^= 1;
        File.WriteAllBytes(file, damaged);

        double actual = DensityFrom(Propane());

        Assert.AreEqual(expected, actual);
        CollectionAssert.AreEqual(intact, File.ReadAllBytes(file));
    }

    /// <summary>
    /// A virus scanner opens a file for a moment after it was written. The replacement failed silently then, and the damaged file
    /// stayed.
    /// </summary>
    [TestMethod]
    public void A_damaged_file_that_another_program_reads_for_a_moment_is_replaced()
    {
        const int TimeOfReading = 100; // ms
        DensityFrom(Propane());
        string file = Directory.GetFiles(_folder).Single();
        byte[] intact = File.ReadAllBytes(file);
        File.WriteAllText(file, "damaged");
        FileStream reader = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var end = new Timer(_ => reader.Dispose(), null, TimeOfReading, Timeout.Infinite);

        DensityFrom(Propane());

        CollectionAssert.AreEqual(intact, File.ReadAllBytes(file));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(10)]
    [DataRow(1000)]
    public void A_shortened_file_is_replaced(int length)
    {
        DensityFrom(Propane());
        string file = Directory.GetFiles(_folder).Single();
        byte[] intact = File.ReadAllBytes(file);
        File.WriteAllBytes(file, intact[..length]);

        DensityFrom(Propane());

        CollectionAssert.AreEqual(intact, File.ReadAllBytes(file));
    }

    [TestMethod]
    public void A_table_whose_file_cannot_be_written_stays_in_memory()
    {
        double expected = DensityFrom(Propane());
        string file = Directory.GetFiles(_folder).Single();
        File.WriteAllText(file, "damaged");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        try
        {
            SurfaceModel model = Propane();

            Assert.AreEqual(expected, DensityFrom(model));
            Assert.AreEqual(expected, DensityFrom(model));
            Assert.AreEqual(file, Directory.GetFiles(_folder).Single(), "Nothing unfinished may be left.");
        }
        finally
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
    }

    [TestMethod]
    public void A_path_that_cannot_be_a_folder_is_refused_before_anything_is_calculated()
    {
        string file = Path.Combine(_folder, "file");
        File.WriteAllText(file, "");

        var error = Assert.ThrowsException<InvalidTableOptionsException>(
            () => SurfaceModel.Create(Fluid.LoadPure("n-Propane"), SampleSurfaces.TinyGrid, file));

        StringAssert.Contains(error.Message, file);
    }

    [TestMethod]
    public void Tables_of_the_same_fluid_with_another_reference_state_do_not_use_the_same_file()
    {
        PureFluidModel propane = Fluid.LoadPure("n-Propane");
        FluidModel shifted = propane.WithReferenceState(ReferenceState.NormalBoilingPoint);
        DensityFrom(Create(propane));

        SurfaceModel tables = Create(shifted);
        FluidState expected = shifted.StateAt(Property.Pressure, 1e5, Property.Temperature, 300);
        double actual = tables.StateAt(
            Property.Pressure, 1e5, Property.MassEnthalpy, expected[Property.MassEnthalpy]).Temperature;

        Assert.AreEqual(300, actual, 0.5);
        Assert.AreEqual(2, Directory.GetFiles(_folder).Length);
    }

    [TestMethod]
    public void Everything_that_changes_the_numbers_changes_the_fingerprint()
    {
        var propane = SurfaceSource.Of(Fluid.LoadPure("n-Propane"));
        SurfaceOptions options = SampleSurfaces.TinyGrid;
        SurfacePlan[] plans =
        [
            SurfacePlan.Create(propane, SurfaceKind.PressureEnthalpy, options),
            SurfacePlan.Create(propane, SurfaceKind.PressureEntropy, options),
            SurfacePlan.Create(propane, SurfaceKind.PressureEnthalpy, options with { Rank = 5 }),
            SurfacePlan.Create(propane, SurfaceKind.PressureEnthalpy, options with { NodesAlong = 15 }),
            SurfacePlan.Create(propane, SurfaceKind.PressureEnthalpy, options with { MinimumPressure = 1000 }),
            SurfacePlan.Create(
                SurfaceSource.Of(Fluid.LoadPure("n-Butane")), SurfaceKind.PressureEnthalpy, options),
        ];

        string[] fingerprints = Array.ConvertAll(plans, plan => Convert.ToHexString(SurfaceFingerprint.Of(plan)));

        Assert.AreEqual(plans.Length, fingerprints.Distinct().Count());
        Assert.AreEqual(fingerprints[0], Convert.ToHexString(SurfaceFingerprint.Of(plans[0])));
    }

    private SurfaceModel Propane() => Create(Fluid.LoadPure("n-Propane"));

    private SurfaceModel Create(FluidModel source) => SurfaceModel.Create(
        source,
        SampleSurfaces.TinyGrid with { CriticalPatch = new() { Mode = CriticalPatchMode.Off } },
        _folder);

    private static double DensityFrom(SurfaceModel model) =>
        model.StateAt(Property.Pressure, 1e5, Property.MassEnthalpy, 650_000).MassDensity;
}
