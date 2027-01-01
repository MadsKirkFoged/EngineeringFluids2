using System.Runtime.CompilerServices;

namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>One phase with a uniform temperature, density and composition, stable or not.</summary>
/// <remarks>Everything that depends on the composition is calculated only when it is asked for.</remarks>
internal sealed class UniformPhase
{
    /// <summary>The part of the volume that equal spheres fill in the densest packing. No phase can be denser.</summary>
    public const double HighestPacking = 0.7405;

    private readonly double[] _fractions;

    /// <summary>The part of the equation that is the same for all densities.</summary>
    private readonly SegmentChains _chains;

    private readonly Differentiable _energy;

    // Null as long as nobody has asked. Several threads may calculate the same number then, which does no harm. A 'double?' would
    // not do: it is not written in one step, so another thread could see that there is a value before it sees the value.
    private double[]? _potentials;
    private StrongBox<double>? _packing;

    /// <param name="equation">The equation of state.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³, positive.</param>
    /// <param name="fractions">Mole fractions. The array must not be changed any more.</param>
    public UniformPhase(PcSaftEquation equation, double temperature, double density, double[] fractions)
        : this(equation, equation.ChainsAt(temperature, fractions), temperature, density, fractions)
    {
    }

    /// <param name="equation">The equation of state.</param>
    /// <param name="chains">What it gives for this temperature and composition.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³, positive.</param>
    /// <param name="fractions">Mole fractions. The array must not be changed any more.</param>
    public UniformPhase(
        PcSaftEquation equation, SegmentChains chains, double temperature, double density, double[] fractions)
    {
        Equation = equation;
        _chains = chains;
        Temperature = temperature;
        Density = density;
        _fractions = fractions;
        _energy = equation.EnergyWithDensity(chains, density);
    }

    public PcSaftEquation Equation { get; }

    /// <summary>In K.</summary>
    public double Temperature { get; }

    /// <summary>In mol/m³.</summary>
    public double Density { get; }

    /// <summary>Mole fractions.</summary>
    public ReadOnlySpan<double> Fractions => _fractions;

    /// <summary>a = A_res/(n R T).</summary>
    public double ResidualEnergy => _energy.Value;

    /// <summary>Z = p/(rho R T).</summary>
    public double CompressibilityFactor => 1 + Density * _energy.First;

    /// <summary>In Pa. In a cold liquid it is the small difference of large numbers and has few correct digits.</summary>
    public double Pressure => Density * PhysicalConstants.Gas * Temperature * CompressibilityFactor;

    /// <summary>dp/drho at constant temperature in Pa·m³/mol. If it is negative, the phase cannot exist.</summary>
    public double PressureSlope => PhysicalConstants.Gas * Temperature
        * (1 + Density * (2 * _energy.First + Density * _energy.Second));

    /// <summary>
    /// The Gibbs energy per R T, apart from terms that depend on temperature and composition alone. Of several densities
    /// at the same pressure, the one with the smallest value is stable.
    /// </summary>
    public double GibbsEnergy => ResidualEnergy + CompressibilityFactor + Math.Log(Density);

    /// <summary>
    /// The Gibbs energy of this phase at another pressure if its volume did not change. Its error grows with the square of the
    /// distance.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    public double GibbsEnergyNear(double pressure) =>
        GibbsEnergy + (pressure - Pressure) / (Density * PhysicalConstants.Gas * Temperature);

    /// <summary>
    /// The part of the volume that is filled by the molecules. Of two phases, the one with the larger value is the
    /// liquid. The density in mol/m³ does not tell: hydrogen gas can have more molecules per volume than a liquid of
    /// large ones.
    /// </summary>
    public double PackingFraction =>
        (_packing ??= new StrongBox<double>(Density / PcSaftEquation.DensityAtPacking(1, _chains))).Value;

    /// <summary>
    /// The tendency of a component to leave the phase: ln(f_i/(x_i R T)), where f_i is its fugacity. It needs no
    /// pressure, and therefore stays accurate in a cold liquid.
    /// </summary>
    public double EscapingTendencyOf(int component) => Potentials[component] + Math.Log(Density);

    /// <summary>
    /// The residual chemical potential of each component at constant temperature and volume, divided by R T.
    /// </summary>
    private double[] Potentials => _potentials ??= [.. Enumerable.Range(0, _fractions.Length)
        .Select(i => Equation.EnergyWithAmount(Temperature, Density, _fractions, i).First)];

    /// <summary>Returns the phase with the same temperature and composition at another density.</summary>
    /// <param name="density">In mol/m³.</param>
    public UniformPhase WithDensity(double density) => new(Equation, _chains, Temperature, density, _fractions);

    /// <summary>All densities at this temperature and composition.</summary>
    public Isotherm FindIsotherm() => new(Equation, Temperature, _fractions);

    /// <summary>
    /// Follows the slope of the pressure to the density with the given pressure. Returns null if the way leads to
    /// densities at which no phase can exist.
    /// </summary>
    /// <param name="equation">The equation of state.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="fractions">Mole fractions.</param>
    /// <param name="density">A density in mol/m³ that is close to the solution.</param>
    public static UniformPhase? FindNear(
        PcSaftEquation equation, double temperature, double pressure, double[] fractions, double density)
    {
        const int MaximumSteps = 30;
        const double Rounding = 1e-15;
        const double AlmostConverged = 1e-9;
        const double LongestStep = 0.2;

        SegmentChains chains = equation.ChainsAt(temperature, fractions);
        double highestDensity = PcSaftEquation.DensityAtPacking(HighestPacking, chains);
        double previousStep = double.PositiveInfinity;
        for (int i = 0; i < MaximumSteps && density <= highestDensity; i++)
        {
            var phase = new UniformPhase(equation, chains, temperature, density, fractions);
            double step = (pressure - phase.Pressure) / (phase.PressureSlope * density);
            if (!(phase.PressureSlope > 0) || !double.IsFinite(step))
            {
                return null;
            }

            // Rounding errors of the pressure can keep the steps above the limit, but then they no longer decrease.
            double size = Math.Abs(step);
            if (size <= Rounding || (size <= AlmostConverged && size >= previousStep))
            {
                return phase;
            }

            density *= 1 + Math.Clamp(step, -LongestStep, LongestStep);
            previousStep = size;
        }

        return null;
    }
}
