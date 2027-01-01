using CoolPropSharp.Helmholtz;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Helmholtz;

/// <summary>
/// Compares every analytic derivative with a finite difference of the analytic derivative one order lower. Because
/// the value itself is the start of the chain, a term passes only when all fifteen numbers belong together.
/// </summary>
internal static class NumericalDerivatives
{
    /// <summary>Step of the finite difference relative to the variable.</summary>
    private const double RelativeStep = 5e-4;

    /// <summary>
    /// A contribution of this size has no influence. The critical-region terms fall below it far from the critical
    /// point, and so quickly that a finite difference is not accurate there.
    /// </summary>
    private const double Negligible = 1e-25;

    private delegate double Selector(in HelmholtzDerivatives derivatives);

    private sealed record Link(string Name, Selector Derivative, bool IsInDelta, Selector Antiderivative);

    private static readonly Link[] s_links =
    [
        new("Delta", (in d) => d.Delta, true, (in d) => d.Value),
        new("Tau", (in d) => d.Tau, false, (in d) => d.Value),

        new("DeltaDelta", (in d) => d.DeltaDelta, true, (in d) => d.Delta),
        new("DeltaTau", (in d) => d.DeltaTau, true, (in d) => d.Tau),
        new("DeltaTau", (in d) => d.DeltaTau, false, (in d) => d.Delta),
        new("TauTau", (in d) => d.TauTau, false, (in d) => d.Tau),

        new("DeltaDeltaDelta", (in d) => d.DeltaDeltaDelta, true, (in d) => d.DeltaDelta),
        new("DeltaDeltaTau", (in d) => d.DeltaDeltaTau, true, (in d) => d.DeltaTau),
        new("DeltaTauTau", (in d) => d.DeltaTauTau, false, (in d) => d.DeltaTau),
        new("TauTauTau", (in d) => d.TauTauTau, false, (in d) => d.TauTau),

        new("DeltaDeltaDeltaDelta", (in d) => d.DeltaDeltaDeltaDelta, true, (in d) => d.DeltaDeltaDelta),
        new("DeltaDeltaDeltaTau", (in d) => d.DeltaDeltaDeltaTau, true, (in d) => d.DeltaDeltaTau),
        new("DeltaDeltaTauTau", (in d) => d.DeltaDeltaTauTau, true, (in d) => d.DeltaTauTau),
        new("DeltaTauTauTau", (in d) => d.DeltaTauTauTau, false, (in d) => d.DeltaTauTau),
        new("TauTauTauTau", (in d) => d.TauTauTauTau, false, (in d) => d.TauTauTau),
    ];

    /// <summary>Fails when a derivative of the term is wrong at the given point.</summary>
    /// <param name="tolerance">
    /// Allowed deviation relative to the derivative, or to the function that is differentiated when that is larger:
    /// rounding of the latter limits the finite difference.
    /// </param>
    public static void AssertAreCorrect(
        IHelmholtzTerm term, double tau, double delta, double tolerance, string name = "")
    {
        HelmholtzDerivatives analytic = Evaluate(term, tau, delta);
        foreach (Link link in s_links)
        {
            double expected = link.IsInDelta
                ? Differentiate(x => link.Antiderivative(Evaluate(term, tau, x)), delta)
                : Differentiate(x => link.Antiderivative(Evaluate(term, x, delta)), tau);
            double actual = link.Derivative(analytic);
            double scale = Math.Max(Math.Abs(actual), Math.Abs(link.Antiderivative(analytic)));

            Assert.AreEqual(
                expected, actual, tolerance * scale + Negligible, $"{name} {link.Name} at tau={tau}, delta={delta}");
        }
    }

    public static HelmholtzDerivatives Evaluate(IHelmholtzTerm term, double tau, double delta)
    {
        var sum = new HelmholtzDerivatives();
        term.AddTo(ref sum, tau, delta);
        return sum;
    }

    /// <summary>Central difference with an error proportional to the eighth power of the step.</summary>
    private static double Differentiate(Func<double, double> function, double x)
    {
        double[] weights = [4.0 / 5, -1.0 / 5, 4.0 / 105, -1.0 / 280];
        double h = x * RelativeStep;
        return weights.Select((weight, k) => weight * SymmetricDifference((k + 1) * h)).Sum() / h;

        double SymmetricDifference(double distance) => function(x + distance) - function(x - distance);
    }
}
