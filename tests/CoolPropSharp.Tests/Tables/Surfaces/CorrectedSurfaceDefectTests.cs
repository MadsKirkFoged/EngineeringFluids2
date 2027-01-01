using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Surfaces;

/// <summary>
/// Errors of the tables SVDSBTL in CoolProp 8.1.0 that are not repeated. The references are those of docs/DIFFERENCES.md.
/// The expected numbers are those of the model behind the tables.
/// </summary>
[TestClass]
public sealed class CorrectedSurfaceDefectTests
{
    [TestMethod]
    [DataRow("n-Propane")]
    [DataRow("CarbonDioxide")]
    public void Defect_05_S_1_liquid_and_vapour_are_told_apart_within_a_millikelvin_of_boiling(string fluid)
    {
        SurfaceModel tables = SampleSurfaces.Create(fluid, SampleSurfaces.SmallGrid);

        // The outermost nodes are a thousandth of the width of a region away from the border. Right at the border the
        // density of the vapour is therefore wrong by up to 4 % at 90 % of the critical pressure, whatever the grid is
        // and in the original as well. A confusion of the phases changes it by a factor of two or more.
        const double Tolerance = 0.05;
        double lowest = tables.Constant(Property.TriplePointPressure);
        double highest = 0.9 * tables.Constant(Property.CriticalPressure);
        const int Count = 200;
        for (int i = 1; i < Count; i++)
        {
            double pressure = lowest * Math.Pow(highest / lowest, (double)i / Count);
            double boiling = tables.Source.StateAt(Property.Pressure, pressure, Property.MassQuality, 0).Temperature;
            foreach (double distance in new[] { -1e-3, 1e-3 })
            {
                FluidState expected = tables.Source.StateAt(
                    Property.Pressure, pressure, Property.Temperature, boiling + distance);

                SurfaceState actual = tables.StateAt(
                    Property.Pressure, pressure, Property.Temperature, boiling + distance);

                Assert.AreEqual(
                    1,
                    actual.MassDensity / expected.MassDensity,
                    Tolerance,
                    $"{pressure} Pa, {distance} K from boiling");
            }
        }
    }

    [TestMethod]
    public void Defect_05_S_1_the_boiling_water_of_the_industrial_formulation_is_that_of_its_equations()
    {
        SurfaceModel tables = SampleSurfaces.IndustrialWater;
        foreach (double pressure in new[] { 1e3, 1e5, 5e6, 1.6e7, 1.9e7, 2.1e7, 2.2e7 })
        {
            foreach (int quality in new[] { 0, 1 })
            {
                FluidState expected = tables.Source.StateAt(Property.Pressure, pressure, Property.MassQuality, quality);

                SurfaceState actual = tables.StateAt(Property.Pressure, pressure, Property.MassQuality, quality);

                Assert.AreEqual(expected.Temperature, actual.Temperature, 1e-9);
                Assert.AreEqual(expected[Property.MassEnthalpy], actual[Property.MassEnthalpy], 1e-6);
            }
        }
    }

    [TestMethod]
    [DataRow(620, 273.2)]
    [DataRow(632, 273.3)]
    [DataRow(796.68, 276.609)]
    [DataRow(1500, 280)]
    public void Defect_05_S_2_there_is_liquid_water_next_to_the_triple_point(double pressure, double temperature)
    {
        SurfaceModel tables = SampleSurfaces.IndustrialWater;
        FluidState expected = tables.Source.StateAt(Property.Pressure, pressure, Property.Temperature, temperature);
        Assert.AreEqual(Phase.Liquid, expected.Phase);
        foreach (Property second in new[] { Property.Temperature, Property.MassEnthalpy, Property.MassEntropy })
        {
            SurfaceState actual = tables.StateAt(Property.Pressure, pressure, second, expected[second]);

            Assert.AreEqual(1, actual.MassDensity / expected.MassDensity, 1e-4, $"from {second}");
            Assert.AreEqual(expected.Temperature, actual.Temperature, 1e-2, $"from {second}");
        }
    }

    [TestMethod]
    [DataRow(275, 0.005)]
    [DataRow(290, 0.005)]
    [DataRow(290, 0.012)]
    [DataRow(310, 0.03)]
    public void Defect_05_S_3_water_vapour_of_low_density_has_a_pressure(double temperature, double density)
    {
        SurfaceModel tables = SampleSurfaces.Water;
        FluidState expected = tables.Source.StateAt(
            Property.Temperature, temperature, Property.MassDensity, density);

        SurfaceState actual = tables.StateAt(Property.Temperature, temperature, Property.MassDensity, density);

        Assert.AreEqual(Phase.Gas, actual.Phase);
        Assert.AreEqual(1, actual.Pressure / expected.Pressure, 1e-4);
        Assert.AreEqual(expected[Property.MassEnthalpy], actual[Property.MassEnthalpy], 100);

        // At this density the vapour is nearly an ideal gas.
        double idealPressure = density / tables.MolarMass * 8.31446 * temperature;
        Assert.AreEqual(1, actual.Pressure / idealPressure, 2e-3);
    }

    [TestMethod]
    [DataRow("R410A", 1e5)]
    [DataRow("R410A", 2e6)]
    [DataRow("Air", 5e5)]
    [DataRow("R407C", 5e5)]
    public void Defect_05_S_4_the_saturated_vapour_of_a_blend_has_its_own_temperature(string fluid, double pressure)
    {
        SurfaceModel tables = SampleSurfaces.Create(fluid, SampleSurfaces.TinyGrid);
        foreach (double quality in new[] { 0, 0.5, 1 })
        {
            FluidState expected = tables.Source.StateAt(Property.Pressure, pressure, Property.MassQuality, quality);

            SurfaceState actual = tables.StateAt(Property.Pressure, pressure, Property.MassQuality, quality);

            Assert.AreEqual(expected.Temperature, actual.Temperature, 1e-8, $"quality {quality}");
            Assert.AreEqual(1, actual.MassDensity / expected.MassDensity, 1e-9, $"quality {quality}");
        }
    }

    [TestMethod]
    [DataRow(15_682_619, 645)]
    [DataRow(3e7, 645)]
    public void Defect_05_S_5_ethanol_does_not_boil_above_the_critical_pressure(double pressure, double temperature)
    {
        SurfaceModel tables = SampleSurfaces.Create("Ethanol", SampleSurfaces.SmallGrid);
        FluidState expected = tables.Source.StateAt(Property.Pressure, pressure, Property.Temperature, temperature);

        SurfaceState actual = tables.StateAt(
            Property.Pressure, pressure, Property.MassEntropy, expected[Property.MassEntropy]);

        Assert.IsNull(actual.VapourQuality);
        Assert.AreEqual(temperature, actual.Temperature, 0.01);
    }

    [TestMethod]
    [DataRow(300, 1.2)]
    [DataRow(80, 880)]
    [DataRow(100, 5)]
    public void Defect_05_S_7_air_is_found_from_temperature_and_density(double temperature, double density)
    {
        SurfaceModel tables = SampleSurfaces.Create("Air", SampleSurfaces.SmallGrid);
        FluidState expected = tables.Source.StateAt(Property.Temperature, temperature, Property.MassDensity, density);

        SurfaceState actual = tables.StateAt(Property.Temperature, temperature, Property.MassDensity, density);

        Assert.AreEqual(1, actual.Pressure / expected.Pressure, 1e-3);
        Assert.AreEqual(expected[Property.MassEnthalpy], actual[Property.MassEnthalpy], 10);
    }

    [TestMethod]
    public void Defect_05_S_8_there_are_tables_for_SES36()
    {
        // The original does not even know the critical temperature: "solver_rho_Tp was unable to find a solution".
        SurfaceModel tables = SampleSurfaces.Create("SES36", SampleSurfaces.SmallGrid);
        FluidState expected = tables.Source.StateAt(Property.Pressure, 8237.35, Property.Temperature, 307.713715);

        SurfaceState actual = tables.StateAt(Property.Pressure, 8237.35, Property.Temperature, 307.713715);

        Assert.AreEqual(450.7, tables.Constant(Property.CriticalTemperature), 1e-9);
        Assert.AreEqual(1, actual.MassDensity / expected.MassDensity, 1e-4);
    }

    [TestMethod]
    [DataRow("SES36", 245.1493555006009, 1496.0696112031562)]
    [DataRow("SES36", 296.82058650340855, 1375.4973650812458)]
    public void Defect_05_S_9_pressure_of_a_liquid_that_almost_boils_follows_the_equation(
        string fluid, double temperature, double density)
    {
        SurfaceModel tables = SampleSurfaces.Create(fluid, SampleSurfaces.SmallGrid);
        FluidState expected = tables.Source.StateAt(Property.Temperature, temperature, Property.MassDensity, density);

        SurfaceState actual = tables.StateAt(Property.Temperature, temperature, Property.MassDensity, density);

        Assert.AreEqual(1, actual.Pressure / expected.Pressure, 1e-4);
    }

    [TestMethod]
    public void Defect_04_16_5_conductivity_of_a_hot_gas_is_not_taken_from_another_part_of_the_table()
    {
        // The conductivity of R14 is an estimate here, and so are the values at many nodes with the same entropy.
        SurfaceModel tables = SampleSurfaces.Create("R14", SampleSurfaces.SmallGrid);
        const double Pressure = 11858.8736;
        const double Entropy = 2459.22268;

        SurfaceState actual = tables.StateAt(Property.Pressure, Pressure, Property.MassEntropy, Entropy);

        Assert.AreEqual(1, actual[Property.ThermalConductivity] / 0.03506269, 0.01);
    }

    [TestMethod]
    [DataRow("R142b", 146.35, 0.000437905, 0.03, DisplayName = "a cold thin gas, where only an estimate exists")]
    [DataRow("R218", 128.8, 0.000525658, 0.03, DisplayName = "another one")]
    [DataRow("R11", 380.35744, 0.7, 1e-4, DisplayName = "a warm gas, which the estimates must not disturb")]
    public void Defect_04_16_5_viscosity_of_a_dilute_gas_follows_the_equation(
        string fluid, double temperature, double density, double tolerance)
    {
        SurfaceModel tables = SampleSurfaces.Create(fluid, SampleSurfaces.SmallGrid);
        FluidState expected = tables.Source.StateAt(Property.Temperature, temperature, Property.MassDensity, density);

        SurfaceState actual = tables.StateAt(Property.Temperature, temperature, Property.MassDensity, density);

        Assert.AreEqual(1, actual[Property.Viscosity] / expected[Property.Viscosity], tolerance);
        Assert.AreEqual(1, actual[Property.ThermalConductivity] / expected[Property.ThermalConductivity], tolerance);
    }
}
