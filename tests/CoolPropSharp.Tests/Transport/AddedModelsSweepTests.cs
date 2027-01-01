using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Transport;

/// <summary>
/// Follows viscosity and conductivity of every fluid with an added model along lines through the vapour, the liquid and the
/// supercritical fluid: they are positive and have no jump, and only the states that are listed here are refused.
/// </summary>
[TestClass]
public class AddedModelsSweepTests
{
    private const double HighestPressure = 1e8;

    /// <summary>
    /// A jump is a difference of the logarithm from one point to the next that is not like the one before. The curves are so steep
    /// in very cold liquids that this is up to 0.02 without a jump.
    /// </summary>
    private const double SmallestJump = 0.025;

    private static readonly double[] s_supercriticalTemperatures = [1.03, 1.1, 1.25, 1.5, 2.5];

    /// <summary>Their viscosity is refused where the reference fluid would be solid.</summary>
    private static readonly string[] s_refusedInColdLiquid =
    [
        "VinylChloride", "R143a", "R1243zf", "R245ca", "R1224YDZ", "R1336mzz(Z)", "R13I1", "n-Perfluorobutane",
        "n-Perfluoropentane", "n-Perfluorohexane", "MethylOleate", "1-Butene", "Isohexane", "Isopentane", "Propylene",
        "3-Methylpentane", "23Dimethylbutane", "Diethanolamine",
    ];

    /// <summary>Their coefficients hold for liquids only.</summary>
    private static readonly string[] s_refusedInDenseVapour = ["MM", "D5"];

    /// <summary>All fluids with their properties.</summary>
    public static IEnumerable<object[]> Cases =>
        from fluid in AddedModelsList.Fluids
        from property in new[] { Property.Viscosity, Property.ThermalConductivity }
        where IsAdded(fluid, property)
        select new object[] { fluid, property };

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void An_added_model_is_positive_and_has_no_jump(string name, Property property)
    {
        PureFluidModel fluid = Fluid.LoadPure(name, AddedModelsList.Newer);
        double critical = fluid.Constant(Property.CriticalTemperature);
        double coldest = fluid.Constant(Property.TriplePointTemperature) / critical * 1.001;

        foreach (double temperature in Steps(coldest, 0.98, 6))
        {
            Follow(property, Vapour(fluid, temperature * critical));
            Follow(property, Liquid(fluid, temperature * critical));
        }

        foreach (double temperature in s_supercriticalTemperatures)
        {
            Follow(property, Supercritical(fluid, temperature * critical));
        }

        foreach (double quality in new[] { 0, 1 })
        {
            Follow(property, Steps(coldest, 0.985, 200).Select(temperature => fluid.StateAt(
                Property.Temperature, temperature * critical, Property.MolarQuality, quality)));
        }
    }

    private static bool IsAdded(string fluid, Property property)
    {
        string member = property == Property.Viscosity ? "viscosity" : "conductivity";
        return AddedModelsList.Files.SelectMany(AddedModelsList.Entries)
            .Any(entry => entry.Name == fluid && entry.Value.TryGetProperty(member, out _));
    }

    private static IEnumerable<PureFluidState> Vapour(PureFluidModel fluid, double temperature)
    {
        double saturated = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 1).MolarDensity;
        return Isotherm(fluid, temperature, saturated * 1e-4, saturated * 0.9999, 100);
    }

    private static IEnumerable<PureFluidState> Liquid(PureFluidModel fluid, double temperature)
    {
        double saturated = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0).MolarDensity;
        return HighestDensity(fluid, temperature) is { } densest && densest > saturated * 1.001
            ? Isotherm(fluid, temperature, saturated * 1.0001, densest, 40)
            : [];
    }

    private static IEnumerable<PureFluidState> Supercritical(PureFluidModel fluid, double temperature) =>
        temperature <= fluid.Constant(Property.MaximumTemperature)
        && HighestDensity(fluid, temperature) is { } densest
            ? Isotherm(fluid, temperature, densest * 1e-4, densest, 200)
            : [];

    /// <summary>In mol/m³, or null when the fluid is solid at the highest pressure.</summary>
    private static double? HighestDensity(PureFluidModel fluid, double temperature)
    {
        double pressure = Math.Min(fluid.Constant(Property.MaximumPressure), HighestPressure);
        try
        {
            return fluid.StateAt(Property.Temperature, temperature, Property.Pressure, pressure).MolarDensity;
        }
        catch (OutOfRangeException)
        {
            return null;
        }
    }

    private static IEnumerable<PureFluidState> Isotherm(
        PureFluidModel fluid, double temperature, double lowest, double highest, int count) =>
        Steps(lowest, highest, count).Select(
            density => fluid.StateAt(Property.Temperature, temperature, Property.MolarDensity, density));

    private static IEnumerable<double> Steps(double first, double last, int count) =>
        Enumerable.Range(0, count).Select(i => first + (last - first) * i / (count - 1));

    private static void Follow(Property property, IEnumerable<PureFluidState> line)
    {
        double previous = double.NaN;
        double previousStep = double.NaN;
        foreach (PureFluidState state in line)
        {
            double value = ValueOrNaN(state, property);
            double step = Math.Log(value) - previous;
            Assert.IsFalse(Math.Abs(step - previousStep) > SmallestJump, $"There is a jump at {Describe(state)}.");
            (previous, previousStep) = (Math.Log(value), step);
        }
    }

    /// <summary>Returns the value, or NaN for a state that is refused for a known reason.</summary>
    private static double ValueOrNaN(PureFluidState state, Property property)
    {
        try
        {
            double value = state[property];
            Assert.IsTrue(double.IsFinite(value) && value > 0, $"{value} at {Describe(state)}");
            return value;
        }
        catch (OutOfRangeException refusal)
        {
            Assert.IsTrue(IsExpected(state), $"{Describe(state)}: {refusal.Message}");
            return double.NaN;
        }
    }

    private static bool IsExpected(PureFluidState state)
    {
        double temperature = state.Temperature / state.Model.Constant(Property.CriticalTemperature);
        double density = state.MolarDensity / state.Model.Constant(Property.CriticalMolarDensity);
        return (s_refusedInColdLiquid.Contains(state.Model.Name) && temperature < 0.66 && density > 2.9)
            || (s_refusedInDenseVapour.Contains(state.Model.Name) && density is >= 0.1 and < 1);
    }

    private static string Describe(PureFluidState state) =>
        InvariantText.Of($"{state.Temperature} K and {state.MolarDensity} mol/m³");
}
