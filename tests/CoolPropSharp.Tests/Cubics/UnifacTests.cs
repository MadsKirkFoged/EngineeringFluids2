using CoolPropSharp.Cubics;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Cubics;

/// <summary>The group contributions and the equation VTPR that is built on them.</summary>
[TestClass]
public sealed class UnifacTests
{
    [TestMethod]
    public void Activity_coefficients_of_acetone_with_pentane_at_307_K()
    {
        // The expected numbers and their tolerances are those of a test in the source of CoolProp 8.1.0. See UnifacExample.
        double[] logarithms = LogOfActivityCoefficients(UnifacExample.Published, [0.047, 0.953], 307);

        Assert.AreEqual(1.66, logarithms[0], 1e-2);
        Assert.AreEqual(5.68e-3, logarithms[1], 1e-3);
    }

    [TestMethod]
    public void Activity_coefficients_fulfil_the_equation_of_Gibbs_and_Duhem()
    {
        const double Step = 1e-4;
        const double X = 0.35;
        double[] above = LogOfActivityCoefficients(UnifacExample.Library, [X + Step, 1 - X - Step], 320);
        double[] below = LogOfActivityCoefficients(UnifacExample.Library, [X - Step, 1 - X + Step], 320);

        double sum = X * (above[0] - below[0]) + (1 - X) * (above[1] - below[1]);

        Assert.AreEqual(0, sum / (2 * Step), 1e-7);
        Assert.IsTrue(Math.Abs(above[0] - below[0]) > Step / 10, "Each of them does change.");
    }

    [TestMethod]
    [DataRow(8500, -18248335.069391478)]
    [DataRow(20, 50140.158256663664)]
    public void Pressures_of_the_original_for_VTPR(double density, double pressure)
    {
        // Calculated with the DLL of CoolProp 8.1.0 at 307 K with the library of UnifacExample.
        CubicModel model = UnifacExample.AcetoneWithPentane(0.3);

        Close.AssertAreClose(pressure, model.AtComposition.Equation.PressureAt(307, density).Pressure, 1e-13);
    }

    [TestMethod]
    [DataRow(0.3, 105967.04473819163, 9368.963006536917, 43.18383550698029, 0.25137549580037283)]
    [DataRow(0.5, 102820.90597692094, 9932.184504507932, 41.83702952179573, 0.2975454195184148)]
    public void Liquid_and_vapour_of_the_original_are_in_equilibrium_for_VTPR(
        double acetoneInLiquid, double pressure, double liquidDensity, double vapourDensity, double acetoneInVapour)
    {
        // Bubble points at 307 K from the DLL of CoolProp 8.1.0. Its iteration leaves an error of up to 9e-8.
        double[] liquid = LogOfFugacities(acetoneInLiquid, liquidDensity);
        double[] vapour = LogOfFugacities(acetoneInVapour, vapourDensity);

        Assert.AreEqual(vapour[0], liquid[0], 2e-7);
        Assert.AreEqual(vapour[1], liquid[1], 2e-7);
        CubicModel gas = UnifacExample.AcetoneWithPentane(acetoneInVapour);
        Close.AssertAreClose(pressure, gas.AtComposition.Equation.PressureAt(307, vapourDensity).Pressure, 1e-10);
    }

    [TestMethod]
    public void A_pure_fluid_has_the_vapour_pressure_of_Peng_and_Robinson()
    {
        UnifacComponent acetone = UnifacExample.Library.Find("Acetone");
        CubicModel vtpr = CubicModel.CreateVtpr(UnifacExample.Library, [acetone], new Composition(1));
        CubicModel pr = CubicModel.Create(CubicEquation.PengRobinson, acetone.Fluid);

        double expected = pr.StateAt(Property.Temperature, 307, Property.MolarQuality, 0).Pressure;

        Close.AssertAreClose(expected, vtpr.StateAt(Property.Temperature, 307, Property.MolarQuality, 0).Pressure, 1e-14);
    }

    [TestMethod]
    public void VTPR_has_no_binary_interaction_parameters()
    {
        CubicModel model = UnifacExample.AcetoneWithPentane(0.3);

        Assert.ThrowsException<PropertyNotAvailableException>(() => model.InteractionBetween(0, 1));
        Assert.ThrowsException<PropertyNotAvailableException>(() => model.WithInteraction(0, 1, 0.1));
    }

    [TestMethod]
    public void Missing_parameters_are_reported()
    {
        UnifacLibrary withoutPair = UnifacLibrary.Parse(UnifacExample.Groups, "[]", UnifacExample.Components);

        Assert.ThrowsException<UnknownFluidException>(() => withoutPair.Find("Water"));
        Assert.ThrowsException<InvalidFluidDataException>(() => CubicModel.CreateVtpr(
            withoutPair, [withoutPair.Find("Acetone"), withoutPair.Find("n-Pentane")], new Composition(0.5, 0.5)));
        Assert.ThrowsException<InvalidFluidDataException>(
            () => UnifacLibrary.Parse("[]", UnifacExample.Interactions, UnifacExample.Components));
    }

    /// <remarks>None of these was reported before. Most gave a wrong pressure, others no result without telling why.</remarks>
    [TestMethod]
    [DataRow("\"sgi\": 2, \"mgi\": 1", "\"sgi\": 1, \"mgi\": 1", "subgroup 1 is given twice")]
    [DataRow("\"mgi\": 9", "\"mgi\": 9.5", "\"mgi\" must be a whole number, but is 9.5")]
    [DataRow("\"Q_k\": 0.848", "\"Q_k\": -0.848", "\"Q_k\" cannot be")]
    public void Mistakes_in_the_groups_are_reported(string right, string wrong, string partOfMessage) => AssertIsRefused(
        UnifacExample.Groups.Replace(right, wrong), UnifacExample.Interactions, UnifacExample.Components, partOfMessage);

    [TestMethod]
    [DataRow("\"mgi2\": 9", "\"mgi2\": 1", "main group 1 cannot have an effect on itself")]
    [DataRow("}", "}, {\"mgi1\": 9, \"mgi2\": 1, \"a_ij\": 1, \"a_ji\": 2, \"b_ij\": 0, \"b_ji\": 0, \"c_ij\": 0, \"c_ji\": 0}",
        "is given twice with different values")]
    public void Mistakes_in_the_interactions_are_reported(string right, string wrong, string partOfMessage) => AssertIsRefused(
        UnifacExample.Groups, UnifacExample.Interactions.Replace(right, wrong), UnifacExample.Components, partOfMessage);

    [TestMethod]
    [DataRow("\"count\": 1, \"sgi\": 1}", "\"count\": 1.5, \"sgi\": 1}", "\"count\" must be a whole number, but is 1.5")]
    [DataRow("\"count\": 1, \"sgi\": 1}", "\"count\": -1, \"sgi\": 1}", "\"count\" cannot be -1")]
    [DataRow("\"sgi\": 18", "\"sgi\": 1", "subgroup 1 is listed twice")]
    [DataRow("{\"count\": 1, \"sgi\": 1}, {\"count\": 1, \"sgi\": 18}", "", "at least one group with a surface")]
    public void Mistakes_in_the_molecules_are_reported(string right, string wrong, string partOfMessage) => AssertIsRefused(
        UnifacExample.Groups, UnifacExample.Interactions, UnifacExample.Components.Replace(right, wrong), partOfMessage);

    [TestMethod]
    public void Parameters_can_be_changed_if_that_makes_sense()
    {
        UnifacLibrary library = UnifacExample.Published;
        string changed = UnifacExample.Groups.Replace("0.848", "0.9");

        double[] expected = LogOfActivityCoefficients(
            UnifacLibrary.Parse(changed, UnifacExample.Interactions, UnifacExample.Components), [0.3, 0.7], 307);

        CollectionAssert.AreEqual(expected, LogOfActivityCoefficients(library.WithSurface(1, 0.9), [0.3, 0.7], 307));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => library.WithSurface(1, double.NaN));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => library.WithSurface(1, -1));
        Assert.ThrowsException<ArgumentException>(() => library.WithInteraction(1, 1, new UnifacInteraction(100)));
    }

    private static void AssertIsRefused(string groups, string interactions, string components, string partOfMessage)
    {
        var error = Assert.ThrowsException<InvalidFluidDataException>(
            () => UnifacLibrary.Parse(groups, interactions, components));
        StringAssert.Contains(error.Message, partOfMessage);
    }

    /// <summary>ln gamma_i is the derivative of n·G/(R·T) with respect to the amount of the component.</summary>
    private static double[] LogOfActivityCoefficients(UnifacLibrary library, double[] fractions, double temperature)
    {
        var residual = new UnifacResidual(library, [library.Find("Acetone"), library.Find("n-Pentane")]);
        CompositionSeries gibbs = residual.At(1 / temperature, fractions, CompositionOrder.First);
        double average = fractions[0] * gibbs.First(0).Value + fractions[1] * gibbs.First(1).Value;
        return [.. Enumerable.Range(0, 2).Select(i => gibbs.Value.Value + gibbs.First(i).Value - average)];
    }

    private static double[] LogOfFugacities(double acetone, double density)
    {
        const double Temperature = 307;
        CubicModel model = UnifacExample.AcetoneWithPentane(acetone);
        MixtureResidual residual = model.AtComposition.ResidualAt(1 / Temperature, density, CompositionOrder.First);
        HelmholtzDerivatives total = residual.Total;
        double average = model.Composition.Average(k => residual.First[k].Value);
        return
        [
            .. Enumerable.Range(0, 2).Select(i => Math.Log(model.Composition[i] * density)
                + total.Value + density * total.Delta + residual.First[i].Value - average),
        ];
    }
}
