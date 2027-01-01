using CoolPropSharp.Data;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.AmmoniaWater;
using CoolPropSharp.Mixtures.Gerg;
using CoolPropSharp.Mixtures.Interactions;
using CoolPropSharp.Mixtures.MultiFluid;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>
/// Checks every derivative in <see cref="ResidualByAmounts"/> and <see cref="PartialProperties"/> by finite differences: a
/// little of one component is added, and the equation is evaluated again.
/// </summary>
[TestClass]
public sealed class PartialPropertiesTests
{
    /// <summary>Small enough for the error of the formula, large enough for rounding.</summary>
    private const double Step = 2e-5;

    /// <summary>
    /// A name, temperature in K and density in mol/m³: a gas, a liquid and a state between them for each kind of equation.
    /// </summary>
    public static IEnumerable<object[]> States =>
    [
        ["multi-fluid", 300.0, 900.0],
        ["multi-fluid", 180.0, 19_000.0],
        ["multi-fluid", 260.0, 8_000.0],
        ["GERG-2008", 320.0, 1_500.0],
        ["GERG-2008", 200.0, 18_500.0],
        ["refrigerants", 330.0, 700.0],
        ["refrigerants", 260.0, 12_500.0],
        ["ammonia and water", 450.0, 800.0],
        ["ammonia and water", 300.0, 52_000.0],
        ["ammonia and water", 550.0, 20_000.0],
        ["water and ammonia", 550.0, 20_000.0],
        ["ammonia, water and argon", 450.0, 1_500.0],
        ["ammonia, water and argon", 400.0, 42_000.0],
        ["van der Waals", 300.0, 4_000.0],
        ["van der Waals", 250.0, 4_000.0],
    ];

    [TestMethod]
    [DynamicData(nameof(States))]
    public void The_first_derivatives_by_amounts_are_right(string kind, double temperature, double density)
    {
        var test = new Subject(kind, temperature, density);
        ResidualByAmounts residual = test.ResidualWith(CompositionOrder.First);

        for (int i = 0; i < test.Count; i++)
        {
            double expected = Difference(
                shift => test.WithMoreOf(i, shift, (total, state) => total * state.Alpha.Value));
            AssertClose(expected, residual.First(i), 1e-8);
        }
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void The_second_derivatives_by_amounts_are_right(string kind, double temperature, double density)
    {
        var test = new Subject(kind, temperature, density);
        ResidualByAmounts residual = test.ResidualWith(CompositionOrder.Second);

        for (int i = 0; i < test.Count; i++)
        {
            for (int j = 0; j < test.Count; j++)
            {
                double expected = Difference(shift => test.WithMoreOf(j, shift, (_, state) => state.First(i)));
                AssertClose(expected, residual.Second(i, j), 1e-7);
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void The_third_derivatives_by_amounts_are_right(string kind, double temperature, double density)
    {
        var test = new Subject(kind, temperature, density);
        double[,,] third = test.ResidualWith(CompositionOrder.Third).Third();

        for (int i = 0; i < test.Count; i++)
        {
            for (int j = 0; j < test.Count; j++)
            {
                for (int k = 0; k < test.Count; k++)
                {
                    // For another total amount, the second derivative of F is that for 1 mol divided by this amount.
                    double expected = Difference(shift => test.WithMoreOf(
                        k, shift, (total, state) => state.Second(i, j) / total));
                    AssertClose(expected, third[i, j, k], 1e-6);
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void Derivatives_with_respect_to_temperature_and_density_are_right(
        string kind, double temperature, double density)
    {
        var test = new Subject(kind, temperature, density);
        PartialProperties state = test.StateAt(temperature, density);
        double AlongTemperature(Func<PartialProperties, double> value) =>
            Difference(shift => value(test.StateAt(temperature * (1 + shift), density))) / temperature;
        double AlongDensity(Func<PartialProperties, double> value) =>
            Difference(shift => value(test.StateAt(temperature, density * (1 + shift)))) / density;

        AssertRelative(AlongTemperature(s => s.Pressure), state.PressurePerTemperature);
        AssertRelative(AlongDensity(s => s.Pressure), state.PressurePerDensity);
        for (int i = 0; i < test.Count; i++)
        {
            AssertRelative(AlongTemperature(s => s.LogFugacity(i)), state.LogFugacityPerTemperature(i));
            AssertRelative(AlongDensity(s => s.LogFugacity(i)), state.LogFugacityPerDensity(i));
        }
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void Derivatives_at_constant_pressure_are_right(string kind, double temperature, double density)
    {
        var test = new Subject(kind, temperature, density);
        PartialProperties state = test.StateAt(temperature, density, CompositionOrder.Second);
        double[,] perAmount = state.LogCoefficientPerAmount();
        for (int i = 0; i < test.Count; i++)
        {
            double PerRelative(Func<double, (double Temperature, double Pressure)> change) => Difference(shift =>
            {
                (double t, double p) = change(shift);
                return test.StateNear(t, p, density).LogCoefficient(i);
            });

            AssertRelative(
                PerRelative(shift => (temperature * (1 + shift), state.Pressure)),
                temperature * state.LogCoefficientPerTemperature(i));
            AssertRelative(
                PerRelative(shift => (temperature, state.Pressure * (1 + shift))),
                state.Pressure * state.LogFugacityPerPressure(i) - 1);
            for (int j = 0; j < test.Count; j++)
            {
                double expected = Difference(shift => test.After(j, shift)
                    .StateNear(temperature, state.Pressure, density).LogCoefficient(i));
                AssertRelative(expected, perAmount[i, j]);
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void The_second_order_can_be_added_later(string kind, double temperature, double density)
    {
        var test = new Subject(kind, temperature, density);
        double[,] expected = test.StateAt(temperature, density, CompositionOrder.Second).LogCoefficientPerAmount();

        double[,] added = test.StateAt(temperature, density).WithSecondOrder().LogCoefficientPerAmount();

        CollectionAssert.AreEqual(expected, added);
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void The_matrix_of_stability_and_its_derivatives_are_right(string kind, double temperature, double density)
    {
        var test = new Subject(kind, temperature, density);
        PartialProperties state = test.StateAt(temperature, density, CompositionOrder.Third);
        double[,] matrix = state.LogFugacityPerAmount();
        double[,,] third = state.ThirdDerivatives();

        for (int i = 0; i < test.Count; i++)
        {
            for (int j = 0; j < test.Count; j++)
            {
                double slope = Difference(shift => test.After(j, shift)
                    .StateAt(temperature, density * (1 + shift)).LogFugacity(i));
                AssertClose(slope, matrix[i, j], 1e-7);
                for (int k = 0; k < test.Count; k++)
                {
                    double curvature = Difference(shift => test.After(k, shift)
                        .StateAt(temperature, density * (1 + shift), CompositionOrder.Second)
                        .LogFugacityPerAmount()[i, j] / (1 + shift));
                    AssertClose(curvature, third[i, j, k], 1e-6);
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void The_partial_properties_obey_the_laws_of_thermodynamics(string kind, double temperature, double density)
    {
        var test = new Subject(kind, temperature, density);
        PartialProperties state = test.StateAt(temperature, density, CompositionOrder.Second);
        double rt = test.Mixture.Equation.GasConstant * temperature;

        // Euler: volumes and Gibbs energies are sums over the components.
        AssertRelative(1 / density, test.Average(state.PartialVolume));
        double gibbs = test.Mixture.Equation.At(temperature, density)[Property.MolarGibbsEnergy];
        Assert.AreEqual(gibbs / rt, test.Average(state.ChemicalPotential) / rt, 1e-12 * (1 + Math.Abs(gibbs / rt)));

        // Gibbs and Duhem: at constant temperature and pressure the coefficients cannot change independently.
        double[,] perAmount = state.LogCoefficientPerAmount();
        for (int j = 0; j < test.Count; j++)
        {
            Assert.AreEqual(0, test.Average(i => perAmount[i, j]), 1e-9 * (1 + Math.Abs(perAmount[j, j])));
        }
    }

    private static double Difference(Func<double, double> function) =>
        (8 * (function(Step) - function(-Step)) - (function(2 * Step) - function(-2 * Step))) / (12 * Step);

    private static void AssertClose(double expected, double actual, double tolerance) =>
        Assert.AreEqual(expected, actual, tolerance * (10 + Math.Abs(expected)));

    private static void AssertRelative(double expected, double actual) =>
        Assert.AreEqual(expected, actual, 1e-7 * Math.Abs(expected) + 1e-10);

    /// <summary>One equation at one state, and what becomes of it when an amount changes at constant volume.</summary>
    private sealed class Subject
    {
        private readonly IMixtureEquation _equation;
        private readonly double _temperature;
        private readonly double _density;

        public Subject(string kind, double temperature, double density)
            : this(EquationOf(kind), CompositionOf(kind), temperature, density)
        {
        }

        private Subject(IMixtureEquation equation, Composition composition, double temperature, double density)
        {
            _equation = equation;
            _temperature = temperature;
            _density = density;
            Mixture = equation.At(composition);
        }

        public IMixtureAtComposition Mixture { get; }

        public int Count => Mixture.Composition.Count;

        public double Average(Func<int, double> value) => Mixture.Composition.Average(value);

        public ResidualByAmounts ResidualWith(CompositionOrder order) => new(Mixture, _temperature, _density, order);

        public PartialProperties StateAt(
            double temperature, double density, CompositionOrder order = CompositionOrder.First) =>
            new(Mixture, temperature, density, order);

        public PartialProperties StateNear(double temperature, double pressure, double guess) =>
            StateAt(temperature, DensityAt(temperature, pressure, guess));

        /// <summary>The mixture after some of a component was added to 1 mol of it.</summary>
        public Subject After(int component, double added)
        {
            double[] amounts = [.. Mixture.Composition];
            amounts[component] += added;
            return new Subject(_equation, Composition.FromAmounts(amounts), _temperature, _density);
        }

        /// <summary>A value of the mixture after some of a component was added at constant volume.</summary>
        /// <param name="component">Index of the component.</param>
        /// <param name="added">In mol.</param>
        /// <param name="value">Takes the new total amount and the new state.</param>
        public double WithMoreOf(int component, double added, Func<double, ResidualByAmounts, double> value)
        {
            double total = 1 + added;
            return value(total, new ResidualByAmounts(
                After(component, added).Mixture, _temperature, _density * total, CompositionOrder.Second));
        }

        /// <summary>Newton's method, which also works between the branches, where a mixture is unstable.</summary>
        private double DensityAt(double temperature, double pressure, double guess)
        {
            double density = guess;
            for (int i = 0; i < 20; i++)
            {
                var p = Mixture.Equation.PressureAt(temperature, density);
                density -= (p.Pressure - pressure) / p.First;
            }

            return density;
        }

        private static Composition CompositionOf(string kind) => kind switch
        {
            "van der Waals" => new Composition(0.5, 0.3, 0.2),
            "ammonia and water" => new Composition(0.3, 0.7),
            "water and ammonia" => new Composition(0.7, 0.3),
            "ammonia, water and argon" => new Composition(0.35, 0.6, 0.05),
            _ => new Composition(0.55, 0.15, 0.3),
        };

        private static IMixtureEquation EquationOf(string kind) => kind switch
        {
            "multi-fluid" => MultiFluid("Methane", "Nitrogen", "Ethane"),
            "refrigerants" => MultiFluid("R32", "R134a", "R125"),
            "GERG-2008" => Gerg("methane", "carbondioxide", "propane"),
            "ammonia and water" => AmmoniaAndWater(indexOfAmmonia: 0),
            "water and ammonia" => AmmoniaAndWater(indexOfAmmonia: 1),
            "ammonia, water and argon" => MultiFluid("Ammonia", "Water", "Argon"),
            _ => new VanDerWaalsMixture(),
        };

        private static AmmoniaWaterEquation AmmoniaAndWater(int indexOfAmmonia) =>
            new(AmmoniaWaterParameters.Published, indexOfAmmonia, MixtureOptions.Default);

        private static MultiFluidEquation MultiFluid(params string[] names)
        {
            FluidData[] fluids = [.. names.Select(FluidLibrary.Shipped.Find)];
            return new MultiFluidEquation(
                [.. fluids.Select(MultiFluidComponent.Create)],
                InteractionLibrary.Shipped.MatrixOf([.. fluids], estimate: null),
                MixtureOptions.Default);
        }

        private static MultiFluidEquation Gerg(params string[] names)
        {
            GergTables tables = GergTables.Of(GergEdition.Gerg2008);
            return new MultiFluidEquation(
                [.. names.Select(tables.Find).Select(MultiFluidComponent.Create)],
                tables.MatrixOf([.. names]),
                MixtureOptions.Default);
        }
    }
}
