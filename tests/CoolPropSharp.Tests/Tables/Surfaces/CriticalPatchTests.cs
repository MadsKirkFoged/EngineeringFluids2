using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Surfaces;

/// <summary>Next to the critical point the states come from a model.</summary>
[TestClass]
public sealed class CriticalPatchTests
{
    private const double JustAboveCriticalPressure = 1.01;
    private const double JustAboveCriticalTemperature = 1.005;

    [TestMethod]
    [DataRow(Property.Temperature)]
    [DataRow(Property.MassEnthalpy)]
    [DataRow(Property.MassEntropy)]
    public void A_state_next_to_the_critical_point_is_that_of_the_equations(Property second)
    {
        SurfaceModel propane = SampleSurfaces.Propane;
        FluidState expected = NearCritical(propane, JustAboveCriticalPressure, JustAboveCriticalTemperature);

        SurfaceState actual = propane.StateAt(Property.Pressure, expected.Pressure, second, expected[second]);

        Assert.IsTrue(actual.IsFromModel);
        Assert.AreEqual(1, actual.MassDensity / expected.MassDensity, 1e-9);
        Assert.AreEqual(
            1, actual[Property.MassIsobaricHeatCapacity] / expected[Property.MassIsobaricHeatCapacity], 1e-6);
    }

    [TestMethod]
    [DataRow(300)]
    [DataRow(450)]
    public void At_exactly_the_critical_pressure_states_far_from_the_critical_point_are_found_as_well(double temperature)
    {
        // The regions below and above the critical pressure do not touch each other.
        SurfaceModel propane = SampleSurfaces.Propane;
        double pressure = propane.Constant(Property.CriticalPressure);
        FluidState expected = propane.Source.StateAt(Property.Pressure, pressure, Property.Temperature, temperature);

        foreach (Property second in new[] { Property.Temperature, Property.MassEnthalpy, Property.MassEntropy })
        {
            SurfaceState actual = propane.StateAt(Property.Pressure, pressure, second, expected[second]);

            Assert.IsTrue(actual.IsFromModel);
            Assert.AreEqual(1, actual.MassDensity / expected.MassDensity, 1e-9);
        }
    }

    [TestMethod]
    public void The_automatic_box_is_not_larger_than_the_default()
    {
        CriticalPatchBox box = SampleSurfaces.Propane.Patch.Value!.Box;

        Assert.IsTrue(box.LowestTemperature >= CriticalPatchBox.Default.LowestTemperature && box.LowestTemperature < 1);
        Assert.IsTrue(box.HighestTemperature <= CriticalPatchBox.Default.HighestTemperature && box.HighestTemperature > 1);
        Assert.IsTrue(box.LowestPressure >= CriticalPatchBox.Default.LowestPressure && box.LowestPressure < 1);
        Assert.IsTrue(box.HighestPressure <= CriticalPatchBox.Default.HighestPressure && box.HighestPressure > 1);
    }

    [TestMethod]
    public void Without_a_box_the_tables_are_used_up_to_the_critical_point()
    {
        SurfaceModel propane = WithPatch(new() { Mode = CriticalPatchMode.Off });
        FluidState expected = NearCritical(propane, JustAboveCriticalPressure, JustAboveCriticalTemperature);

        SurfaceState actual = propane.StateAt(
            Property.Pressure, expected.Pressure, Property.Temperature, expected.Temperature);

        Assert.IsFalse(actual.IsFromModel);
        Assert.AreEqual(1, actual.MassDensity / expected.MassDensity, 0.1);
    }

    [TestMethod]
    [DataRow(0.96, 0.8, true)]
    [DataRow(0.94, 0.8, false)]
    [DataRow(0.96, 0.7, false)]
    [DataRow(1.04, 1.1, true)]
    [DataRow(1.04, 1.2, false)]
    public void The_fixed_box_has_the_default_limits(double temperature, double pressure, bool isInside)
    {
        SurfaceModel propane = WithPatch(new() { Mode = CriticalPatchMode.Fixed });
        FluidState expected = NearCritical(propane, pressure, temperature);

        SurfaceState actual = propane.StateAt(
            Property.Pressure, expected.Pressure, Property.Temperature, expected.Temperature);

        Assert.AreEqual(isInside, actual.IsFromModel);
    }

    [TestMethod]
    [DataRow(CriticalPatchMode.Fixed)]
    [DataRow(CriticalPatchMode.Automatic)]
    public void A_given_box_replaces_the_usual_one(CriticalPatchMode mode)
    {
        var box = new CriticalPatchBox(0.8, 1.3, 0.5, 2);
        SurfaceModel propane = WithPatch(new() { Mode = mode, Box = box });
        FluidState expected = NearCritical(propane, pressure: 1.9, temperature: 1.25);

        SurfaceState actual = propane.StateAt(
            Property.Pressure, expected.Pressure, Property.Temperature, expected.Temperature);

        Assert.IsTrue(actual.IsFromModel);
        Assert.AreEqual(box, propane.Patch.Value!.Box);
    }

    [TestMethod]
    public void The_states_in_the_box_can_come_from_another_model()
    {
        FluidModel industrial = Fluid.Load("IF97::Water");
        SurfaceModel water = SurfaceModel.Create(
            Fluid.LoadPure("Water"),
            SampleSurfaces.TinyGrid with
            {
                CriticalPatch = new() { Mode = CriticalPatchMode.Fixed, Source = industrial },
            });
        FluidState expected = industrial.StateAt(Property.Pressure, 2.4e7, Property.Temperature, 660);

        SurfaceState actual = water.StateAt(Property.Pressure, 2.4e7, Property.Temperature, 660);

        Assert.AreEqual(expected.MassDensity, actual.MassDensity);
    }

    [TestMethod]
    public void There_is_no_box_for_temperature_and_density()
    {
        SurfaceModel propane = SampleSurfaces.Propane;
        FluidState expected = NearCritical(propane, JustAboveCriticalPressure, JustAboveCriticalTemperature);

        SurfaceState actual = propane.StateAt(
            Property.Temperature, expected.Temperature, Property.MassDensity, expected.MassDensity);

        Assert.IsFalse(actual.IsFromModel);
        Assert.AreEqual(1, actual.Pressure / expected.Pressure, 1e-4);
    }

    /// <summary>With methane, water at 650 K and 22.5 MPa had 422 kg/m³ instead of 218.</summary>
    [TestMethod]
    public void The_patch_cannot_come_from_another_fluid()
    {
        var error = Assert.ThrowsException<InvalidTableOptionsException>(() => SampleSurfaces.Create(
            "Water", SampleSurfaces.SmallGrid with { CriticalPatch = new() { Source = Fluid.LoadPure("Methane") } }));

        StringAssert.Contains(error.Message, "Methane, which is another fluid");
    }

    private static SurfaceModel WithPatch(CriticalPatchOptions patch) =>
        SampleSurfaces.Create("n-Propane", SampleSurfaces.SmallGrid with { CriticalPatch = patch });

    /// <param name="model">The tables.</param>
    /// <param name="pressure">A multiple of the critical pressure.</param>
    /// <param name="temperature">A multiple of the critical temperature.</param>
    private static FluidState NearCritical(SurfaceModel model, double pressure, double temperature) =>
        model.Source.StateAt(
            Property.Pressure, pressure * model.Constant(Property.CriticalPressure),
            Property.Temperature, temperature * model.Constant(Property.CriticalTemperature));
}
