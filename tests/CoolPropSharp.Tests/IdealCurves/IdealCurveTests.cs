using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.IdealCurves;

/// <summary>Checks <see cref="FluidModel.CalculateIdealCurve"/> with other properties of the same states.</summary>
[TestClass]
public sealed class IdealCurveTests
{
    private const double GasConstant = 8.314;

    private static readonly PureFluidOptions s_withoutLimits = new() { CheckLimits = false };

    private static readonly FluidModel[] s_models =
    [
        Fluid.LoadPure("Propane", s_withoutLimits),
        Fluid.LoadPure("Nitrogen", s_withoutLimits),
        Fluid.LoadPure("CarbonDioxide", s_withoutLimits),
        Fluid.LoadPure("Helium", s_withoutLimits),
        PureGergModel.Create(GergEdition.Gerg2008, "ethane", s_withoutLimits),
        CubicModel.Create(CubicEquation.PengRobinson, CubicFluid.Find("Propane")),
        CubicModel.Create(CubicEquation.PengRobinson, ["Methane", "Ethane"], new Composition(0.5, 0.5)),
        GergModel.Create(
            GergEdition.Gerg2008, ["methane", "ethane"], new Composition(0.5, 0.5), new MixtureOptions { CheckLimits = false }),
        Fluid.LoadMixture(["Methane", "Ethane"], new Composition(0.5, 0.5)),
    ];

    public static IEnumerable<object[]> Models => s_models.Select(model => new object[] { model });

    public static IEnumerable<object[]> Curves =>
        s_models.SelectMany(_ => Enum.GetValues<IdealCurve>(), (model, curve) => new object[] { model, curve });

    /// <summary>
    /// Each condition is written with derivatives that <see cref="FluidState.PartialDerivative"/> calculates from states. The
    /// curves themselves are found from the Helmholtz energy.
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(Curves))]
    public void Every_point_meets_its_condition(FluidModel model, IdealCurve curve)
    {
        if (HasNoCurve(model, curve))
        {
            Assert.ThrowsException<SolutionNotFoundException>(() => model.CalculateIdealCurve(curve));
            return;
        }

        // The attraction in the Peng-Robinson equation is a square that becomes zero at 8 to 13 times the critical temperature.
        // In a mixture its root changes direction there. So dB/dT jumps from one sign to the other and is never exactly zero.
        bool jumps = curve == IdealCurve.JouleInversion && model is CubicModel { Components.Count: > 1 };
        double tolerance = jumps ? 0.1 : 1e-7;
        foreach (IdealCurvePoint point in model.CalculateIdealCurve(curve))
        {
            FluidState state = model.StateAt(
                Property.Temperature, point.Temperature, Property.MolarDensity, point.MolarDensity);

            double thermalPressure = point.MolarDensity * GasConstant * point.Temperature;
            Close.AssertAreClose(state.Pressure, point.Pressure, 1e-6);
            Assert.AreEqual(0, DeviationOf(state, curve) / thermalPressure, tolerance, $"{model.Name} {point}");
        }
    }

    /// <summary>
    /// At low pressure Z = 1 + B(T)·rho. So the curves start at B = 0, at dB/dT = 0 and at B = T·dB/dT, apart from the small
    /// influence of 1 bar.
    /// </summary>
    [TestMethod]
    [DataRow("Propane")]
    [DataRow("Nitrogen")]
    [DataRow("CarbonDioxide")]
    [DataRow("Water")]
    [DataRow("Ammonia")]
    public void The_curves_start_where_the_second_virial_coefficient_says(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name, s_withoutLimits);

        Assert.AreEqual(0, RelativeDistanceFromZero(IdealCurve.Ideal, (b, _, _) => b), 0.003);
        Assert.AreEqual(0, RelativeDistanceFromZero(IdealCurve.Boyle, (b, _, _) => b), 0.003);
        Assert.AreEqual(0, RelativeDistanceFromZero(IdealCurve.JouleInversion, (_, slope, _) => slope), 0.003);
        Assert.AreEqual(0, RelativeDistanceFromZero(IdealCurve.JouleThomsonInversion, (b, slope, t) => b - t * slope), 0.003);

        // One step of Newton's method leads from the start of the curve to the zero of the condition.
        double RelativeDistanceFromZero(IdealCurve curve, Func<double, double, double, double> condition)
        {
            double start = fluid.CalculateIdealCurve(curve)[0].Temperature;
            double slope = (ValueAt(1.001 * start) - ValueAt(0.999 * start)) / 0.002;
            return ValueAt(start) / slope;

            double ValueAt(double temperature)
            {
                FluidState thin = fluid.StateAt(Property.Temperature, temperature, Property.MolarDensity, 1e-3);
                return condition(
                    thin[Property.SecondVirialCoefficient],
                    thin[Property.SecondVirialCoefficientTemperatureDerivative],
                    temperature);
            }
        }
    }

    /// <summary>Temperatures at 1e5 Pa that the method of CoolProp 8.1.0 finds with the states of its DLL.</summary>
    [TestMethod]
    [DataRow("Propane", IdealCurve.Ideal, 871.9)]
    [DataRow("Propane", IdealCurve.JouleThomsonInversion, 1607.8)]
    [DataRow("Methane", IdealCurve.JouleThomsonInversion, 979.7)]
    [DataRow("Water", IdealCurve.Boyle, 1519.2)]
    [DataRow("PR::Propane", IdealCurve.JouleInversion, 2614.1)]
    [DataRow("Methane[0.5]&Ethane[0.5]", IdealCurve.Ideal, 648.3)]
    public void The_curves_start_at_the_temperatures_of_the_original(string fluid, IdealCurve curve, double expected) =>
        Assert.AreEqual(expected, Fluid.Load(fluid).CalculateIdealCurve(curve)[0].Temperature, 0.06);

    [TestMethod]
    [DataRow("Propane", IdealCurve.JouleThomsonInversion, 0)]
    [DataRow("Water", IdealCurve.JouleThomsonInversion, 0)]
    [DataRow("PR::Propane", IdealCurve.JouleThomsonInversion, 0)]
    [DataRow("R410A", IdealCurve.JouleThomsonInversion, 0)]
    public void The_inversion_curve_ends_at_the_boiling_liquid(string fluid, IdealCurve curve, double quality)
    {
        FluidModel model = Fluid.Load(fluid);

        IdealCurvePoint end = model.CalculateIdealCurve(curve)[^1];

        FluidState boiling = model.StateAt(Property.Temperature, end.Temperature, Property.MolarQuality, quality);
        Close.AssertAreClose(boiling.MolarDensity, end.MolarDensity, 1e-3);
    }

    [TestMethod]
    [DynamicData(nameof(Models))]
    public void The_curves_are_continuous(FluidModel model)
    {
        foreach (IdealCurve curve in Enum.GetValues<IdealCurve>().Where(curve => !HasNoCurve(model, curve)))
        {
            IReadOnlyList<IdealCurvePoint> points = model.CalculateIdealCurve(curve);

            Assert.IsTrue(points.Count > 50);
            Assert.AreEqual(1e5, points[0].Pressure, 1e3);
            foreach ((IdealCurvePoint last, IdealCurvePoint next) in points.Zip(points.Skip(1)))
            {
                Assert.IsTrue(Math.Abs(Math.Log(next.Temperature / last.Temperature)) < 0.051);
                Assert.IsTrue(Math.Abs(Math.Log(next.MolarDensity / last.MolarDensity)) < 0.051);
            }
        }
    }

    /// <summary>
    /// A few heavy molecules raise the highest critical temperature of the components, but hardly the start of the curve. The
    /// second virial coefficient changes its sign there.
    /// </summary>
    [TestMethod]
    [DataRow("Methane[0.98]&n-Decane[0.02]")]
    [DataRow("Methane[0.9999]&n-Decane[0.0001]")]
    [DataRow("Hydrogen[0.9]&Methane[0.1]")]
    [DataRow("Hydrogen[0.8]&CarbonDioxide[0.2]")]
    [DataRow("GERG2008::Hydrogen[0.9]&Methane[0.1]")]
    [DataRow("SRK::Hydrogen[0.9]&Methane[0.1]")]
    public void A_curve_can_start_below_the_critical_temperature_of_a_component(string fluid)
    {
        var mixture = (MixtureModel)Fluid.Load(fluid);

        foreach (IdealCurve curve in new[] { IdealCurve.Ideal, IdealCurve.Boyle })
        {
            double start = mixture.CalculateIdealCurve(curve)[0].Temperature;
            Assert.IsTrue(VirialCoefficientAt(0.98 * start) < 0);
            Assert.IsTrue(VirialCoefficientAt(1.02 * start) > 0);
        }

        double VirialCoefficientAt(double temperature) => mixture
            .StateAt(Property.Temperature, temperature, Property.MolarDensity, 1e-3, Phase.Gas)[Property.SecondVirialCoefficient];
    }

    [TestMethod]
    public void Without_a_stable_gas_at_the_start_there_is_no_curve()
    {
        var error = Assert.ThrowsException<SolutionNotFoundException>(
            () => Fluid.Load("Helium[0.9]&Nitrogen[0.1]").CalculateIdealCurve(IdealCurve.Boyle));

        StringAssert.Contains(error.Message, "no stable gas");
    }

    /// <summary>These fluids do not mix at high pressure, even above the critical temperatures of both.</summary>
    [TestMethod]
    [DataRow("Water[0.9]&Methane[0.1]")]
    [DataRow("Hydrogen[0.5]&Water[0.5]")]
    [DataRow("Helium[0.5]&Nitrogen[0.5]")]
    [DataRow("Methane[0.5]&Ethane[0.5]")]
    public void Every_point_of_a_mixture_is_stable(string fluid)
    {
        FluidModel mixture = Fluid.Load(fluid);
        foreach (IdealCurve curve in Enum.GetValues<IdealCurve>().Where(curve => !HasNoCurve(mixture, curve)))
        {
            foreach (IdealCurvePoint point in mixture.CalculateIdealCurve(curve))
            {
                FluidState stable = mixture.StateAt(
                    Property.Temperature, point.Temperature, Property.Pressure, point.Pressure);
                Assert.IsNull(stable.VapourQuality, $"{curve}, {point}");
                Close.AssertAreClose(stable.MolarDensity, point.MolarDensity, 1e-5);
            }
        }
    }

    /// <summary>
    /// The molecules fill up to 94 % of the space on this curve. The searches for a density only go to 90 %, but the curve must
    /// not end there.
    /// </summary>
    [TestMethod]
    [DataRow("PR::Propane")]
    [DataRow("SRK::Water")]
    [DataRow("PR::Methane[0.5]&Ethane[0.5]")]
    public void The_ideal_curve_of_a_cubic_equation_ends_at_the_lowest_temperature(string fluid)
    {
        FluidModel model = Fluid.Load(fluid);

        double end = model.CalculateIdealCurve(IdealCurve.Ideal)[^1].Temperature;

        Close.AssertAreClose(model.Constant(Property.MinimumTemperature), end, 1e-3);
    }

    /// <summary>
    /// The Joule inversion curve of R123 would turn by 90° at 334 K and lead to a dense fluid of 978 K without pressure.
    /// </summary>
    [TestMethod]
    public void No_curve_has_a_corner()
    {
        foreach (string name in Fluid.Names)
        {
            FluidModel fluid = Fluid.LoadPure(name);
            foreach (IdealCurve curve in Enum.GetValues<IdealCurve>())
            {
                try
                {
                    AssertIsSmooth(fluid.CalculateIdealCurve(curve), $"{name} {curve}");
                }
                catch (SolutionNotFoundException)
                {
                    // Some fluids do not have every curve.
                }
            }
        }

        static void AssertIsSmooth(IReadOnlyList<IdealCurvePoint> points, string name)
        {
            double[] directions = [.. points.Zip(points.Skip(1), (last, next) => Math.Atan2(
                Math.Log(next.MolarDensity / last.MolarDensity), Math.Log(next.Temperature / last.Temperature)))];
            foreach ((double last, double next) in directions.Zip(directions.Skip(1)))
            {
                Assert.IsTrue(Math.Cos(next - last) > 0.49, name);
            }
        }
    }

    /// <summary>
    /// Far outside its range, an equation can lead the Joule inversion curve back to the thin gas and then to any temperature.
    /// </summary>
    [TestMethod]
    [DataRow("Ammonia[0.3]&Water[0.7]")]
    [DataRow("R421A.mix")]
    [DataRow("R422E.mix")]
    public void No_curve_returns_to_the_thin_gas(string fluid)
    {
        IReadOnlyList<IdealCurvePoint> points = Fluid.Load(fluid).CalculateIdealCurve(IdealCurve.JouleInversion);

        Assert.IsTrue(points.Count is > 50 and < 1000);
        Assert.IsTrue(points.All(point => point.MolarDensity >= points[0].MolarDensity));
    }

    /// <summary>
    /// The equations of cyclopropane and propyne are only valid up to 473 K. When they are extrapolated, the attraction of the molecules
    /// never ends: the second virial coefficient stays negative.
    /// </summary>
    [TestMethod]
    public void Every_other_fluid_has_an_inversion_curve()
    {
        string[] withoutCurve = ["CycloPropane", "Propyne"];
        foreach (string name in withoutCurve)
        {
            Assert.ThrowsException<SolutionNotFoundException>(
                () => Fluid.LoadPure(name).CalculateIdealCurve(IdealCurve.JouleThomsonInversion));
        }

        foreach (string name in Fluid.Names.Except(withoutCurve))
        {
            PureFluidModel fluid = Fluid.LoadPure(name);
            IReadOnlyList<IdealCurvePoint> points = fluid.CalculateIdealCurve(IdealCurve.JouleThomsonInversion);
            Assert.IsTrue(points[0].Temperature > 1.5 * fluid.Constant(Property.CriticalTemperature), name);
            Assert.IsTrue(points.Count > 50, name);
        }
    }

    [TestMethod]
    [DataRow("INCOMP::Water")]
    [DataRow("IF97::Water")]
    [DataRow("PCSAFT::PROPANE")]
    public void Models_without_Helmholtz_energy_have_none(string fluid) => Assert.ThrowsException<PropertyNotAvailableException>(
        () => Fluid.Load(fluid).CalculateIdealCurve(IdealCurve.Boyle));

    /// <summary>In the accurate equation of methane, dB/dT approaches zero, but never reaches it.</summary>
    private static bool HasNoCurve(FluidModel model, IdealCurve curve) =>
        curve == IdealCurve.JouleInversion && model is MultiFluidModel;

    private static double DeviationOf(FluidState state, IdealCurve curve)
    {
        double Slope(Property of, Property along, Property at) => state.PartialDerivative(of, along, at);
        return curve switch
        {
            IdealCurve.Ideal => (state[Property.CompressibilityFactor] - 1) * state.Pressure,
            IdealCurve.Boyle =>
                state.Pressure - state.MolarDensity * Slope(Property.Pressure, Property.MolarDensity, Property.Temperature),
            IdealCurve.JouleInversion =>
                state.Pressure - state.Temperature * Slope(Property.Pressure, Property.Temperature, Property.MolarDensity),
            _ => state.Pressure * (1 + state.Temperature / state.MolarDensity
                * Slope(Property.MolarDensity, Property.Temperature, Property.Pressure)),
        };
    }
}
