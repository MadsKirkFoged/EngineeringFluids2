using static CoolPropSharp.PcSaft.Differentiable;

namespace CoolPropSharp.PcSaft.Contributions;

/// <summary>
/// Ions: each is surrounded by more ions of the opposite charge than of its own. Theory of P. Debye and E. Hückel,
/// Phys. Z. 24 (1923) 185, in the form of L. F. Cameretti, G. Sadowski and J. M. Mollerup, Ind. Eng. Chem. Res. 44
/// (2005) 3355, and C. Held, L. F. Cameretti and G. Sadowski, Fluid Phase Equilib. 270 (2008) 87.
/// </summary>
internal sealed class IonicAtmosphere : IContribution
{
    /// <inheritdoc/>
    public Differentiable EnergyOf(SegmentMixture mixture)
    {
        SegmentChains chains = mixture.Chains;
        Differentiable squaredCharges = 0;
        for (int i = 0; i < chains.Fractions.Length; i++)
        {
            squaredCharges += SquaredCharge(chains, i) * chains.Fractions[i];
        }

        if (squaredCharges.Value == 0)
        {
            return 0;
        }

        // The Bjerrum length times 4 pi: e² / (eps kT), in angstrom.
        Differentiable coupling = PhysicalConstants.ElementaryCharge * PhysicalConstants.ElementaryCharge
            / (PhysicalConstants.Boltzmann * chains.Temperature
                * WaterPermittivity.At(chains.Temperature) * PhysicalConstants.VacuumPermittivity);

        // The inverse of the distance at which other ions hide the charge.
        Differentiable kappa = Sqrt(mixture.NumberDensity * coupling * squaredCharges);
        Differentiable sum = 0;
        for (int i = 0; i < chains.Fractions.Length; i++)
        {
            sum += SquaredCharge(chains, i) * chains.Fractions[i] * Chi(kappa * chains.HardDiameters[i]);
        }

        return -kappa * coupling / (12 * Math.PI) * sum;
    }

    private static double SquaredCharge(SegmentChains chains, int component) =>
        chains.Components[component].Charge * chains.Components[component].Charge;

    /// <summary>
    /// The influence of the size of an ion: 3/x³ (3/2 + ln(1+x) - 2(1+x) + (1+x)²/2). It is 1 for a point charge.
    /// </summary>
    private static Differentiable Chi(Differentiable x)
    {
        const double Small = 0.1;
        if (x.Value > Small)
        {
            return 3 * (LogOnePlus(x) - x + 0.5 * x * x) / Cube(x);
        }

        // The terms nearly cancel. The Taylor series of the logarithm leaves 3/x³ (x³/3 - x⁴/4 + x⁵/5 - ...).
        Span<Differentiable> coefficients = stackalloc Differentiable[16];
        for (int n = 0; n < coefficients.Length; n++)
        {
            coefficients[n] = (n % 2 == 0 ? 3.0 : -3.0) / (n + 3);
        }

        return Polynomial(coefficients, x);
    }
}
