using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// A phase that might form, as a point on the surface whose minima are wanted.
/// </summary>
/// <remarks>
/// With amounts W_i that need not add up to 1, the function tm = 1 + sum W_i·(ln W_i + ln phi_i - d_i - 1) has the same
/// minima as the distance, with d_i = ln(f_i / p) of the mixture. It has no side condition.
/// </remarks>
internal sealed class TrialPoint(double[] amounts, UniformPhase phase, double[] reference) : ISmoothPoint
{
    private const double Converged = 1e-9;

    /// <summary>
    /// The curvature of a minimum with steep walls. An ideal gas has 1 in every direction, and at the limit of stability one
    /// is 0.
    /// </summary>
    private const double FirmCurvature = 0.5;

    /// <summary>The point of a phase at the lowest place among all amounts with its composition.</summary>
    /// <param name="phase">The phase.</param>
    /// <param name="reference">ln(f_i / p) of the mixture.</param>
    public static TrialPoint Of(UniformPhase phase, double[] reference)
    {
        double amount = Math.Exp(-StabilityTest.DistanceOf(phase, reference));
        return new TrialPoint([.. phase.Composition.Select(fraction => amount * fraction)], phase, reference);
    }

    public UniformPhase Phase => phase;

    public double[] Position => amounts;

    public double Value => 1 + amounts.Select((amount, i) => amount * (Gradient[i] - 1)).Sum();

    public double[] Gradient { get; } =
        [.. phase.LogCoefficients.Select((coefficient, i) => Math.Log(amounts[i]) + coefficient - reference[i])];

    public double[,] Hessian
    {
        get
        {
            double sum = amounts.Sum();
            var hessian = (double[,])phase.LogCoefficientPerAmount.Clone();
            for (int i = 0; i < amounts.Length; i++)
            {
                for (int j = 0; j < amounts.Length; j++)
                {
                    hessian[i, j] = hessian[i, j] / sum + (i == j ? 1 / amounts[i] : 0);
                }
            }

            return hessian;
        }
    }

    public double[] Scale { get; } = [.. amounts.Select(Math.Sqrt)];

    public bool IsMinimum => Gradient.Zip(Scale, (slope, scale) => Math.Abs(slope * scale)).Max() < Converged;

    /// <summary>
    /// Whether the surface cannot come down to zero in the neighbourhood, so that the next minimum is no better phase.
    /// </summary>
    /// <remarks>
    /// If ln phi_i did not change, the amount W_i would go to W_i·exp(-slope), and the surface would fall by
    /// W_i·(exp(-slope) - 1 + slope). For a small slope this is a parabola. But a component of which there is only a trace can
    /// have a large slope: then it wants to dissolve in this phase, and the way to the minimum is long. The reserve is for the change
    /// of ln phi_i.
    /// </remarks>
    public bool StaysAboveZero
    {
        get
        {
            const double Reserve = 10;
            double fall = amounts.Zip(Gradient, (amount, slope) => amount * (Math.Exp(-slope) - 1 + slope)).Sum();
            return Reserve * fall / FirmCurvature < Value && IsFirm;
        }
    }

    /// <summary>Whether the surface is bent upwards in every direction, and not only a little.</summary>
    public bool IsFirm => ScaledCurvature is var curvature
        && curvature.Cast<double>().All(double.IsFinite)
        && SymmetricEigensystem.Of(curvature) is var axes
        && axes.Values[axes.Smallest] > FirmCurvature;

    /// <summary>The second derivatives in the units of <see cref="Scale"/>.</summary>
    public double[,] ScaledCurvature
    {
        get
        {
            double[,] curvature = Hessian;
            for (int i = 0; i < amounts.Length; i++)
            {
                for (int j = 0; j < amounts.Length; j++)
                {
                    curvature[i, j] *= Scale[i] * Scale[j];
                }
            }

            return curvature;
        }
    }
}
