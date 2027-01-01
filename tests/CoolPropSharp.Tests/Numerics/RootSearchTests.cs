using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public class RootSearchTests
{
    [TestMethod]
    public void A_root_is_found_although_the_function_has_no_value_at_one_end()
    {
        var search = new RootSearch(x => x < 1 ? throw new OutOfRangeException("too small") : x - 2);

        Assert.AreEqual(2, search.Between(0, 10)!.Value, 1e-12);
    }

    [TestMethod]
    public void A_pair_of_roots_between_two_points_is_found()
    {
        var search = new RootSearch(x => (x - 0.5) * (x - 0.5) - 1e-4); // Roots at 0.49 and 0.51.

        Assert.AreEqual(0.49, search.Among([0, 0.45, 0.55, 1])!.Value, 1e-9);
    }

    [TestMethod]
    public void A_root_between_the_last_point_with_a_value_and_the_next_one_is_found_with_few_evaluations()
    {
        int evaluations = 0;
        double Function(double x)
        {
            evaluations++;
            return x < 0.9 ? x - 0.4 : throw new OutOfRangeException("too large");
        }

        var search = new RootSearch(Function, halvings: 10);

        Assert.AreEqual(0.4, search.Among([0, 1])!.Value, 1e-12);
        Assert.IsTrue(evaluations < 12, $"{evaluations} evaluations");
        Assert.IsTrue(double.IsNaN(search.ValueAt(0.95)));
        Assert.AreEqual(0.1, search.ValueAt(0.5), 1e-15);
    }

    [TestMethod]
    public void The_search_in_a_steady_function_ends_where_its_sign_changes()
    {
        double largest = 0;
        var search = new RootSearch(x =>
        {
            largest = Math.Max(largest, x);
            return x - 2.5;
        });

        Assert.AreEqual(2.5, search.AmongSteady([0, 1, 2, 3, 4, 5])!.Value, 1e-12);
        Assert.AreEqual(3, largest);
    }

    [TestMethod]
    public void Points_whose_values_are_known_are_not_evaluated_again()
    {
        List<double> evaluated = [];
        var search = new RootSearch(x =>
        {
            evaluated.Add(x);
            return x - 0.4;
        });

        Assert.AreEqual(0.4, search.AmongSteady([new CurvePoint(0, -0.4), new CurvePoint(1, 0.6)])!.Value, 1e-12);
        CollectionAssert.DoesNotContain(evaluated, 0.0);
        CollectionAssert.DoesNotContain(evaluated, 1.0);
    }

    [TestMethod]
    [DataRow(0.95)]
    [DataRow(2.05)]
    public void A_root_of_a_steady_function_is_found_on_both_sides_of_a_gap(double root)
    {
        var search = new RootSearch(x => x is > 1 and < 2 ? double.NaN : x - root);

        Assert.AreEqual(root, search.AmongSteady([0, 1.5, 3])!.Value, 1e-9);
        Assert.AreEqual(root, search.AmongSteady([0, 3])!.Value, 1e-9);
    }

    [TestMethod]
    [DataRow(1.2)]
    [DataRow(1.8)]
    public void A_steady_function_can_have_a_root_beyond_the_points_with_a_value(double root)
    {
        var search = new RootSearch(x => x is < 1 or > 2 ? double.NaN : x - root);

        Assert.AreEqual(root, search.AmongSteady([0, 1.5, 3])!.Value, 1e-9);
    }

    [TestMethod]
    public void A_jump_is_no_root()
    {
        var search = new RootSearch(x => x < 0.3 ? -1 : 1, (_, value) => Math.Abs(value) < 1e-6);

        Assert.IsNull(search.Between(0, 1));
        Assert.IsNull(search.Among(RootSearch.Spread(0, 1)));
    }

    [TestMethod]
    public void A_check_that_fails_means_that_there_is_no_solution()
    {
        var search = new RootSearch(x => x - 0.3, (_, _) => throw new OutOfRangeException("no state"));

        Assert.IsNull(search.Between(0, 1));
    }

    [TestMethod]
    public void The_end_with_the_smaller_value_is_the_closer_one()
    {
        var search = new RootSearch(x => x < 1 ? double.NaN : x);

        Assert.AreEqual((5, true), search.CloserEnd(5, 9));
        Assert.AreEqual((5, false), search.CloserEnd(9, 5));
        Assert.IsTrue(search.CloserEnd(0.9, 9) is ( > 1 and < 2, true));
        Assert.AreEqual((0.1, true), search.CloserEnd(0.1, 0.2));
    }

    [TestMethod]
    public void All_roots_are_found_also_a_pair_between_two_points()
    {
        var search = new RootSearch(x => (x - 0.49) * (x - 0.51) * (x - 1.5));

        IReadOnlyList<double> roots = search.AllAmong([0, 0.45, 0.55, 1, 2]);

        Assert.AreEqual(3, roots.Count);
        Assert.AreEqual(0.49, roots[0], 1e-9);
        Assert.AreEqual(0.51, roots[1], 1e-9);
        Assert.AreEqual(1.5, roots[2], 1e-9);
    }

    [TestMethod]
    public void All_roots_are_found_next_to_a_point_without_a_value()
    {
        // From 1 to 0.7, the search for the end of the function crosses both roots.
        var search = new RootSearch(x => x > 0.7 ? double.NaN : (x - 0.3) * (x - 0.6));

        IReadOnlyList<double> roots = search.AllAmong([0, 1]);

        Assert.AreEqual(2, roots.Count);
        Assert.AreEqual(0.3, roots[0], 1e-9);
        Assert.AreEqual(0.6, roots[1], 1e-9);
    }
}
