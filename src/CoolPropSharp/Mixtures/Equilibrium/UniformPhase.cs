using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>A uniform phase of a mixture at a known temperature and pressure, as the solvers for equilibria see it.</summary>
/// <remarks>
/// The composition only has to be right in its proportions. During an iteration the fractions do not add up to 1 yet, and
/// they are divided by their sum.
/// </remarks>
internal sealed class UniformPhase
{
    private readonly CompositionOrder _order;

    // Null as long as nobody has asked. Several threads may calculate the same numbers then, which does no harm.
    private double[]? _logCoefficients;
    private double[,]? _logCoefficientPerAmount;

    /// <param name="mixture">The equation for the composition of this phase.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="density">In mol/m³. It belongs to this temperature and pressure.</param>
    /// <param name="order">
    /// Second if <see cref="LogCoefficientPerAmount"/> will certainly be asked for. This saves the calculation of the first order, and
    /// for some equations a second evaluation.
    /// </param>
    public UniformPhase(
        IMixtureAtComposition mixture,
        double temperature,
        double pressure,
        double density,
        CompositionOrder order = CompositionOrder.First)
    {
        Mixture = mixture;
        Point = new PhasePoint(temperature, pressure, density);
        Properties = new Lazy<PartialProperties>(() => new PartialProperties(mixture, temperature, density, order));
        _order = order;
    }

    public IMixtureAtComposition Mixture { get; }

    public Composition Composition => Mixture.Composition;

    /// <summary>Temperature, pressure and density.</summary>
    public PhasePoint Point { get; }

    /// <summary>In mol/m³.</summary>
    public double Density => Point.Density;

    /// <summary>
    /// In kg/m³. The phase with the higher one lies at the bottom of a vessel, and is called the liquid. The density in mol/m³
    /// does not tell this: at 20 MPa, methane has more molecules per volume than liquid decane.
    /// </summary>
    public double MassDensity => Density * Mixture.Equation.MolarMass;

    /// <summary>
    /// Whether the density is the usual one of an imposed phase. Only gas and liquid are told apart. A gas above its critical
    /// temperature can be denser than this.
    /// </summary>
    public bool HasUsualDensityOf(Phase imposed) => imposed switch
    {
        Phase.Gas => Density < Mixture.DensityBetweenGasAndLiquid,
        Phase.Liquid => Density >= Mixture.DensityBetweenGasAndLiquid,
        _ => true,
    };

    /// <summary>What the components contribute.</summary>
    public Lazy<PartialProperties> Properties { get; }

    /// <summary>ln phi_i of each component.</summary>
    /// <remarks>
    /// Calculated with the pressure that is known, not with that of the equation. The equation gives the pressure of a cold
    /// liquid as a small difference between large numbers.
    /// </remarks>
    public double[] LogCoefficients => _logCoefficients ??= CalculateLogCoefficients();

    /// <summary>n·(d ln phi_i / dn_j) at constant temperature and pressure.</summary>
    public double[,] LogCoefficientPerAmount => _logCoefficientPerAmount ??= (_order >= CompositionOrder.Second
        ? Properties.Value
        : Properties.Value.WithSecondOrder()).LogCoefficientPerAmount();

    /// <summary>
    /// The Gibbs energy divided by R·T, without the part that depends on the temperature, the pressure and the amounts of the
    /// components alone. This part is the same however the components are distributed among phases.
    /// </summary>
    public double ReducedGibbsEnergy =>
        Composition.Average(i => Math.Log(Composition[i]) + LogCoefficients[i]);

    /// <summary>ln(f_i / p) of each component.</summary>
    public double[] LogReducedFugacities =>
        [.. LogCoefficients.Select((coefficient, i) => Math.Log(Composition[i]) + coefficient)];

    /// <summary>The density in mol/m³ that a small change of condition and composition leads to, to first order.</summary>
    public double EstimateDensityAt(double temperature, double pressure, Composition composition)
    {
        const double LargestChange = 0.4; // of ln rho
        PartialProperties properties = Properties.Value;
        double compression = pressure - Point.Pressure
            - properties.PressurePerTemperature * (temperature - Point.Temperature);
        double volumeChange = 0;
        for (int i = 0; i < composition.Count; i++)
        {
            volumeChange += properties.PartialVolume(i) * (composition[i] - Composition[i]);
        }

        double change = compression / (Density * properties.PressurePerDensity) - volumeChange * Density;
        return double.IsFinite(change)
            ? Density * Math.Exp(Math.Clamp(change, -LargestChange, LargestChange))
            : Density;
    }

    private double[] CalculateLogCoefficients()
    {
        var coefficients = new double[Composition.Count];
        for (int i = 0; i < coefficients.Length; i++)
        {
            coefficients[i] = Properties.Value.LogCoefficient(i, Point.Pressure);
        }

        return coefficients;
    }
}
