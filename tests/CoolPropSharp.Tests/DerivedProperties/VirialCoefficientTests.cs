using CoolPropSharp.Helmholtz;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.DerivedProperties;

[TestClass]
public sealed class VirialCoefficientTests
{
    private const Property T = Property.Temperature;
    private const Property D = Property.MolarDensity;

    private static readonly double[] s_reducedTemperatures = [0.7, 1, 1.5, 2.5];

    /// <summary>
    /// The coefficients are taken at a density of nearly zero. Here they are compared with the change of the derivatives over densities
    /// that are large enough for differences.
    /// </summary>
    [TestMethod]
    public void The_fourth_and_fifth_coefficients_continue_the_series()
    {
        foreach (string name in Fluid.Names)
        {
            EquationOfState equation = Fluid.LoadPure(name).Equations.Equation;
            foreach (double reducedTemperature in s_reducedTemperatures)
            {
                double temperature = reducedTemperature * equation.ReducingTemperature;
                double unit = equation.ReducingDensity;
                VirialCoefficients virial = equation.VirialCoefficientsAt(temperature);
                HelmholtzDerivatives thin = At(1e-12);

                double fourth = Limit(step => (At(step).DeltaDelta - thin.DeltaDelta) / step, 1e-3) / (2 * Math.Pow(unit, 3));
                double fifth = Limit(step => (At(step).DeltaDeltaDelta - thin.DeltaDeltaDelta) / step, 1e-3) / (6 * Math.Pow(unit, 4));

                Close.AssertAreClose(fourth, virial.Fourth, 1e-6, $"D of {name} at {temperature} K");
                Close.AssertAreClose(fifth, virial.Fifth, 1e-6, $"E of {name} at {temperature} K");

                HelmholtzDerivatives At(double delta) =>
                    equation.ResidualAt(temperature, delta * unit).DividedByPowersOf(1 / reducedTemperature, delta);
            }
        }
    }

    [TestMethod]
    public void The_series_gives_the_pressure_of_a_thin_gas()
    {
        foreach (string name in SamplePoints.Models.Split(';'))
        {
            FluidModel model = Fluid.Load(name);
            (double temperature, _) = SamplePoints.Of(name, 1).First();
            temperature *= 1.3;
            FluidState thin = model.StateAt(T, temperature, D, 1e-3, Phase.Gas);
            double b = thin[Property.SecondVirialCoefficient];
            double c = thin[Property.ThirdVirialCoefficient];
            double d = thin[Property.FourthVirialCoefficient];
            double e = thin[Property.FifthVirialCoefficient];

            // The remainder of the series, divided by the power of the first missing term, changes little when the density halves.
            double coarse = Remainder(200);
            double fine = Remainder(100);
            Assert.AreEqual(coarse, fine, 0.1 * Math.Abs(coarse) + 1e-3 * Math.Abs(e) / 100, name);

            double Remainder(double density)
            {
                FluidState state = model.StateAt(T, temperature, D, density, Phase.Gas);
                double gasConstant = state[Property.IdealGasMolarIsobaricHeatCapacity]
                    - state[Property.IdealGasMolarIsochoricHeatCapacity];
                double residual = state[Property.ResidualPressure] / (density * gasConstant * temperature);
                return (residual - density * (b + density * (c + density * (d + density * e)))) / Math.Pow(density, 5);
            }
        }
    }

    [TestMethod]
    public void Second_temperature_derivatives_are_the_curvature_of_the_coefficients()
    {
        foreach (string name in Fluid.Names)
        {
            EquationOfState equation = Fluid.LoadPure(name).Equations.Equation;
            foreach (double reducedTemperature in s_reducedTemperatures)
            {
                double temperature = reducedTemperature * equation.ReducingTemperature;
                VirialCoefficients virial = equation.VirialCoefficientsAt(temperature);

                Close.AssertAreClose(Curvature(at => at.Second), virial.SecondPerTemperatureSquared, 1e-6, name);
                Close.AssertAreClose(Curvature(at => at.Third), virial.ThirdPerTemperatureSquared, 1e-6, name);

                double Curvature(Func<VirialCoefficients, double> coefficient)
                {
                    double step = 1e-3 * temperature;
                    double At(int steps) => coefficient(equation.VirialCoefficientsAt(temperature + steps * step));
                    return (-At(2) + 16 * At(1) - 30 * At(0) + 16 * At(-1) - At(-2)) / (12 * step * step);
                }
            }
        }
    }

    /// <summary>The series is w² = w0²·(1 + b·rho + c·rho² + ...), where w0 is the speed of sound in the ideal gas.</summary>
    [TestMethod]
    public void Acoustic_coefficients_expand_the_speed_of_sound()
    {
        foreach (string name in Fluid.Names)
        {
            EquationOfState equation = Fluid.LoadPure(name).Equations.Equation;
            foreach (double reducedTemperature in s_reducedTemperatures)
            {
                double temperature = reducedTemperature * equation.ReducingTemperature;
                AssertExpansion(
                    density => equation.At(temperature, density), equation.ReducingDensity, $"{name} at {temperature} K");
            }
        }
    }

    /// <summary>
    /// The published equation for carbon dioxide with water is left out: it has a term without the density, so that not even the first
    /// term of the series is that of the ideal gas.
    /// </summary>
    [TestMethod]
    [DataRow("Methane[0.7]&Ethane[0.2]&Nitrogen[0.1]", 250)]
    [DataRow("Ammonia[0.5]&Water[0.5]", 500)]
    [DataRow("GERG2008::Methane[0.9]&Hydrogen[0.1]", 200)]
    [DataRow("PR::Propane", 330)]
    [DataRow("SRK::Methane[0.5]&n-Butane[0.5]", 300)]
    public void Acoustic_coefficients_of_mixtures_and_cubic_equations(string name, double temperature)
    {
        FluidModel model = Fluid.Load(name);
        double unit = Fluid.Load(name.Split("::")[^1]).Constant(Property.ReducingMolarDensity);
        AssertExpansion(density => model.StateAt(T, temperature, D, density, Phase.Gas), unit, name);
    }

    /// <summary>In a mixture of two components, B = x1²·B11 + 2·x1·x2·B12 + x2²·B22.</summary>
    [TestMethod]
    [DataRow("CarbonDioxide", "Water", 500)]
    [DataRow("Methane", "Nitrogen", 200)]
    [DataRow("Ammonia", "Water", 450)]
    [DataRow("SRK::Methane", "n-Butane", 350)]
    [DataRow("GERG2008::Methane", "Hydrogen", 250)]
    public void The_cross_coefficient_completes_the_second_one(string first, string second, double temperature)
    {
        // The model for ammonia with water has other equations for the pure fluids than those that are loaded for them alone.
        var model = (MixtureModel)Fluid.Load($"{first}[0.5]&{second}[0.5]");
        double Second(double fraction) => At(fraction)[Property.SecondVirialCoefficient];
        FluidState At(double fraction) => model.WithComposition(new Composition(fraction, 1 - fraction))
            .StateAt(T, temperature, D, 1, Phase.Gas);

        foreach (double x in new[] { 1e-3, 0.2, 0.5, 0.9 })
        {
            double cross = At(x)[Property.CrossSecondVirialCoefficient];

            Close.AssertAreClose(
                Second(x), x * x * Second(1) + (1 - x) * (1 - x) * Second(0) + 2 * x * (1 - x) * cross, 1e-12, $"{first} {x}");
        }
    }

    /// <summary>
    /// The mixing rule of the cubic equations is quadratic for a and linear for b, so B12 does not depend on the composition there.
    /// </summary>
    [TestMethod]
    public void The_cross_coefficient_of_a_cubic_equation_is_the_same_for_every_composition()
    {
        double At(double fraction) => CoolProp.PropsSI(
            "B12virial", "T", 350, "Dmolar", 1, FormattableString.Invariant($"PR::Methane[{fraction}]&n-Butane[{1 - fraction}]"));

        Close.AssertAreClose(At(0.5), At(0.1), 1e-10);
        Close.AssertAreClose(At(0.5), At(0.95), 1e-10);
    }

    [TestMethod]
    [DataRow("Water")]
    [DataRow("Methane[1]&Ethane[0]")]
    [DataRow("Methane[0.7]&Ethane[0.2]&Nitrogen[0.1]")]
    [DataRow("SRK::Propane")]
    public void Only_two_components_have_a_cross_coefficient(string name)
    {
        FluidState state = Fluid.Load(name).StateAt(T, 400, D, 1, Phase.Gas);

        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.CrossSecondVirialCoefficient]);
    }

    /// <summary>The coefficient is a small difference of large numbers. For less than 1e-8 mol/mol of a component it is refused.</summary>
    [TestMethod]
    public void The_cross_coefficient_with_a_trace_is_accurate_or_refused()
    {
        var model = (MixtureModel)Fluid.Load("CarbonDioxide[0.5]&Water[0.5]");
        double At(double fraction) => model.WithComposition(new Composition(fraction, 1 - fraction))
            .StateAt(T, 500, D, 1, Phase.Gas)[Property.CrossSecondVirialCoefficient];

        Close.AssertAreClose(At(1e-7), At(1.1e-8), 1e-6);
        Assert.ThrowsException<PropertyNotAvailableException>(() => At(0.9e-8));
        Assert.ThrowsException<PropertyNotAvailableException>(() => At(1 - 1e-12));
    }

    /// <summary>A component that is present with a fraction of 0 does not count.</summary>
    [TestMethod]
    public void An_absent_third_component_changes_nothing()
    {
        double Cross(string name) => CoolProp.PropsSI("B12virial", "T", 300, "P", 1e5, name);

        Assert.AreEqual(Cross("Methane[0.6]&Nitrogen[0.4]"), Cross("Methane[0.6]&Ethane[0]&Nitrogen[0.4]"), 1e-15);
    }

    private static void AssertExpansion(Func<double, FluidState> stateAt, double unit, string what) => AssertExpansion(
        density => stateAt(density)[Property.SpeedOfSound],
        stateAt(1)[Property.IdealGasSpeedOfSound],
        stateAt(1)[Property.SecondAcousticVirialCoefficient],
        stateAt(1)[Property.ThirdAcousticVirialCoefficient],
        unit,
        what);

    private static void AssertExpansion(Func<double, HomogeneousState> stateAt, double unit, string what) => AssertExpansion(
        density => stateAt(density).SpeedOfSound,
        stateAt(1)[Property.IdealGasSpeedOfSound],
        stateAt(1)[Property.SecondAcousticVirialCoefficient],
        stateAt(1)[Property.ThirdAcousticVirialCoefficient],
        unit,
        what);

    private static void AssertExpansion(
        Func<double, double> speedAt, double idealSpeed, double second, double third, double unit, string what)
    {
        double FirstQuotient(double delta) => (Square(speedAt(delta * unit) / idealSpeed) - 1) / (delta * unit);

        // Cold vapours of associating fluids need such small steps, because the next terms of their series are large.
        Close.AssertAreClose(Limit(FirstQuotient, 1e-5), second, 1e-6, $"second coefficient of {what}");
        // The second term is the rounding error of the differences.
        Assert.AreEqual(
            Limit(delta => (FirstQuotient(delta) - second) / (delta * unit), 3e-4), third,
            1e-4 * Math.Abs(third) + 5e-6 / (unit * unit), $"third coefficient of {what}");
    }

    private static double Square(double value) => value * value;

    /// <summary>Extrapolates a function to 0. The errors of the first three orders cancel.</summary>
    private static double Limit(Func<double, double> function, double step)
    {
        (double a, double b, double c, double d) = (function(step), function(step / 2), function(step / 4), function(step / 8));
        (double ab, double bc, double cd) = (2 * b - a, 2 * c - b, 2 * d - c);
        (double abc, double bcd) = ((4 * bc - ab) / 3, (4 * cd - bc) / 3);
        return (8 * bcd - abc) / 7;
    }
}
