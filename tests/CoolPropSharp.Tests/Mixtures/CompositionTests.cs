using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

[TestClass]
public sealed class CompositionTests
{
    [TestMethod]
    public void Mole_fractions_are_kept_as_they_are()
    {
        var composition = new Composition(0.7, 0.2, 0.1);

        Assert.AreEqual(3, composition.Count);
        CollectionAssert.AreEqual(new[] { 0.7, 0.2, 0.1 }, composition.ToArray());
        Assert.AreEqual("[0.7, 0.2, 0.1]", composition.ToString());
    }

    [TestMethod]
    public void Rounding_in_the_last_digits_of_the_sum_is_accepted()
    {
        _ = new Composition(0.1, 0.2, 0.7 + 1e-15);
    }

    [TestMethod]
    [DataRow(0.25, 0.25)]
    [DataRow(0.5, 0.6)]
    [DataRow(1.5, -0.5)]
    [DataRow(double.NaN, 0.5)]
    public void Fractions_that_describe_no_mixture_are_refused(double first, double second)
    {
        Assert.ThrowsException<ArgumentException>(() => new Composition(first, second));
    }

    [TestMethod]
    public void Amounts_are_divided_by_their_sum()
    {
        CollectionAssert.AreEqual(new[] { 0.25, 0.75 }, Composition.FromAmounts(2, 6).ToArray());
        Assert.ThrowsException<ArgumentException>(() => Composition.FromAmounts(0, 0));
        Assert.ThrowsException<ArgumentException>(() => Composition.FromAmounts(1, -1));
        Assert.ThrowsException<ArgumentException>(() => Composition.FromAmounts(1, double.PositiveInfinity));
    }

    [TestMethod]
    public void Masses_are_divided_by_the_molar_masses()
    {
        // 32 g of a substance with 16 g/mol and 90 g with 30 g/mol are 2 mol and 3 mol.
        Composition composition = Composition.FromMasses([32, 90], [16, 30]);

        CollectionAssert.AreEqual(new[] { 0.4, 0.6 }, composition.ToArray());
        Assert.ThrowsException<ArgumentException>(() => Composition.FromMasses([1, 2], [16]));
    }

    [TestMethod]
    public void A_component_with_less_than_a_rounding_error_counts_as_absent()
    {
        var composition = new Composition(0.5, 1e-17, 0, 0.5);

        CollectionAssert.AreEqual(new[] { 0, 3 }, composition.PresentComponents());
    }

    [TestMethod]
    public void The_average_is_weighted_with_the_mole_fractions()
    {
        double[] molarMasses = [16, 30];

        Assert.AreEqual(23, new Composition(0.5, 0.5).Average(i => molarMasses[i]));
    }
}
