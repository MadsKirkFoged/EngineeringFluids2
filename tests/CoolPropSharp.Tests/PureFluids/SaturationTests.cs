using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.PureFluids;
using CoolPropSharp.PureFluids.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Liquid and vapour are in equilibrium when temperature, pressure and Gibbs energy are equal. This is checked for the
/// fitted functions, for the iteration and for the method that is used close to the critical point.
/// </summary>
[TestClass]
public class SaturationTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property Q = Property.MolarQuality;

    private static readonly PureFluidOptions s_iterated = new() { UseSuperancillaries = false };

    [TestMethod]
    [DataRow("Water", 300)]
    [DataRow("Water", 640)]
    [DataRow("R134a", 250)]
    [DataRow("n-Dodecane", 400)]
    [DataRow("Helium", 4)]
    public void Liquid_and_vapour_are_in_equilibrium(string fluid, double temperature)
    {
        foreach (PureFluidOptions options in new[] { PureFluidOptions.Default, s_iterated })
        {
            PureFluidModel model = Fluid.LoadPure(fluid, options);
            PureFluidState liquid = model.StateAt(T, temperature, Q, 0);
            PureFluidState vapour = model.StateAt(T, temperature, Q, 1);

            double sizeOfGibbsEnergy = model.Constant(Property.GasConstant) * temperature;
            Assert.AreEqual(
                liquid[Property.MolarGibbsEnergy], vapour[Property.MolarGibbsEnergy], 1e-10 * sizeOfGibbsEnergy);
            Assert.AreEqual(liquid.Pressure, vapour.Pressure);
            AssertAreClose(vapour.Pressure, PressureOfEquation(model, vapour), 1e-9);
        }
    }

    [TestMethod]
    public void Iteration_agrees_with_the_original_without_superancillaries()
    {
        // Recorded from the original DLL, version 8.1.0: docs/behaviour/03-pure-flash.md, 19.
        PureFluidState liquid = Fluid.LoadPure("Water", s_iterated).StateAt(T, 400, Q, 0);

        AssertAreClose(245769.3455742288, liquid.Pressure, 1e-10);
        AssertAreClose(52038.41760182588, liquid.MolarDensity, 1e-12);
    }

    [TestMethod]
    [DataRow("Water")]
    [DataRow("R134a")]
    [DataRow("Cyclopentane")]
    [DataRow("Helium")]
    [DataRow("R1234ze(Z)")]
    public void Iteration_agrees_with_the_fitted_functions(string fluid)
    {
        PureFluidModel fitted = Fluid.LoadPure(fluid);
        PureFluidModel iterated = Fluid.LoadPure(fluid, s_iterated);
        double critical = fitted.Constant(Property.CriticalPressure);

        foreach (double reducedPressure in new[] { 0.05, 0.3, 0.9, 0.99, 0.999 })
        {
            foreach (int quality in new[] { 0, 1 })
            {
                PureFluidState expected = fitted.StateAt(P, reducedPressure * critical, Q, quality);
                PureFluidState actual = iterated.StateAt(P, reducedPressure * critical, Q, quality);

                AssertAreClose(expected.Temperature, actual.Temperature, 1e-9, $"T at {reducedPressure}");
                AssertAreClose(expected.MolarDensity, actual.MolarDensity, 1e-6, $"rho at {reducedPressure}");
            }
        }
    }

    /// <summary>
    /// The published triple-point pressure of methyl linoleate is 2.4 % lower than the pressure at which its equation boils 0.1 K
    /// below the triple point.
    /// </summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(1.01)]
    public void Iteration_reaches_a_triple_point_pressure_that_does_not_fit_to_the_equation(double multiple)
    {
        PureFluidModel model = Fluid.LoadPure("MethylLinoleate", s_iterated);
        double pressure = multiple * model.Constant(Property.TriplePointPressure);

        PureFluidState vapour = model.StateAt(P, pressure, Q, 1);

        AssertAreClose(pressure, PressureOfEquation(model, vapour), 1e-9);
        Assert.AreEqual(model.Constant(Property.TriplePointTemperature), vapour.Temperature, 0.3);
    }

    [TestMethod]
    [DataRow("Water", 647.0)]
    [DataRow("Helium", 5.1948)]
    public void Equal_areas_give_equal_pressures_and_Gibbs_energies(string fluid, double temperature)
    {
        EquationOfStateData data = FluidLibrary.Shipped.Find(fluid).EquationOfState;
        EquationOfState equation = EquationOfState.Create(data);

        (double liquidDensity, double vapourDensity) =
            EqualAreaConstruction.Solve(equation, temperature, data.Reducing.MolarDensity)!.Value;

        HomogeneousState liquid = equation.At(temperature, liquidDensity);
        HomogeneousState vapour = equation.At(temperature, vapourDensity);
        Assert.IsTrue(liquidDensity > vapourDensity);
        AssertAreClose(liquid.Pressure, vapour.Pressure, 1e-12);
        Assert.AreEqual(liquid.GibbsEnergy, vapour.GibbsEnergy, 1e-10 * equation.GasConstant * temperature);
    }

    [TestMethod]
    public void Above_the_critical_temperature_there_are_no_equal_areas()
    {
        EquationOfStateData data = FluidLibrary.Shipped.Find("Water").EquationOfState;

        Assert.IsNull(EqualAreaConstruction.Solve(EquationOfState.Create(data), 650, data.Reducing.MolarDensity));
    }

    [TestMethod]
    public void A_blend_boils_over_a_range_of_temperatures()
    {
        // R407C at 1 atm boils between about 229.5 and 236.6 K: E. W. Lemmon, Int. J. Thermophys. 24 (2003) 991.
        PureFluidModel blend = Fluid.LoadPure("R407C");

        double bubble = blend.StateAt(P, 101_325, Q, 0).Temperature;
        double middle = blend.StateAt(P, 101_325, Q, 0.5).Temperature;
        double dew = blend.StateAt(P, 101_325, Q, 1).Temperature;

        Assert.AreEqual(229.5, bubble, 0.1);
        Assert.AreEqual(236.6, dew, 0.1);
        AssertAreClose((bubble + dew) / 2, middle, 1e-14);
    }

    [TestMethod]
    public void The_quality_of_a_blend_at_a_given_temperature_must_be_0_or_1()
    {
        PureFluidModel blend = Fluid.LoadPure("R407C");

        Assert.ThrowsException<UnsupportedInputException>(() => blend.StateAt(T, 280, Q, 0.5));
        Assert.IsTrue(blend.StateAt(T, 280, Q, 0).Pressure > blend.StateAt(T, 280, Q, 1).Pressure);
    }

    [TestMethod]
    [DataRow(P, 0, T, 300, 0.01)]
    [DataRow(Property.MolarDensity, 0, T, 300, 0.01)]
    [DataRow(Property.MolarDensity, 1, T, 300, 0.01)]
    [DataRow(T, 0, P, 101_325, 0.001)]
    public void Simple_fitted_equations_are_close_to_the_exact_values(
        Property output, double quality, Property input, double value, double tolerance)
    {
        PureFluidModel water = Fluid.LoadPure("Water");

        double exact = water.StateAt(input, value, Q, quality)[output];

        AssertAreClose(exact, water.SaturationAncillary(output, quality, input, value), tolerance);
    }

    /// <summary>The pressure that follows from temperature and density.</summary>
    private static double PressureOfEquation(PureFluidModel model, PureFluidState state) =>
        model.Equations.Equation.PressureAt(state.Temperature, state.MolarDensity).Pressure;

    [TestMethod]
    [DataRow("R141b", 0.5)]
    [DataRow("MD2M", 0.95)]
    [DataRow("Air", 0.5)]
    public void The_lowest_state_of_the_saturation_curve_is_found_from_its_own_properties(string fluid, double quality)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);
        PureFluidState lowest = model.StateAt(
            Property.Pressure, model.Equations.Limits.TriplePressure, Property.MolarQuality, quality);

        var guess = new StartingGuess { Temperature = lowest.Temperature };
        foreach (Property property in new[] { Property.MolarDensity, Property.MolarEnthalpy, Property.MolarEntropy })
        {
            // A second state on the curve can have the same value, so a guess selects the one at the end.
            PureFluidState again = model.StateNear(guess, property, lowest[property], Property.MolarQuality, quality);

            Assert.AreEqual(lowest.Temperature, again.Temperature, 1e-6, $"{fluid}, {property}");
        }
    }

    [TestMethod]
    public void Two_solutions_close_together_are_both_seen()
    {
        // Water has its largest density at saturation near 277.1 K, so 0.1 K beside it there are two solutions.
        PureFluidModel water = Fluid.LoadPure("Water");
        PureFluidState state = water.StateAt(Property.Temperature, 277.0, Property.MolarQuality, 1e-6);

        Assert.ThrowsException<AmbiguousStateException>(
            () => water.StateAt(Property.MolarDensity, state.MolarDensity, Property.MolarQuality, 1e-6));
    }

    /// <summary>
    /// Just below its critical point the equation of R410A has three densities for one pressure. The liquid is the
    /// densest. The expected values were recorded from the original DLL, version 8.1.0.
    /// </summary>
    [TestMethod]
    [DataRow(344.2869035150742, 0, 7158.2307269)]
    [DataRow(344.2869035150742, 1, 5695.9042858)]
    [DataRow(344.4075702479339, 0, 6703.2763846)]
    public void The_boiling_liquid_of_a_blend_is_the_densest_solution(
        double temperature, double quality, double molarDensity)
    {
        PureFluidState state = Fluid.LoadPure("R410A").StateAt(
            Property.Temperature, temperature, Property.MolarQuality, quality);

        Close.AssertAreClose(molarDensity, state.MolarDensity, 1e-9, "density");
    }

    /// <summary>
    /// At 2819790.5 Pa the equation of SES36 has the same density for liquid and vapour. Temperature and density were
    /// recorded from the original DLL, version 8.1.0.
    /// </summary>
    [TestMethod]
    [DataRow(Property.MolarEnthalpy)]
    [DataRow(Property.MolarEntropy)]
    [DataRow(Property.MolarInternalEnergy)]
    public void A_blend_whose_liquid_and_vapour_are_the_same_is_found_from_its_pressure_and_energy(Property energy)
    {
        const double Pressure = 2819790.4975161473;
        PureFluidModel blend = Fluid.LoadPure("SES36");
        PureFluidState saturated = blend.StateAt(Property.Pressure, Pressure, Property.MolarQuality, 0);

        PureFluidState found = blend.StateAt(Property.Pressure, Pressure, energy, saturated[energy]);

        Close.AssertAreClose(450.09728486481464, found.Temperature, 1e-9, "temperature");
        Close.AssertAreClose(2172.3273163, found.MolarDensity, 1e-7, "density");
    }

    /// <summary>These were refused for a while, because the values lie between two pieces of a fitted curve.</summary>
    [TestMethod]
    [DataRow("Acetone", P, 976.4999850014764, 237.16172035735062)]
    [DataRow("Ammonia", Property.MolarDensity, 41662.47684291161, 216.525219495004)]
    public void A_boiling_liquid_at_the_joint_of_two_fitted_pieces_is_found(
        string fluid, Property property, double value, double temperature)
    {
        AssertAreClose(temperature, Fluid.LoadPure(fluid).StateAt(property, value, Q, 0).Temperature, 1e-13);
    }

    /// <summary>A pressure that differs from that of the triple point only by rounding is the boiling pressure.</summary>
    [TestMethod]
    [DataRow("Acetone", 178.5, 2.3264868888535277)]
    [DataRow("Argon", 83.806, 68892.47707909824)]
    public void Temperature_and_pressure_do_not_describe_a_fluid_that_boils_at_the_triple_point(
        string fluid, double temperature, double pressure)
    {
        Assert.ThrowsException<AmbiguousStateException>(() => Fluid.LoadPure(fluid).StateAt(T, temperature, P, pressure));
    }

    [TestMethod]
    [DataRow("Water", true)]
    [DataRow("Water", false)]
    [DataRow("n-Propane", true)]
    [DataRow("Air", true)]
    [DataRow("R410A", true)]
    public void The_pressures_alone_are_those_of_the_phases(string fluid, bool useSuperancillaries)
    {
        PureFluidModel model = Fluid.LoadPure(fluid, new PureFluidOptions { UseSuperancillaries = useSuperancillaries });
        SaturationCurve curve = model.Equations.Saturation;
        FluidLimits limits = model.Equations.Limits;
        int refused = 0;
        for (int i = -5; i <= 25; i++)
        {
            // From far below the triple point to above the critical point.
            double temperature = double.Lerp(limits.TripleTemperature, limits.CriticalTemperature, i / 20.0);
            try
            {
                SaturatedPhases phases = curve.AtTemperature(temperature);
                Assert.AreEqual((phases.Liquid.Pressure, phases.Vapour.Pressure), curve.PressuresAt(temperature));
            }
            catch (OutOfRangeException refusal)
            {
                refused++;
                Exception same = Assert.ThrowsException<OutOfRangeException>(() => curve.PressuresAt(temperature));
                Assert.AreEqual(refusal.Message, same.Message);
            }
        }

        Assert.AreNotEqual(0, refused);
    }
}
