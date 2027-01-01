using CoolPropSharp.Data;

namespace CoolPropSharp.Helmholtz.Residual;

/// <summary>
/// The association term of the SAFT theory, which describes hydrogen bonds:
/// alpha = m·a·(ln X - X/2 + 1/2).
/// </summary>
/// <remarks>
/// <para>
/// X is the fraction of association sites that carry no bond:
/// </para>
/// <code>
/// X   = 2 / (1 + sqrt(1 + 4w))
/// w   = delta·g(eta) · kappabar·(exp(epsilonbar·tau) - 1)          eta = vbarn·delta
/// g   = (2 - eta) / (2·(1 - eta)³)                                 contact value of hard spheres
/// </code>
/// <para>
/// Piazza and Span, Fluid Phase Equilibria 349 (2013) 12, for methanol. No fluid in the data folder has the term in
/// the equation that is used; it is there for fluids added by the user.
/// </para>
/// </remarks>
internal sealed class AssociatingTerm(AssociatingTermData data) : IHelmholtzTerm
{
    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        TaylorSeries bondStrength = DensityPart(delta) * TemperaturePart(tau);
        TaylorSeries term = FreeEnergyOfBonding(bondStrength);
        term.AddTo(ref sum, data.M * data.A);
    }

    /// <summary>delta·g(vbarn·delta)</summary>
    private TaylorSeries DensityPart(double delta)
    {
        double v = data.VolumeParameter;
        double eta = v * delta;
        double free = 1 - eta;
        double free3 = free * free * free;

        double g0 = (2 - eta) / (2 * free3);
        double g1 = v * (5 - 2 * eta) / (2 * free3 * free);
        double g2 = v * v * 3 * (3 - eta) / (free3 * free * free);
        double g3 = v * v * v * 6 * (7 - 2 * eta) / (free3 * free3);
        double g4 = v * v * v * v * 60 * (4 - eta) / (free3 * free3 * free);

        return TaylorSeries.OfDelta(
            delta * g0,
            delta * g1 + g0,
            delta * g2 + 2 * g1,
            delta * g3 + 3 * g2,
            delta * g4 + 4 * g3);
    }

    /// <summary>kappabar·(exp(epsilonbar·tau) - 1)</summary>
    private TaylorSeries TemperaturePart(double tau)
    {
        double e = data.EnergyParameter;
        double exponential = data.BondingVolume * Math.Exp(e * tau);
        return TaylorSeries.OfTau(
            exponential - data.BondingVolume,
            e * exponential,
            e * e * exponential,
            e * e * e * exponential,
            e * e * e * e * exponential);
    }

    /// <summary>ln X - X/2 + 1/2 as a function of w, with the derivatives with respect to w.</summary>
    private static TaylorSeries FreeEnergyOfBonding(in TaylorSeries w)
    {
        double root = Math.Sqrt(1 + 4 * w.Value);
        double x = 2 / (1 + root);
        double x2 = x * x;
        double x3 = x2 * x;

        double value = Math.Log(x) - x / 2 + 0.5;
        double first = -x2 / 2;
        double second = x3 / root;
        double third = -x3 / (root * root) * (3 * x + 2 / root);
        double fourth = x3 / (root * root * root) * (12 * x2 + 18 * x / root + 12 / (root * root));
        return w.Apply(value, first, second, third, fourth);
    }
}
