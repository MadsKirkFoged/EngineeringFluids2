using System.Collections.Frozen;
using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Transport.Formulas;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Transport;

/// <summary>Tests the language in which the fluid files describe correlations.</summary>
[TestClass]
public class FormulaTests
{
    [TestMethod]
    [DataRow("1 + 2*3", 7)]
    [DataRow("8/4/2", 1)]
    [DataRow("8 - 4 - 2", 2)]
    [DataRow("(1 + 2)*3", 9)]
    [DataRow("2^3^2", 512)]
    [DataRow("(2^3)^2", 64)]
    [DataRow("-2^2", -4)]
    [DataRow("2^-2", 0.25)]
    [DataRow("2^-1^2", 0.5)]
    [DataRow("2*-3", -6)]
    [DataRow("--3", 3)]
    public void Operators_are_evaluated_in_the_order_of_mathematics(string formula, double expected) =>
        Assert.AreEqual(expected, Evaluate(formula));

    [TestMethod]
    [DataRow("5.", 5)]
    [DataRow(".5", 0.5)]
    [DataRow("1.e2", 100)]
    [DataRow("25E-1", 2.5)]
    [DataRow("0e-999", 0)]
    public void Numbers_can_be_written_in_all_usual_ways(string formula, double expected) =>
        Assert.AreEqual(expected, Evaluate(formula));

    [TestMethod]
    [DataRow("exp(1)", Math.E)]
    [DataRow("ln(exp(2))", 2)]
    [DataRow("log10(1000)", 3)]
    [DataRow("sqrt(16)", 4)]
    [DataRow("abs(-3)", 3)]
    [DataRow("pow(2, 10)", 1024)]
    [DataRow("sinh(1)/cosh(1) - tanh(1)", 0)]
    [DataRow("sin(1)^2 + cos(1)^2", 1)]
    [DataRow("4*atan(1)", Math.PI)]
    public void Functions_are_those_of_mathematics(string formula, double expected) =>
        Assert.AreEqual(expected, Evaluate(formula), 1e-14);

    [TestMethod]
    public void A_sum_runs_over_all_elements_and_its_index_starts_at_0()
    {
        // a = 1, 2, 3 and b = 10, 20, 30
        Assert.AreEqual(140, Evaluate("sum(i: a[i]*b[i])"));
        Assert.AreEqual(2 + 2 * 3, Evaluate("sum(i: i*a[i])"));
        Assert.AreEqual(6 + 60, Evaluate("sum(i: a[i]) + sum(k: b[k])"));
    }

    [TestMethod]
    public void Definitions_can_use_earlier_ones_and_replace_them()
    {
        Assert.AreEqual(12, Evaluate("let x = 3; let y = x + 1\n x*y"));
        Assert.AreEqual(4, Evaluate("let x = 3\nlet x = x + 1\nx"));
        Assert.AreEqual(7, Evaluate("let c = 7; c"), "A definition comes before a constant with the same name.");
    }

    [TestMethod]
    public void State_variables_are_taken_in_the_order_of_their_declaration()
    {
        Formula formula = Formula.Parse(Describe("T - Dmolar", "T", "Dmolar"));

        Assert.AreEqual(290, formula.Evaluate([300, 10]));
        Assert.ThrowsException<ArgumentException>(() => formula.Evaluate([300]));
    }

    [TestMethod]
    [DataRow("1 +", "the formula ends")]
    [DataRow("1 2", "the end of the formula was expected in column 3, but there is '2'")]
    [DataRow("(1", "')' was expected")]
    [DataRow("2e", "but there is 'e'")]
    [DataRow("0x10", "but there is 'x10'")]
    [DataRow("1 # 2", "unexpected character after column 1")]
    [DataRow("1e400", "too large or too small")]
    [DataRow("1e-400", "too large or too small")]
    [DataRow("unknown", "the name 'unknown' is unknown")]
    [DataRow("sinus(1)", "the function 'sinus' is unknown")]
    [DataRow("T", "the state variable 'T' must be declared")]
    [DataRow("let x = x; x", "the name 'x' is unknown")]
    [DataRow("let x = 1", "the formula ends")]
    [DataRow("a[i]", "must be that of a sum")]
    [DataRow("sum(i: nothing[i])", "the list 'nothing' is unknown")]
    [DataRow("sum(i: a[i]*pair[i])", "the list 'pair' has 2 numbers, others in its sum have 3")]
    [DataRow("sum(i: sum(k: a[k]))", "cannot contain another sum")]
    [DataRow("sum(i: i)", "must contain a list")]
    [DataRow("sum(i: a[2])", "must be that of a sum")]
    public void A_mistake_in_a_formula_is_explained(string formula, string message)
    {
        var error = Assert.ThrowsException<FormatException>(() => Evaluate(formula));

        StringAssert.Contains(error.Message, message);
    }

    [TestMethod]
    public void A_mistake_in_the_declarations_is_explained()
    {
        static void AssertFails(FormulaData data, string message) => StringAssert.Contains(
            Assert.ThrowsException<FormatException>(() => Formula.Parse(data)).Message, message);

        AssertFails(Describe("1", "T"), "the formula does not use it");
        AssertFails(Describe("T", "T", "T"), "declared twice");
        AssertFails(Describe("c", "c"), "both a state variable and a constant or a list");
        AssertFails(Describe("let T = 1; T", "T"), "cannot be defined anew");
    }

    private static double Evaluate(string formula) => Formula.Parse(Describe(formula)).Evaluate([]);

    private static FormulaData Describe(string formula, params string[] stateVariables) => new(
        formula,
        [.. stateVariables],
        new Dictionary<string, double> { ["c"] = 2.5 }.ToFrozenDictionary(),
        new Dictionary<string, ImmutableArray<double>>
        {
            ["a"] = [1, 2, 3],
            ["b"] = [10, 20, 30],
            ["pair"] = [1, 2],
        }.ToFrozenDictionary());
}
