using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures;

namespace CoolPropSharp.Cubics;

/// <summary>
/// The residual Helmholtz energy of a cubic equation: I. H. Bell and A. Jäger, J. Res. Natl. Inst. Stand. Technol. 121 (2016)
/// 238.
/// </summary>
/// <remarks>
/// <para>
/// alphar = -ln(1 - (b - c)·rho) - a/(R·T)·ln[(1 + (Delta1·b + c)·rho) / (1 + (Delta2·b + c)·rho)] / ((Delta1 - Delta2)·b)
/// </para>
/// <para>
/// The first term is the repulsion. The second one is the product of a function of temperature, the attraction, and a function
/// of density. So derivatives with respect to tau and delta can be calculated separately.
/// </para>
/// </remarks>
internal sealed class CubicResidual : IHelmholtzTerm
{
    private readonly CubicMixtureEquation _equation;
    private readonly Composition _composition;

    /// <summary>
    /// The last attraction that was calculated. A search for a density asks for the same temperature many times. The object
    /// is replaced as a whole, so that several threads can use this one.
    /// </summary>
    private AttractionAtTau? _lastAttraction;

    private readonly MixtureVolume _covolume;
    private readonly MixtureVolume _translation;

    // The volumes v in the logarithms ln(1 + v·rho) of the formula above.
    private readonly MixtureVolume _packing;
    private readonly MixtureVolume _numerator;
    private readonly MixtureVolume _denominator;

    /// <summary>(Delta1 - Delta2)·b.</summary>
    private readonly MixtureVolume _divisor;

    /// <param name="equation">The equation for the components.</param>
    /// <param name="composition">The composition of the mixture.</param>
    public CubicResidual(CubicMixtureEquation equation, Composition composition)
    {
        _equation = equation;
        _composition = composition;
        _covolume = equation.MixingRule.CovolumeOf(composition.AsSpan());
        _translation = MixtureVolume.Linear(composition.AsSpan(), i => equation.Fluids[i].Translation);

        CubicForm form = equation.Form;
        _packing = MixtureVolume.Combine(-1, _covolume, 1, _translation);
        _numerator = MixtureVolume.Combine(form.Delta1, _covolume, 1, _translation);
        _denominator = MixtureVolume.Combine(form.Delta2, _covolume, 1, _translation);
        _divisor = MixtureVolume.Combine(form.Delta1 - form.Delta2, _covolume, 0, _translation);
    }

    /// <summary>b in m³/mol.</summary>
    public double Covolume => _covolume.Value;

    /// <summary>c in m³/mol.</summary>
    public double Translation => _translation.Value;

    /// <inheritdoc/>
    /// <remarks>The same formula as in <see cref="At"/>, without the mole fractions, which makes it much faster.</remarks>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        double density = CubicMixtureEquation.ReducingDensity * delta;
        PowerSeries packing = PowerSeries.LogOfOnePlus(_packing.Value, density);
        PowerSeries weakening = 1 / _divisor.Value * (PowerSeries.LogOfOnePlus(_numerator.Value, density)
            - PowerSeries.LogOfOnePlus(_denominator.Value, density));

        Combination.Subtract(ref sum, packing);
        Combination.SubtractProduct(ref sum, ReducedAttractionAt(tau), weakening);
    }

    private PowerSeries ReducedAttractionAt(double tau)
    {
        AttractionAtTau? last = _lastAttraction;
        if (last?.Tau != tau)
        {
            _lastAttraction = last = new AttractionAtTau(
                tau, ReducedAttractionAt(tau, CompositionOrder.None).Value);
        }

        return last.Value;
    }

    /// <summary>a/(R·T).</summary>
    private CompositionSeries ReducedAttractionAt(double tau, CompositionOrder order)
    {
        PowerSeries perRt = 1 / (_equation.GasConstant * CubicMixtureEquation.ReducingTemperature)
            * PowerSeries.Variable(tau);
        return perRt * _equation.MixingRule.AttractionAt(tau, _composition.AsSpan(), order);
    }

    /// <summary>The residual Helmholtz energy with its derivatives with respect to mole fractions.</summary>
    /// <param name="tau">1 K / T.</param>
    /// <param name="delta">Density divided by 1 mol/m³.</param>
    /// <param name="order">The highest order with respect to mole fractions.</param>
    public MixtureResidual At(double tau, double delta, CompositionOrder order)
    {
        double density = CubicMixtureEquation.ReducingDensity * delta;
        CompositionSeries packing = _packing.LogOfOnePlusProductWith(density, order);
        CompositionSeries weakening = _divisor.Divide(
            _numerator.LogOfOnePlusProductWith(density, order) - _denominator.LogOfOnePlusProductWith(density, order));
        return new Combination(packing, ReducedAttractionAt(tau, order), weakening).ToResidual();
    }

    /// <param name="Tau">1 K / T.</param>
    /// <param name="Value">a/(R·T) as a function of tau.</param>
    private sealed record AttractionAtTau(double Tau, PowerSeries Value);

    /// <summary>
    /// The sum alphar = -packing(delta) - attraction(tau)·weakening(delta), differentiated with respect to everything.
    /// </summary>
    private readonly struct Combination(
        CompositionSeries packing, CompositionSeries attraction, CompositionSeries weakening)
    {
        public MixtureResidual ToResidual()
        {
            int n = packing.ComponentCount;
            CompositionOrder order = packing.Order;
            return new MixtureResidual(
                Total(),
                order >= CompositionOrder.First ? FirstDerivatives(n) : null,
                order >= CompositionOrder.Second ? SecondDerivatives(n) : null,
                order >= CompositionOrder.Third ? ThirdDerivatives(n) : null);
        }

        private HelmholtzDerivatives Total()
        {
            var sum = new HelmholtzDerivatives();
            Subtract(ref sum, packing.Value);
            SubtractProduct(ref sum, attraction.Value, weakening.Value);
            return sum;
        }

        private HelmholtzDerivatives[] FirstDerivatives(int n)
        {
            var result = new HelmholtzDerivatives[n];
            for (int i = 0; i < n; i++)
            {
                Subtract(ref result[i], packing.First(i));
                SubtractProduct(ref result[i], attraction.First(i), weakening.Value);
                SubtractProduct(ref result[i], attraction.Value, weakening.First(i));
            }

            return result;
        }

        private HelmholtzDerivatives[,] SecondDerivatives(int n)
        {
            var result = new HelmholtzDerivatives[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = i; j < n; j++)
                {
                    ref HelmholtzDerivatives sum = ref result[i, j];
                    Subtract(ref sum, packing.Second(i, j));
                    SubtractProduct(ref sum, attraction.Second(i, j), weakening.Value);
                    SubtractProduct(ref sum, attraction.First(i), weakening.First(j));
                    SubtractProduct(ref sum, attraction.First(j), weakening.First(i));
                    SubtractProduct(ref sum, attraction.Value, weakening.Second(i, j));
                    result[j, i] = sum;
                }
            }

            return result;
        }

        private HelmholtzDerivatives[,,] ThirdDerivatives(int n)
        {
            var result = new HelmholtzDerivatives[n, n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = i; j < n; j++)
                {
                    for (int k = j; k < n; k++)
                    {
                        result[i, j, k] = result[i, k, j] = result[j, i, k] = result[j, k, i] = result[k, i, j] =
                            result[k, j, i] = ThirdDerivative(i, j, k);
                    }
                }
            }

            return result;
        }

        private HelmholtzDerivatives ThirdDerivative(int i, int j, int k)
        {
            var sum = new HelmholtzDerivatives();
            Subtract(ref sum, packing.Third(i, j, k));
            SubtractProduct(ref sum, attraction.Third(i, j, k), weakening.Value);
            SubtractProduct(ref sum, attraction.Second(i, j), weakening.First(k));
            SubtractProduct(ref sum, attraction.Second(i, k), weakening.First(j));
            SubtractProduct(ref sum, attraction.Second(j, k), weakening.First(i));
            SubtractProduct(ref sum, attraction.First(i), weakening.Second(j, k));
            SubtractProduct(ref sum, attraction.First(j), weakening.Second(i, k));
            SubtractProduct(ref sum, attraction.First(k), weakening.Second(i, j));
            SubtractProduct(ref sum, attraction.Value, weakening.Third(i, j, k));
            return sum;
        }

        /// <summary>Subtracts a function of delta with all its derivatives.</summary>
        public static void Subtract(ref HelmholtzDerivatives sum, in PowerSeries ofDelta)
        {
            sum.Value -= ofDelta.Derivative(0);
            sum.Delta -= ofDelta.Derivative(1);
            sum.DeltaDelta -= ofDelta.Derivative(2);
            sum.DeltaDeltaDelta -= ofDelta.Derivative(3);
            sum.DeltaDeltaDeltaDelta -= ofDelta.Derivative(4);
        }

        /// <summary>Subtracts the product of a function of tau and a function of delta with all its derivatives.</summary>
        public static void SubtractProduct(
            ref HelmholtzDerivatives sum, in PowerSeries ofTau, in PowerSeries ofDelta)
        {
            (double t0, double t1, double t2, double t3, double t4) = DerivativesOf(ofTau);
            (double d0, double d1, double d2, double d3, double d4) = DerivativesOf(ofDelta);

            sum.Value -= t0 * d0;

            sum.Delta -= t0 * d1;
            sum.Tau -= t1 * d0;

            sum.DeltaDelta -= t0 * d2;
            sum.DeltaTau -= t1 * d1;
            sum.TauTau -= t2 * d0;

            sum.DeltaDeltaDelta -= t0 * d3;
            sum.DeltaDeltaTau -= t1 * d2;
            sum.DeltaTauTau -= t2 * d1;
            sum.TauTauTau -= t3 * d0;

            sum.DeltaDeltaDeltaDelta -= t0 * d4;
            sum.DeltaDeltaDeltaTau -= t1 * d3;
            sum.DeltaDeltaTauTau -= t2 * d2;
            sum.DeltaTauTauTau -= t3 * d1;
            sum.TauTauTauTau -= t4 * d0;
        }

        private static (double, double, double, double, double) DerivativesOf(in PowerSeries series) => (
            series.Derivative(0), series.Derivative(1), series.Derivative(2), series.Derivative(3), series.Derivative(4));
    }
}
