using CoolPropSharp.Tests.PureFluids;
using CoolPropSharp.Tests.Tables.Grids;
using CoolPropSharp.Tests.Tables.Surfaces;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.DerivedProperties;

/// <summary>Models that do not calculate everything from one Helmholtz energy.</summary>
[TestClass]
public sealed class OtherModelsTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property Q = Property.MolarQuality;

    private static readonly Property[] s_combined =
    [
        Property.KinematicViscosity, Property.ThermalDiffusivity, Property.HeatCapacityRatio, Property.IsentropicBulkModulus,
        Property.IsentropicCompressibility,
    ];

    /// <summary>The two formulations of water differ by less than one percent from each other here.</summary>
    [TestMethod]
    [DataRow(300, 1e5)]
    [DataRow(300, 5e7)]
    [DataRow(500, 1e5)]
    [DataRow(800, 1e7)]
    public void The_industrial_formulation_agrees_with_the_scientific_one(double temperature, double pressure)
    {
        FluidState scientific = Fluid.Load("Water").StateAt(T, temperature, P, pressure);
        FluidState industrial = Fluid.Load("IF97::Water").StateAt(T, temperature, P, pressure);

        foreach (Property property in s_combined)
        {
            Close.AssertAreClose(scientific[property], industrial[property], 0.01, $"{property}");
        }
    }

    [TestMethod]
    [DataRow(300)]
    [DataRow(450)]
    [DataRow(600)]
    public void The_industrial_formulation_has_the_same_heat_of_vaporisation(double temperature)
    {
        FluidState scientific = Fluid.Load("Water").StateAt(T, temperature, Q, 0.2);
        FluidState industrial = Fluid.Load("IF97::Water").StateAt(T, temperature, Q, 0.2);

        Close.AssertAreClose(scientific.MassHeatOfVaporisation, industrial.MassHeatOfVaporisation, 1e-3);
        Close.AssertAreClose(
            industrial.MassHeatOfVaporisation * industrial.Model.MolarMass, industrial[Property.MolarHeatOfVaporisation], 1e-13);
    }

    [TestMethod]
    public void Tables_agree_with_their_equations()
    {
        FluidModel tables = SampleTables.UsualWater(TableInterpolation.Bicubic);
        FluidModel equations = Fluid.Load("Water");

        FluidState tabulated = tables.StateAt(T, 600, P, 2e6);
        FluidState exact = equations.StateAt(T, 600, P, 2e6);
        foreach (Property property in s_combined)
        {
            Close.AssertAreClose(exact[property], tabulated[property], 1e-3, $"{property}");
        }

        Close.AssertAreClose(
            equations.StateAt(P, 1e6, Q, 0.5)[Property.MolarHeatOfVaporisation],
            tables.StateAt(P, 1e6, Q, 0.5)[Property.MolarHeatOfVaporisation], 1e-5);
        Close.AssertAreClose(
            equations.StateAt(P, 1e6, Q, 0.5)[Property.MassHeatOfVaporisation],
            tables.StateAt(P, 1e6, Q, 0.5)[Property.MassHeatOfVaporisation], 1e-5);
    }

    [TestMethod]
    public void Interpolated_surfaces_have_a_kinematic_viscosity()
    {
        FluidState tabulated = SampleSurfaces.Water.StateAt(P, 2e6, T, 600);

        Close.AssertAreClose(tabulated.Viscosity / tabulated.MassDensity, tabulated.KinematicViscosity, 1e-13);
        Close.AssertAreClose(Fluid.Load("Water").StateAt(T, 600, P, 2e6).KinematicViscosity, tabulated.KinematicViscosity, 1e-3);
    }

    [TestMethod]
    [DataRow(300, 1e6)]
    [DataRow(300, 1e5)]
    [DataRow(450, 1e7)]
    public void Residual_parts_of_PC_SAFT_satisfy_their_identities(double temperature, double pressure)
    {
        FluidState state = Fluid.Load("PCSAFT::PROPANE").StateAt(T, temperature, P, pressure);
        double volume = 1 / state.MolarDensity;
        double energy = state[Property.ResidualMolarInternalEnergy];
        double entropy = state[Property.ResidualMolarEntropy];
        double scale = Math.Abs(energy) + temperature * Math.Abs(entropy);

        Assert.AreEqual(energy - temperature * entropy, state[Property.ResidualMolarHelmholtzEnergy], 1e-10 * scale);
        Assert.AreEqual(state[Property.ResidualMolarEnthalpy], energy + state[Property.ResidualPressure] * volume, 1e-10 * scale);
        Close.AssertAreClose(energy / state.Model.MolarMass, state[Property.ResidualMassInternalEnergy], 1e-13);
    }

    /// <summary>The volumes and the slope of the vapour pressure give the heat with the equation of Clapeyron.</summary>
    [TestMethod]
    public void The_heat_of_vaporisation_of_PC_SAFT_satisfies_Clapeyrons_equation()
    {
        FluidModel model = Fluid.Load("PCSAFT::PROPANE");
        double PressureAt(double temperature) => model.StateAt(T, temperature, Q, 0).Pressure;
        double slope = (8 * (PressureAt(300.1) - PressureAt(299.9)) - (PressureAt(300.2) - PressureAt(299.8))) / 1.2;
        double change = 1 / model.StateAt(T, 300, Q, 1).MolarDensity - 1 / model.StateAt(T, 300, Q, 0).MolarDensity;

        FluidState state = model.StateAt(T, 300, Q, 0.7);
        Close.AssertAreClose(300 * change * slope, state[Property.MolarHeatOfVaporisation], 1e-5);
        Close.AssertAreClose(300 * change * slope, state[Property.MolarHeatOfVaporisationAtConstantTemperature], 1e-5);
    }

    /// <summary>
    /// A table interpolates the enthalpies of liquid and vapour. Close to the critical point their difference would be wrong, and for
    /// this blend negative.
    /// </summary>
    [TestMethod]
    public void The_heat_of_vaporisation_of_a_table_is_right_close_to_the_critical_point()
    {
        FluidModel equations = Fluid.Load("SES36");
        FluidModel tables = GridTableModel.Create(
            equations, TableInterpolation.Bicubic, new GridTableOptions { ColumnCount = 30, RowCount = 30 });
        double Heat(FluidModel model, double temperature) => model.StateAt(T, temperature, Q, 0)[Property.MolarHeatOfVaporisation];

        Close.AssertAreClose(Heat(equations, 449.6), Heat(tables, 449.6), 1e-4);
        Assert.ThrowsException<PropertyNotAvailableException>(() => Heat(tables, 450));
    }
    /// <summary>The fitted curves of these blends fall next to their end, or go on after liquid and vapour have become the same.</summary>
    [TestMethod]
    [DataRow("R407C", 359.34, Property.SaturationPressureSlope)]
    [DataRow("R407C", 359.34, Property.MolarHeatOfVaporisation)]
    [DataRow("R404A", 345.2699, Property.MolarSaturationHeatCapacity)]
    [DataRow("SES36", 450.6, Property.MolarHeatOfVaporisation)]
    [DataRow("SES36", 450.6, Property.MassHeatOfVaporisationAtConstantTemperature)]
    [DataRow("SES36", 450.6, Property.SaturationPressureSlope)]
    public void A_blend_next_to_its_critical_point_is_refused(string name, double temperature, Property property)
    {
        FluidState liquid = Fluid.Load(name).StateAt(T, temperature, Q, 0);

        Assert.ThrowsException<PropertyNotAvailableException>(() => liquid[property]);
    }

    /// <summary>
    /// The curves of these blends go on a little after the equation has lost the difference between liquid and vapour. Before that,
    /// the liquid is clearly denser. In between, every value would only come from the small difference between the two curves.
    /// </summary>
    /// <param name="name">Name of the blend.</param>
    /// <param name="last">In K. Here the equation still distinguishes liquid and vapour.</param>
    /// <param name="end">In K. The end of the curves.</param>
    [TestMethod]
    [DataRow("R410A", 344.41, 344.494)]
    [DataRow("R507A", 343.66, 343.765)]
    [DataRow("SES36", 449.61, 450.7)]
    public void A_blend_without_two_densities_has_no_heat_of_vaporisation(string name, double last, double end)
    {
        Property[] properties =
        [
            Property.SaturationPressureSlope, Property.MolarHeatOfVaporisation,
            Property.MolarHeatOfVaporisationAtConstantTemperature, Property.MolarSaturationHeatCapacity,
        ];
        FluidModel model = Fluid.Load(name);
        foreach (double quality in new[] { 0.0, 1.0 })
        {
            Assert.IsTrue(model.StateAt(T, last, Q, quality)[Property.MolarHeatOfVaporisation] > 500);
            foreach (double distance in new[] { 0.001, 0.002, 0.003, 0.004, 0.01, 0.03, 0.05, 0.07 })
            {
                FluidState state = model.StateAt(T, end - distance, Q, quality);
                foreach (Property property in properties)
                {
                    Assert.ThrowsException<PropertyNotAvailableException>(() => state[property], $"{property} {distance} {quality}");
                }
            }
        }
    }

    [TestMethod]
    [DataRow("SRK::Methane", Property.JouleThomsonCoefficient)]
    [DataRow("SRK::Methane", Property.IdealGasSpeedOfSound)]
    [DataRow("SRK::Methane", Property.HeatCapacityRatio)]
    public void Cubic_equations_have_the_new_properties(string name, Property property) =>
        Assert.IsTrue(Fluid.Load(name).StateAt(T, 300, P, 1e6)[property] > 0);
}
