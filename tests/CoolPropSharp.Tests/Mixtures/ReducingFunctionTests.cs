using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.MultiFluid;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>Checks the mixing rule for reducing temperature and volume, and all its derivatives.</summary>
[TestClass]
public sealed class ReducingFunctionTests
{
    /// <summary>Four components with strongly different constants. The numbers are invented.</summary>
    private static readonly ReducingFunction s_function = new(
        [190, 126, 647, 33],
        [
            ReducingFunction.Pair.Create(0, 1, beta: 0.98, gamma: 1.10, mean: 155),
            ReducingFunction.Pair.Create(0, 2, beta: 1.30, gamma: 0.70, mean: 350),
            ReducingFunction.Pair.Create(0, 3, beta: 0.75, gamma: 1.40, mean: 80),
            ReducingFunction.Pair.Create(1, 2, beta: 1.05, gamma: 0.95, mean: 285),
            ReducingFunction.Pair.Create(1, 3, beta: 0.97, gamma: 0.95, mean: 65),
            ReducingFunction.Pair.Create(2, 3, beta: 2.10, gamma: 1.20, mean: 146),
        ]);

    [TestMethod]
    public void A_pure_component_has_its_own_reducing_value()
    {
        Assert.AreEqual(647, s_function.ValueAt([0, 0, 1, 0]));
    }

    [TestMethod]
    public void The_first_derivatives_match_finite_differences()
    {
        double[] x = [0.4, 0.3, 0.1, 0.2];
        double[] analytic = s_function.At(x, CompositionOrder.First).First;

        for (int i = 0; i < x.Length; i++)
        {
            AssertClose(Difference(y => s_function.ValueAt(y), x, i), analytic[i]);
        }
    }

    [TestMethod]
    public void The_second_derivatives_match_finite_differences()
    {
        double[] x = [0.4, 0.3, 0.1, 0.2];
        double[,] analytic = s_function.At(x, CompositionOrder.Second).Second;

        for (int i = 0; i < x.Length; i++)
        {
            for (int j = 0; j < x.Length; j++)
            {
                AssertClose(
                    Difference(y => s_function.At(y, CompositionOrder.First).First[i], x, j), analytic[i, j]);
            }
        }
    }

    [TestMethod]
    public void The_third_derivatives_match_finite_differences()
    {
        double[] x = [0.4, 0.3, 0.1, 0.2];
        double[,,] analytic = s_function.At(x, CompositionOrder.Third).Third;

        for (int i = 0; i < x.Length; i++)
        {
            for (int j = 0; j < x.Length; j++)
            {
                for (int k = 0; k < x.Length; k++)
                {
                    AssertClose(
                        Difference(y => s_function.At(y, CompositionOrder.Second).Second[i, j], x, k),
                        analytic[i, j, k]);
                }
            }
        }
    }

    [TestMethod]
    public void The_value_and_the_first_derivatives_also_exist_when_two_components_are_absent()
    {
        double[] x = [0.6, 0, 0, 0.4];

        CompositionFunction result = s_function.At(x, CompositionOrder.First);

        // The derivative by an absent component is that of the pairs which it forms with the present ones.
        double[] slightlyMore = [0.6, 1e-9, 0, 0.4];
        Assert.AreEqual((s_function.ValueAt(slightlyMore) - result.Value) / 1e-9, result.First[1], 1e-3);
        Assert.ThrowsException<ArgumentException>(() => s_function.At(x, CompositionOrder.Second));
    }

    [TestMethod]
    public void One_absent_component_is_no_problem_for_derivatives_of_any_order()
    {
        CompositionFunction result = s_function.At([0.5, 0, 0.2, 0.3], CompositionOrder.Third);

        Assert.IsTrue(result.Second.Cast<double>().All(double.IsFinite));
        Assert.IsTrue(result.Third.Cast<double>().All(double.IsFinite));
    }

    [TestMethod]
    public void The_order_of_the_components_does_not_matter_when_beta_is_inverted()
    {
        var forward = new ReducingFunction([190, 305], [ReducingFunction.Pair.Create(0, 1, 0.9, 1.1, 240)]);
        var backward = new ReducingFunction([305, 190], [ReducingFunction.Pair.Create(0, 1, 1 / 0.9, 1.1, 240)]);

        Assert.AreEqual(forward.ValueAt([0.3, 0.7]), backward.ValueAt([0.7, 0.3]), 1e-12);
    }

    [TestMethod]
    [DataRow("Nitrogen", "Hydrogen", 66.23181815769448, 15392.7274712432)]
    [DataRow("CarbonDioxide", "Hydrogen", 140.25588531078265, 14288.2215103646)]
    [DataRow("Methane", "Ethane", 267.4222528651816, 7755.586334909291)]
    public void The_reducing_state_of_a_mixture_is_that_of_the_original(
        string first, string second, double temperature, double density)
    {
        // Recorded from the CoolProp 8.1.0 DLL. For the pairs with hydrogen, the data file has two sets of parameters. These
        // values belong to the last one.
        MultiFluidModel mixture = MultiFluidModel.Create([first, second], new Composition(0.35, 0.65));

        Assert.AreEqual(temperature, mixture.Constant(Property.ReducingTemperature), 1e-13 * temperature);
        Assert.AreEqual(density, mixture.Constant(Property.ReducingMolarDensity), 1e-13 * density);
    }

    /// <summary>A derivative from the values on both sides, for one mole fraction while the others stay as they are.</summary>
    private static double Difference(Func<double[], double> function, double[] x, int index)
    {
        const double Step = 1e-5;
        double At(double shift)
        {
            double[] shifted = [.. x];
            shifted[index] += shift;
            return function(shifted);
        }

        return (8 * (At(Step) - At(-Step)) - (At(2 * Step) - At(-2 * Step))) / (12 * Step);
    }

    private static void AssertClose(double expected, double actual) =>
        Assert.AreEqual(expected, actual, 1e-7 * (1 + Math.Abs(expected)));
}
