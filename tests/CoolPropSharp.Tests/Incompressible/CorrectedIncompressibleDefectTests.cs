using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Incompressible;

/// <summary>Errors of CoolProp 8.1.0 that are corrected here. The proofs are in docs/DIFFERENCES.md.</summary>
[TestClass]
public class CorrectedIncompressibleDefectTests
{
    /// <summary>
    /// The coefficients are in ExampleSecCool.json. The original evaluates them at the pressure and returns NaN, so
    /// that it calculates a density of 968.618 kg/m³ at 224 K, where the solution is frozen.
    /// </summary>
    [TestMethod]
    public void Defect_07_A10_1_The_freezing_point_of_ExampleSecCool_depends_on_its_concentration()
    {
        IncompressibleModel brine = Liquids.Model("ExampleSecCool", 0.1);
        const double X = 0.1 - 0.2775556;
        double byHand = 250.1768 - 110.4051 * X - 120.7623 * X * X - 93.43458 * X * X * X;

        Close.AssertAreClose(byHand, brine.Constant(Property.FreezingTemperature), 1e-14);
        Assert.AreEqual(266.5, byHand, 0.05);
        Assert.ThrowsException<OutOfRangeException>(() => brine.At(224, 1e6));
    }

    /// <summary>
    /// The densities belong to liquid states between 268 K and 315 K. The original refuses them, because the brine
    /// would be less dense both at 173 K, where it is frozen, and at 373 K.
    /// </summary>
    [TestMethod]
    [DataRow(1000.0)]
    [DataRow(1003.6652377967806)]
    [DataRow(1006.0)]
    public void Defect_07_A10_2_A_dilute_brine_is_found_from_its_density(double density)
    {
        IncompressibleModel brine = Liquids.Model("MEG", 0.06);

        IncompressibleState state = brine.StateAt(Property.MassDensity, density, Property.Pressure, 5e6);

        Close.AssertAreClose(density, brine.At(state.Temperature, 5e6).MassDensity, 1e-14);
    }

    /// <summary>
    /// At this extreme pressure the enthalpy of DowJ first rises and then falls with temperature, and the original
    /// refuses a state that it calculated itself.
    /// </summary>
    [TestMethod]
    public void Defect_07_A10_2_A_state_is_found_from_enthalpy_although_the_curve_bends_back()
    {
        const double Pressure = 137_471_040.52247936;
        const double EnthalpyOfOriginal = 387_962.55826590664; // at 612.4540818880797 K

        IncompressibleState state = Liquids.Model("DowJ")
            .StateAt(Property.MassEnthalpy, EnthalpyOfOriginal, Property.Pressure, Pressure);

        Close.AssertAreClose(EnthalpyOfOriginal, state.MassEnthalpy, 1e-13);
    }

    /// <summary>
    /// Several temperatures fit these values. The expected ones are from the DLL of CoolProp 8.1.0, which searches the
    /// whole range of the data. So does this library first.
    /// </summary>
    [TestMethod]
    [DataRow("Air", null, Property.MassEnthalpy, 50000.0, 1e7, 234.249, 1e-3)]
    [DataRow("Air", null, Property.MassEnthalpy, -47628.713983027745, 943327.8496108134, 243.98404585525128, 1e-9)]
    [DataRow("Air", null, Property.MassEntropy, -242644.6706230937, 81667059.66001381, 294.404502118683, 1e-9)]
    [DataRow("VCA", 0.1512846, Property.MassDensity, 1137.2365136, 216962.3, 290.4572, 1e-3)]
    [DataRow("VCA", 0.15147386744454217, Property.MassDensity, 1137.5343162992829, 44302.00764158694, 289.64022507783847, 1e-9)]
    [DataRow("LiBr", 0.7488974549, Property.MassDensity, 2056.990047, 549768.4, 275.592, 1e-3)]
    public void Among_several_temperatures_the_one_of_the_original_is_returned(
        string name, double? fraction, Property property, double value, double pressure, double expected, double tolerance)
    {
        IncompressibleState state = Liquids.Model(name, fraction)
            .StateAt(property, value, Property.Pressure, pressure);

        Assert.AreEqual(expected, state.Temperature, tolerance);
        Close.AssertAreClose(value, state[property], 1e-11);
    }

    /// <summary>With the old fits the original stops after ten steps. With the new fits it returns this value.</summary>
    [TestMethod]
    public void Defect_07_A10_3_The_search_for_a_density_has_enough_steps_with_the_old_fits()
    {
        IncompressibleModel brine = Liquids.Model("MCA", 0.15, useOldFits: true);

        IncompressibleState state = brine.StateAt(Property.MassDensity, 1135.735234, Property.Pressure, 1e8);

        Close.AssertAreClose(1135.735234, brine.At(state.Temperature, 1e8).MassDensity, 1e-14);
        Assert.AreEqual(271.1499989715137, state.Temperature, 1e-3);
    }

    /// <summary>
    /// The original returns 0 for both. The expected values are finite differences of the original's own density
    /// between two pressures, at constant enthalpy and at constant entropy.
    /// </summary>
    [TestMethod]
    public void Defect_07_A10_4_Density_changes_with_pressure_at_constant_enthalpy_or_entropy()
    {
        IncompressibleState brine = Liquids.Model("MEG", 0.4).At(300, 1e6);
        double DensityPerPressureAtConstant(Property property) =>
            brine.PartialDerivative(Property.MassDensity, Property.Pressure, property);

        Close.AssertAreClose(1.1741e-7, DensityPerPressureAtConstant(Property.MassEnthalpy), 1e-3);
        Close.AssertAreClose(-2.0122e-8, DensityPerPressureAtConstant(Property.MassEntropy), 1e-3);
        Assert.AreEqual(0, DensityPerPressureAtConstant(Property.Temperature));
    }

    /// <summary>
    /// At constant pressure ds = dh / T. So the entropy between the reference state and a hotter state lies between
    /// h / T and h / T0. The original returns the same enthalpies, but its entropies violate that: 52548.9 J/(kg·K)
    /// for sodium-potassium and 7.89e9 J/(kg·K) for the ice slurry.
    /// </summary>
    [TestMethod]
    [DataRow("NaK", 1.0, 600.0, 451935.56867048715)]
    [DataRow("NaK", 1.0, 850.0, 832112.586528116)]
    [DataRow("ExampleSolution", 0.2, 250.0, -41742.48220915505)]
    [DataRow("IceEA", 0.2, 250.0, -6495675.409634712)]
    [DataRow("LBE", 1.0, 600.0, 45186.78779280465)]
    public void Defect_07_A10_6_Entropy_agrees_with_enthalpy_when_the_reference_lies_outside_of_the_data(
        string name, double fraction, double temperature, double enthalpyOfOriginal)
    {
        IncompressibleState state = Liquids.Model(name, fraction).At(temperature, 1e5);

        // The pressure is not exactly that of the reference state, which changes the enthalpy by 1 J/kg.
        Assert.AreEqual(enthalpyOfOriginal, state.MassEnthalpy, 1e-9 * Math.Abs(enthalpyOfOriginal));
        double[] limits = [state.MassEnthalpy / temperature, state.MassEnthalpy / 293.15];
        Assert.IsTrue(limits.Min() < state.MassEntropy && state.MassEntropy < limits.Max(), $"{state.MassEntropy}");
    }

    /// <summary>
    /// The heat capacity of NaK is linear in the temperature, so the integral of c / T can be written down. The old
    /// fit of the original describes the same line and leads to 1052.666559534383 J/(kg·K).
    /// </summary>
    [TestMethod]
    public void Defect_07_A10_6_Entropy_of_sodium_potassium_is_the_integral_of_heat_capacity_over_temperature()
    {
        const double SlopeOfHeatCapacity = 25.8 / 150; // NaK.json: 1520.4 + 25.8 (T - 723.15) / 150
        const double HeatCapacityAtZero = 1520.4 - SlopeOfHeatCapacity * 723.15;
        double byHand = HeatCapacityAtZero * Math.Log(600 / 293.15) + SlopeOfHeatCapacity * (600 - 293.15);

        IncompressibleState state = Liquids.Model("NaK").At(600, 1e5);

        Assert.AreEqual(byHand, state.MassEntropy, 0.01); // The pressure has a small influence.
        Close.AssertAreClose(1052.666559534383, state.MassEntropy, 1e-12);
    }

    /// <summary>Kept as in the original: the heat capacity does not depend on pressure, but the enthalpy does.</summary>
    [TestMethod]
    public void Kept_07_A10_5_Heat_capacity_is_that_at_zero_pressure()
    {
        IncompressibleModel brine = Liquids.Model("MEG", 0.4);
        double SlopeOfEnthalpy(double pressure) => Liquids.Slope(T => brine.At(T, pressure).MassEnthalpy, 300);

        Assert.AreEqual(brine.At(300, 1e5).MassIsobaricHeatCapacity, brine.At(300, 1e8).MassIsobaricHeatCapacity);
        Assert.AreEqual(3546.73, brine.At(300, 1e8).MassIsobaricHeatCapacity, 0.01);
        Assert.AreEqual(3532.42, SlopeOfEnthalpy(1e7), 0.01);
        Assert.AreEqual(3403.65, SlopeOfEnthalpy(1e8), 0.01);
    }
}
