using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Numerics;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>
/// Viscosity of the three xylenes. F. L. Cao et al., J. Phys. Chem. Ref. Data 45 (2016), for o-xylene and m-xylene; B.
/// Balogun et al., J. Phys. Chem. Ref. Data 44 (2015) 013103, for p-xylene.
/// </summary>
internal static class XyleneViscosity
{
    private static readonly OrthoOrMeta s_ortho = OrthoOrMeta.Read("o-Xylene");
    private static readonly OrthoOrMeta s_meta = OrthoOrMeta.Read("m-Xylene");
    private static readonly Para s_para = Para.Read();

    /// <summary>Returns the viscosity of o-xylene in Pa·s.</summary>
    public static double Ortho(TransportState state) => Sum(
        state, diluteFactor: 0.22225, criticalTemperature: 630.259, criticalDensity: 2684.5, s_ortho.Residual);

    /// <summary>Returns the viscosity of m-xylene in Pa·s.</summary>
    public static double Meta(TransportState state) => Sum(
        state, diluteFactor: 0.22115, criticalTemperature: 616.89, criticalDensity: 2665, s_meta.Residual);

    /// <summary>Returns the viscosity of p-xylene in Pa·s.</summary>
    public static double ParaXylene(TransportState state) => Sum(
        state, diluteFactor: 0.22005, criticalTemperature: 616.168, criticalDensity: 2693.92, s_para.Residual);

    /// <summary>
    /// The dilute gas and the part proportional to density are the same for all, except for a factor.
    /// </summary>
    private static double Sum(
        TransportState state,
        double diluteFactor,
        double criticalTemperature,
        double criticalDensity,
        Func<double, double, double> residual)
    {
        double temperature = state.Temperature;
        double collisionIntegral = Exp(Polynomial.At(1 / temperature, -1.4933, 473.2, -57033));
        double dilute = diluteFactor * Sqrt(temperature) / collisionIntegral;
        double initialDensity = Polynomial.At(1 / temperature, 13.2814, -10862.4, 1664060)
            * state.MolarDensity / 1000;
        return 1e-6 * (
            dilute + initialDensity
            + residual(temperature / criticalTemperature, state.MolarDensity / criticalDensity));
    }

    /// <summary>The higher-order term of o-xylene and m-xylene, with the names of the publication.</summary>
    private sealed record OrthoOrMeta(
        double D0, double E0, double K0, double N0,
        double D1, double N1,
        double E2, double N2, double K2,
        double D3, double E3, double N3,
        double D4, double N4)
    {
        public static OrthoOrMeta Read(string name)
        {
            DataNode row = CoefficientFile.Read("xylene-viscosity").Child(name);
            return new(
                row.Number("D0"), row.Number("E0"), row.Number("k0"), row.Number("n0"),
                row.Number("D1"), row.Number("n1"),
                row.Number("E2"), row.Number("n2"), row.Number("k2"),
                row.Number("D3"), row.Number("E3"), row.Number("n3"),
                row.Number("D4"), row.Number("n4"));
        }

        /// <param name="t">T/Tc</param>
        /// <param name="r">rho/rho_c</param>
        public double Residual(double t, double r) => Pow(r, 2.0 / 3) * Sqrt(t) * (
            (D0 + E0 / Pow(t, K0)) * Pow(r, N0)
            + D1 * Pow(r, N1)
            + E2 * Pow(r, N2) / Pow(t, K2)
            + (D3 * r + E3 * t) * Pow(r, N3)
            + D4 * Pow(r, N4));
    }

    /// <summary>The higher-order term of p-xylene.</summary>
    private sealed record Para(ImmutableArray<PowerCoefficients> S1, ImmutableArray<PowerCoefficients> S2)
    {
        public static Para Read()
        {
            DataNode row = CoefficientFile.Read("xylene-viscosity").Child("p-Xylene");
            return new(row.Child("s1").Powers("a", "n"), row.Child("s2").Powers("a", "n"));
        }

        /// <param name="t">T/Tc</param>
        /// <param name="r">rho/rho_c</param>
        public double Residual(double t, double r) => Pow(r, 2.0 / 3) * (S1.At(r) + S2.At(r) / Sqrt(t));
    }
}
