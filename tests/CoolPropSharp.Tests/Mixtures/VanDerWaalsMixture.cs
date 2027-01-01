using System.Collections.Immutable;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.IdealGas;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>
/// The oldest equation of state for real mixtures, p = R·T/(v - b) - a/v². It is so simple that every result can be checked
/// with a formula on paper, which makes it a test object for everything that uses an <see cref="IMixtureEquation"/>.
/// </summary>
/// <remarks>
/// a = (sum x_i sqrt(a_i))² and b = sum x_i b_i. Like the cubic equations of the library it uses 1 K and 1 mol/m³ as reducing
/// state, so tau is 1/T and delta is the density. The ideal gas has a constant heat capacity of 5/2·R at constant volume.
/// The constants are round numbers in the size of those of light hydrocarbons, not published values.
/// </remarks>
/// <param name="components">Indices of the substances in the mixture.</param>
internal sealed class VanDerWaalsMixture(params int[] components) : IMixtureEquation
{
    public const double GasConstant = 8.31446261815324;

    /// <summary>Attraction a_i in Pa·m⁶/mol², covolume b_i in m³/mol and molar mass in kg/mol.</summary>
    private static readonly (string Name, double A, double B, double MolarMass)[] s_substances =
        [("Light", 0.23, 4.3e-5, 0.016), ("Medium", 0.56, 6.5e-5, 0.030), ("Heavy", 0.94, 9.0e-5, 0.044)];

    /// <summary>The mixture of all three substances.</summary>
    public VanDerWaalsMixture()
        : this(0, 1, 2)
    {
    }

    public ImmutableArray<MixtureComponent> Components { get; } =
        [.. components.Select(i => Describe(s_substances[i]))];

    public IMixtureAtComposition At(Composition composition) => new Fixed(components, composition);

    public IMixtureEquation Among(IReadOnlyList<int> subset) =>
        new VanDerWaalsMixture([.. subset.Select(i => components[i])]);

    public static double AttractionOf(int substance) => s_substances[substance].A;

    public static double CovolumeOf(int substance) => s_substances[substance].B;

    /// <summary>The critical point follows from the equation: v = 3b, T = 8a/(27·b·R) and p = a/(27·b²).</summary>
    private static MixtureComponent Describe((string Name, double A, double B, double MolarMass) substance) => new()
    {
        Name = substance.Name,
        MolarMass = substance.MolarMass,
        CriticalTemperature = 8 * substance.A / (27 * substance.B * GasConstant),
        CriticalPressure = substance.A / (27 * substance.B * substance.B),
        CriticalDensity = 1 / (3 * substance.B),
        // From equal areas in the p-v diagram: p(0.7·T_c) / p_c of this equation is 0.20045.
        AcentricFactor = -0.302,
    };

    private sealed class Fixed : IMixtureAtComposition
    {
        private readonly int[] _substances;
        private readonly double _sqrtA;
        private readonly double _b;

        public Fixed(int[] substances, Composition composition)
        {
            _substances = substances;
            Composition = composition;
            _sqrtA = composition.Average(i => Math.Sqrt(A(i)));
            _b = composition.Average(B);

            double mixing = composition.Average(i => composition[i] > 0 ? Math.Log(composition[i]) : 0);
            Equation = new EquationOfState(
                new HelmholtzEnergy([new LeadTerm(mixing, 0), new LogTauTerm(2.5)]),
                new HelmholtzEnergy([new ResidualTerm(_sqrtA * _sqrtA / GasConstant, _b)]),
                GasConstant,
                composition.Average(i => s_substances[substances[i]].MolarMass),
                reducingTemperature: 1,
                reducingDensity: 1);
        }

        public Composition Composition { get; }

        private double A(int component) => AttractionOf(_substances[component]);

        private double B(int component) => CovolumeOf(_substances[component]);

        public EquationOfState Equation { get; }

        public MixtureLimits Limits => new(50, 1500, 1, 1e8);

        public double HighestDensity => 0.99 / _b;

        public double DensityBetweenGasAndLiquid => 1 / (3 * _b);

        public SpinodalStart SpinodalStart => new(
            Tau: 0.66 * 27 * _b * GasConstant / (8 * _sqrtA * _sqrtA),
            Delta: 0.5 / (3 * _b),
            HighestDelta: HighestDensity,
            HighestTau: 1 / Limits.MinimumTemperature);

        public ReducingState ReducingStateWith(CompositionOrder order) =>
            ReducingState.Constant(temperature: 1, density: 1, Composition.Count);

        public MixtureResidual ResidualAt(double tau, double delta, CompositionOrder order)
        {
            int count = Composition.Count;
            var first = new HelmholtzDerivatives[count];
            var second = new HelmholtzDerivatives[count, count];
            var third = new HelmholtzDerivatives[count, count, count];
            for (int i = 0; i < count; i++)
            {
                double bi = B(i);
                first[i] = Derivative(1, bi, 2 * Math.Sqrt(A(i)) * _sqrtA, tau, delta);
                for (int j = 0; j < count; j++)
                {
                    double bij = bi * B(j);
                    second[i, j] = Derivative(2, bij, 2 * Math.Sqrt(A(i) * A(j)), tau, delta);
                    for (int k = 0; k < count; k++)
                    {
                        third[i, j, k] = Derivative(3, bij * B(k), 0, tau, delta);
                    }
                }
            }

            return new MixtureResidual(
                Equation.ResidualDerivatives(tau, delta),
                order >= CompositionOrder.First ? first : null,
                order >= CompositionOrder.Second ? second : null,
                order >= CompositionOrder.Third ? third : null);
        }

        public double IdealGasShareOf(int component, double temperature, double density) =>
            Math.Log(density) - 2.5 * Math.Log(temperature) + Math.Log(Composition[component]);

        public ImmutableArray<double>? SolveForDensities(double temperature, double pressure)
        {
            double a = _sqrtA * _sqrtA;
            double[] roots = RealRoots.OfCubic(-a * _b, a, -(GasConstant * temperature + pressure * _b), pressure);
            return [.. roots.Where(density => density > 0 && density < 1 / _b)];
        }

        /// <summary>
        /// A derivative by one, two or three mole fractions: (n-1)!·bProduct·delta^n/(1 - b·delta)^n - attraction·delta·tau/R.
        /// </summary>
        private HelmholtzDerivatives Derivative(int n, double bProduct, double attraction, double tau, double delta)
        {
            // With u = delta/(1 - b·delta), du/ddelta = 1/(1 - b·delta)² = (1 + b·u)². So d(u^n)/ddelta = n·u^(n-1)·(1 + b·u)².
            double factor = bProduct * (n == 3 ? 2 : 1);
            double free = 1 / (1 - _b * delta);
            double u = delta * free;
            double slope = free * free;
            double perR = attraction / GasConstant;
            return new HelmholtzDerivatives
            {
                Value = factor * Math.Pow(u, n) - perR * delta * tau,
                Delta = factor * n * Math.Pow(u, n - 1) * slope - perR * tau,
                Tau = -perR * delta,
                DeltaTau = -perR,
                DeltaDelta = factor * n * slope * ((n == 1 ? 0 : (n - 1) * Math.Pow(u, n - 2) * slope)
                                                   + 2 * _b * Math.Pow(u, n - 1) * free),
            };
        }
    }

    /// <summary>-ln(1 - b·delta) - aPerR·delta·tau.</summary>
    private sealed class ResidualTerm(double aPerR, double b) : IHelmholtzTerm
    {
        public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
        {
            double inverse = b / (1 - b * delta);
            sum.Value += -Math.Log(1 - b * delta) - aPerR * delta * tau;
            sum.Delta += inverse - aPerR * tau;
            sum.Tau -= aPerR * delta;
            sum.DeltaTau -= aPerR;
            sum.DeltaDelta += inverse * inverse;
            sum.DeltaDeltaDelta += 2 * Math.Pow(inverse, 3);
            sum.DeltaDeltaDeltaDelta += 6 * Math.Pow(inverse, 4);
        }
    }
}

/// <summary>Reads the derivatives that <see cref="EquationOfState.ResidualAt"/> multiplies by powers of tau and delta.</summary>
internal static class ReducedEquation
{
    public static HelmholtzDerivatives ResidualDerivatives(this EquationOfState equation, double tau, double delta)
    {
        HelmholtzDerivatives multiplied = equation.ResidualAt(
            equation.ReducingTemperature / tau, delta * equation.ReducingDensity);
        return multiplied.MultipliedByPowersOf(1 / tau, 1 / delta);
    }
}
