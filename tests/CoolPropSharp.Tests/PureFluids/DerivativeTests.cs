using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>Compares derivatives with finite differences and thermodynamic identities.</summary>
[TestClass]
public class DerivativeTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property Q = Property.MolarQuality;
    private const Property Rho = Property.MolarDensity;
    private const Property H = Property.MolarEnthalpy;
    private const Property S = Property.MolarEntropy;
    private const Property U = Property.MolarInternalEnergy;

    [TestMethod]
    [DataRow(Rho, P, T)]
    [DataRow(H, T, P)]
    [DataRow(S, P, H)]
    [DataRow(T, P, S)]
    [DataRow(U, Rho, S)]
    [DataRow(Property.MassDensity, Property.MassEnthalpy, P)]
    [DataRow(Property.SpeedOfSound, P, T)]
    [DataRow(Property.MolarIsobaricHeatCapacity, T, P)]
    public void First_derivatives_of_a_single_phase_agree_with_finite_differences(
        Property of, Property withRespectTo, Property heldConstant)
    {
        PureFluidModel fluid = Fluid.LoadPure("R134a");
        PureFluidState state = fluid.StateAt(T, 330, P, 5e5);

        double expected = DifferenceQuotient(fluid, state, s => s[of], withRespectTo, heldConstant, 1e-4);

        AssertAreClose(expected, state.PartialDerivative(of, withRespectTo, heldConstant), 1e-6);
    }

    [TestMethod]
    [DataRow(Rho, H, P, P, H)]
    [DataRow(H, T, P, P, T)]
    [DataRow(P, T, Rho, Rho, S)]
    public void Second_derivatives_of_a_single_phase_agree_with_finite_differences(
        Property of, Property first, Property firstConstant, Property second, Property secondConstant)
    {
        PureFluidModel fluid = Fluid.LoadPure("R134a");
        PureFluidState state = fluid.StateAt(T, 330, P, 5e5);

        double expected = DifferenceQuotient(
            fluid, state, s => s.PartialDerivative(of, first, firstConstant), second, secondConstant, 1e-4);

        AssertAreClose(
            expected, state.SecondPartialDerivative(of, first, firstConstant, second, secondConstant), 1e-6);
    }

    [TestMethod]
    public void Heat_capacity_and_speed_of_sound_are_derivatives_too()
    {
        PureFluidState state = Fluid.LoadPure("CarbonDioxide").StateAt(T, 320, P, 1e7);

        AssertAreClose(state[Property.MolarIsobaricHeatCapacity], state.PartialDerivative(H, T, P), 1e-12);
        AssertAreClose(state[Property.MolarIsochoricHeatCapacity], state.PartialDerivative(U, T, Rho), 1e-12);
        AssertAreClose(
            state.SpeedOfSound * state.SpeedOfSound, state.PartialDerivative(P, Property.MassDensity, S), 1e-12);
        AssertAreClose(1, state.PartialDerivative(P, P, T), 1e-14);
        Assert.AreEqual(0, state.PartialDerivative(P, T, P));
    }

    [TestMethod]
    [DataRow("R134a")]
    [DataRow("Water")]
    public void The_slope_of_the_vapour_pressure_follows_the_equation_of_Clapeyron(string fluid)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);
        PureFluidState state = model.StateAt(T, 350, Q, 0.3);
        double difference = (model.StateAt(T, 350.01, Q, 0).Pressure - model.StateAt(T, 349.99, Q, 0).Pressure) / 0.02;

        AssertAreClose(difference, state.SaturationDerivative(P, T), 1e-7);
        AssertAreClose(1 / difference, state.SaturationDerivative(T, P), 1e-7);
        Assert.AreEqual(1, model.StateAt(T, 350, Q, 0).SaturationDerivative(P, P));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(0.4)]
    [DataRow(1)]
    public void Derivatives_along_saturation_agree_with_finite_differences(double quality)
    {
        PureFluidModel model = Fluid.LoadPure("n-Propane");
        PureFluidState state = model.StateAt(P, 1e6, Q, quality);

        foreach (Property property in new[] { T, Rho, H, S, U, Property.MassEnthalpy })
        {
            double expected = DifferenceQuotient(model, state, s => s[property], P, Q, 1e-4);

            AssertAreClose(expected, state.SaturationDerivative(property, P), 1e-6, property.ToString());
        }
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void Second_derivatives_along_saturation_agree_with_finite_differences(double quality)
    {
        PureFluidModel model = Fluid.LoadPure("n-Propane");
        PureFluidState state = model.StateAt(P, 1e6, Q, quality);

        foreach (Property property in new[] { T, Rho, H, S })
        {
            double expected = DifferenceQuotient(model, state, s => s.SaturationDerivative(property, P), P, Q, 1e-4);

            AssertAreClose(expected, state.SecondSaturationDerivative(property), 1e-6, property.ToString());
        }
    }

    [TestMethod]
    [DataRow("R134a")]
    [DataRow("Water")]
    [DataRow("CarbonDioxide")]
    public void Derivatives_of_a_boiling_fluid_agree_with_finite_differences(string fluid)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);
        PureFluidState state = model.StateAt(P, 0.4 * model.Constant(Property.CriticalPressure), Q, 0.3);

        AssertAreClose(
            DifferenceQuotient(model, state, s => s.MolarDensity, H, P, 1e-4),
            state.PartialDerivative(Rho, H, P),
            1e-6);
        AssertAreClose(
            DifferenceQuotient(model, state, s => s.MolarDensity, P, H, 1e-4),
            state.PartialDerivative(Rho, P, H),
            1e-6);
        AssertAreClose(
            DifferenceQuotient(model, state, s => s.PartialDerivative(Rho, H, P), P, H, 1e-4),
            state.SecondTwoPhaseDerivative(),
            1e-6);
        AssertAreClose(
            DifferenceQuotient(model, state, s => s[U], T, Rho, 1e-4),
            state[Property.MolarIsochoricHeatCapacity],
            1e-6);
    }

    [TestMethod]
    public void The_splined_density_joins_the_real_one_at_both_ends()
    {
        PureFluidModel model = Fluid.LoadPure("R134a");
        const double EndQuality = 0.1;
        PureFluidState start = model.StateAt(P, 5e5, Q, 0);
        PureFluidState end = model.StateAt(P, 5e5, Q, EndQuality);

        SplinedDensity atStart = start.SplinedDensity(EndQuality);
        SplinedDensity atEnd = end.SplinedDensity(EndQuality);

        AssertAreClose(start.MolarDensity, atStart.MolarDensity, 1e-12);
        AssertAreClose(start.PartialDerivative(Rho, H, P), atStart.MolarDensityPerEnthalpy, 1e-12);
        AssertAreClose(start.PartialDerivative(Rho, P, H), atStart.MolarDensityPerPressure, 1e-10);
        AssertAreClose(end.MolarDensity, atEnd.MolarDensity, 1e-12);
        AssertAreClose(end.PartialDerivative(Rho, H, P), atEnd.MolarDensityPerEnthalpy, 1e-10);
        AssertAreClose(end.PartialDerivative(Rho, P, H), atEnd.MolarDensityPerPressure, 1e-10);
    }

    [TestMethod]
    public void The_splined_density_ends_at_its_end_quality()
    {
        PureFluidState state = Fluid.LoadPure("R134a").StateAt(P, 5e5, Q, 0.2);

        Assert.ThrowsException<OutOfRangeException>(() => state.SplinedDensity(0.1));
        Assert.ThrowsException<OutOfRangeException>(() => state.SplinedDensity(1.1));
    }

    [TestMethod]
    public void Derivatives_that_need_liquid_and_vapour_are_refused_for_a_single_phase()
    {
        PureFluidState gas = Fluid.LoadPure("R134a").StateAt(T, 330, P, 5e5);

        Assert.ThrowsException<PropertyNotAvailableException>(() => gas.SaturationDerivative(P, T));
        Assert.ThrowsException<PropertyNotAvailableException>(() => gas.TwoPhaseDerivative(Rho, H, P));
        Assert.ThrowsException<PropertyNotAvailableException>(() => gas.SplinedDensity(0.1));
    }

    /// <summary>Changes one property a little in both directions while the other stays the same.</summary>
    private static double DifferenceQuotient(
        PureFluidModel fluid,
        PureFluidState state,
        Func<PureFluidState, double> value,
        Property varied,
        Property constant,
        double relativeStep)
    {
        double step = relativeStep * Math.Abs(varied == Q ? 1 : state[varied]);
        double At(double x) => value(fluid.StateAt(varied, state[varied] + x, constant, state[constant]));

        // The error is proportional to the fourth power of the step.
        return (8 * (At(step) - At(-step)) - (At(2 * step) - At(-2 * step))) / (12 * step);
    }
}
