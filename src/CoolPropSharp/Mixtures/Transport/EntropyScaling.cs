using System.Collections.Immutable;

namespace CoolPropSharp.Mixtures.Transport;

/// <summary>
/// Viscosity and thermal conductivity from the residual entropy: how much more order there is among the molecules than in an ideal
/// gas. Multiplied by the right power of the density, both depend on hardly anything else. Mixtures need no parameters of their
/// own.
/// </summary>
/// <remarks>
/// Viscosity: X. Yang, X. Xiao, M. Thol, M. Richter and I. H. Bell, Int. J. Thermophys. 43 (2022) 183. Conductivity: Z. Li,
/// Y. Duan and X. Yang, Ind. Eng. Chem. Res. 63 (2024) 18160.
/// The publications do not say where their curves end. Beyond the measurements some of them are wrong by orders of magnitude, for
/// example those of hydrogen and oxygen in a cold liquid. So such a state is refused here, see <see cref="EntropyCurve.DoubtAt"/>.
/// </remarks>
/// <param name="fluids">The components.</param>
internal sealed class EntropyScaling(ImmutableArray<EntropyScalingFluid> fluids) : IMixtureTransport
{
    /// <summary>In J/K.</summary>
    public const double BoltzmannConstant = 1.380649e-23;

    /// <summary>In 1/mol.</summary>
    public const double AvogadroConstant = 6.02214076e23;

    /// <summary>
    /// The highest accepted relative uncertainty of a residual part. The published method itself is wrong by that much for mixtures
    /// of small molecules with long ones.
    /// </summary>
    private const double HighestDoubt = 0.2;

    /// <inheritdoc/>
    public double ViscosityAt(MixtureTransportState state) =>
        ViscosityAt(state.Temperature, state.Density, state.ReducedResidualEntropy, state.Composition);

    /// <inheritdoc/>
    /// <remarks>
    /// The enhancement needs a viscosity too. Where that is refused, a rough one is enough, because the enhancement is mostly around
    /// 1 % in such dense states. The conductivity of liquid oxygen agrees with its own correlation within 3 % this way, and within
    /// 11 % near the critical point.
    /// </remarks>
    public double ConductivityAt(MixtureTransportState state) =>
        ConductivityWithoutEnhancementAt(
            state.Temperature, state.Density, state.ReducedResidualEntropy, state.Composition)
        + MixtureCriticalEnhancement.ConductivityAt(state, fluids, RoughViscosityAt);

    /// <summary>
    /// The sum of the dilute gas and a residual part eta_r in Pa·s. The latter is scaled to
    /// eta+ = eta_r·s^(2/3) / (rho^(2/3)·(m·k·T)^(1/2)), and ln(1 + eta+) is a polynomial of the entropy s.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <param name="entropy">The reduced residual entropy s, see <see cref="MixtureTransportState"/>.</param>
    /// <param name="composition">The mole fractions.</param>
    public double ViscosityAt(double temperature, double density, double entropy, Composition composition)
    {
        RequireKnown(composition, i => fluids[i].Viscosity.Curve.DoubtAt(entropy), "viscosity");
        return ViscosityOf(
            temperature, density, entropy, composition, fluid => fluid.Viscosity.Curve.Polynomial.At(entropy));
    }

    /// <summary>The viscosity in Pa·s, from curves that are continued with straight lines where they are not known.</summary>
    private double RoughViscosityAt(MixtureTransportState state) => ViscosityOf(
        state.Temperature,
        state.Density,
        state.ReducedResidualEntropy,
        state.Composition,
        fluid => fluid.Viscosity.Curve.StraightAt(state.ReducedResidualEntropy));

    private double ViscosityOf(
        double temperature,
        double density,
        double entropy,
        Composition composition,
        Func<EntropyScalingFluid, double> logarithmOf)
    {
        double dilute = new DiluteGasMixture(composition, fluids, temperature).Viscosity();
        if (entropy <= 0)
        {
            return dilute;
        }

        double mass = composition.Average(i => fluids[i].MolarMass) / AvogadroConstant;
        double scaled = double.ExpM1(AverageOfPresent(composition, i => logarithmOf(fluids[i])));
        return RequirePositive(
            dilute + scaled * Closeness(density, entropy) * Math.Sqrt(mass * BoltzmannConstant * temperature), "viscosity");
    }

    /// <summary>
    /// The sum of the dilute gas and a residual part lambda_r in W/(m·K). The latter is scaled to
    /// lambda+ = lambda_r·s^(2/3) / (rho^(2/3)·k·(k·T/m)^(1/2)), which is a polynomial of the entropy s.
    /// </summary>
    /// <inheritdoc cref="ViscosityAt(double, double, double, Composition)" path="/param"/>
    public double ConductivityWithoutEnhancementAt(
        double temperature, double density, double entropy, Composition composition)
    {
        double dilute = new DiluteGasMixture(composition, fluids, temperature)
            .Mix(i => fluids[i].DiluteConductivityAt(temperature));
        if (entropy <= 0)
        {
            return dilute;
        }

        double mass = MolarMassForHeat(composition) / AvogadroConstant;
        double scaled = AverageOfPresent(composition, i => fluids[i].Conductivity.Curve.Polynomial.At(entropy));
        RequireKnown(composition, i => fluids[i].Conductivity.Curve.DoubtAt(entropy) / Math.Abs(scaled), "thermal conductivity");
        return RequirePositive(
            dilute + scaled * Closeness(density, entropy)
                * BoltzmannConstant * Math.Sqrt(BoltzmannConstant * temperature / mass),
            "thermal conductivity");
    }

    /// <summary>
    /// The average, weighted with the mole fractions. Absent components are not evaluated, because they do not need parameters.
    /// </summary>
    private static double AverageOfPresent(Composition composition, Func<int, double> valueOf) =>
        composition.Average(i => composition[i] > 0 ? valueOf(i) : 0);

    /// <summary>Refuses a state in which the curves are too uncertain.</summary>
    /// <param name="composition">The mole fractions.</param>
    /// <param name="doubtOf">Returns the relative uncertainty that a component would cause if it were pure.</param>
    /// <param name="property">What is calculated.</param>
    private void RequireKnown(Composition composition, Func<int, double> doubtOf, string property)
    {
        double sum = 0;
        double largest = 0;
        int worst = 0;
        for (int i = 0; i < composition.Count; i++)
        {
            double doubt = composition[i] > 0 ? composition[i] * doubtOf(i) : 0;
            sum += doubt;
            if (doubt > largest)
            {
                (largest, worst) = (doubt, i);
            }
        }

        if (sum > HighestDoubt)
        {
            throw new OutOfRangeException(
                $"The {property} of this mixture is not known in such a dense state, because {fluids[worst].Name} was only "
                + $"measured at lower densities or higher temperatures.");
        }
    }

    /// <summary>Refuses a value without a meaning. Curves of unknown length can give one, because they fall in the end.</summary>
    private static double RequirePositive(double value, string property) => value > 0
        ? value
        : throw new OutOfRangeException(
            $"The {property} of this mixture is not known in such a dense state, because the calculated value is negative.");

    /// <summary>
    /// The molar mass in kg/mol that counts for the conductivity: (sum_i w_i·M_i^(1/2))², with the mass fractions w_i.
    /// </summary>
    private double MolarMassForHeat(Composition composition)
    {
        double root = composition.Average(i => fluids[i].MolarMass * Math.Sqrt(fluids[i].MolarMass))
            / composition.Average(i => fluids[i].MolarMass);
        return root * root;
    }

    /// <summary>(rho/s)^(2/3) with the density rho in molecules per m³. The result is in 1/m².</summary>
    private static double Closeness(double density, double entropy)
    {
        double root = Math.Cbrt(density * AvogadroConstant / entropy);
        return root * root;
    }
}
