using System.Collections.Immutable;
using CoolPropSharp.Numerics;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>
/// The equations that the formulations of the IAPWS (International Association for the Properties of Water and Steam)
/// for water and for heavy water have in common.
/// </summary>
/// <remarks>
/// They are products of three factors: mu0 for the dilute gas, mu1 for the density and mu2 for the enhancement near the
/// critical point. A bar over a symbol in the publications stands for division by the reference value.
/// </remarks>
internal sealed class IapwsFormulation
{
    /// <summary>T* in K.</summary>
    public required double ReferenceTemperature { get; init; }

    /// <summary>rho* in kg/m³.</summary>
    public required double ReferenceDensity { get; init; }

    /// <summary>p* in Pa.</summary>
    public required double ReferencePressure { get; init; }

    /// <summary>1/q_D for the viscosity in nm.</summary>
    public required double ViscosityCutoffLength { get; init; }

    /// <summary>
    /// Correlation length in nm below which the viscosity enhancement is calculated from a series, because the complete
    /// equation loses all its digits there.
    /// </summary>
    public required double ShortCorrelationLength { get; init; }

    /// <summary>1/q_D for the conductivity in nm.</summary>
    public required double ConductivityCutoffLength { get; init; }

    /// <summary>Amplitude Lambda of the conductivity enhancement.</summary>
    public required double ConductivityAmplitude { get; init; }

    /// <summary>T/T*</summary>
    public double ReducedTemperature(TransportState state) => state.Temperature / ReferenceTemperature;

    /// <summary>rho/rho*</summary>
    public double ReducedDensity(TransportState state) => state.MassDensity / ReferenceDensity;

    /// <summary>
    /// The factor for the density, exp(rho·sum of H_ij·(1/T - 1)^i·(rho - 1)^j) with reduced temperature and density.
    /// </summary>
    /// <param name="table">The coefficients H_ij. Each element of the outer list belongs to one power i.</param>
    /// <param name="state">The state.</param>
    public double DensityFactor(ImmutableArray<ImmutableArray<double>> table, TransportState state) =>
        DensityFactor(table, ReducedTemperature(state), ReducedDensity(state));

    /// <inheritdoc cref="DensityFactor(ImmutableArray{ImmutableArray{double}}, TransportState)"/>
    public static double DensityFactor(
        ImmutableArray<ImmutableArray<double>> table, double reducedTemperature, double reducedDensity)
    {
        double sum = 0;
        for (int i = table.Length - 1; i >= 0; i--)
        {
            sum = sum * (1 / reducedTemperature - 1)
                + Polynomial.At(reducedDensity - 1, table[i].AsSpan());
        }

        return Exp(reducedDensity * sum);
    }

    /// <summary>The factor mu2 by which the critical region increases the viscosity.</summary>
    public double ViscosityEnhancement(TransportState state)
    {
        const double ExponentOfViscosity = 0.068;
        const double CriticalWaveNumber = 1 / 1.9;

        double length = CorrelationLength(ExcessSusceptibility(state));
        double c = CriticalWaveNumber * length;
        double d = length / ViscosityCutoffLength;
        return Exp(ExponentOfViscosity * (length <= ShortCorrelationLength ? SeriesOfY(c, d) : CompleteY(c, d)));
    }

    /// <summary>The reduced conductivity lambda2 that the critical region adds.</summary>
    /// <param name="reducedViscosity">Viscosity including its own enhancement, in µPa·s.</param>
    /// <param name="state">The state.</param>
    public double ConductivityEnhancement(double reducedViscosity, TransportState state) => ConductivityEnhancement(
        new ReducedFluctuations
        {
            Temperature = ReducedTemperature(state),
            Density = ReducedDensity(state),
            Susceptibility = ExcessSusceptibility(state),
            HeatCapacity = state.Uniform.IsobaricHeatCapacity / state.Fluid.GasConstant,
            HeatCapacityRatio = state.Uniform.IsobaricHeatCapacity / state.Uniform.IsochoricHeatCapacity,
            Viscosity = reducedViscosity,
        });

    /// <summary>
    /// The same from numbers without unit. The industrial formulation of water calculates them in its own way.
    /// </summary>
    public double ConductivityEnhancement(ReducedFluctuations state)
    {
        const double SmallestLength = 1.2e-7;

        double y = CorrelationLength(state.Susceptibility) / ConductivityCutoffLength;
        if (y < SmallestLength)
        {
            return 0;
        }

        double z = CriticalEnhancement.Crossover(y, state.HeatCapacityRatio, state.Density) / y;
        return ConductivityAmplitude * state.Density * state.HeatCapacity * state.Temperature / state.Viscosity * z;
    }

    /// <summary>Reads a table of coefficients H_ij.</summary>
    public static ImmutableArray<ImmutableArray<double>> ReadTable(string file, string name) =>
        CoefficientFile.Read(file).Table(name);

    private double ExcessSusceptibility(TransportState state) => CriticalEnhancement.ExcessSusceptibility(
        state, ReferencePressure, ReferenceDensity / state.Fluid.MolarMass, 1.5 * ReferenceTemperature);

    /// <summary>Size in nm of the regions with equal density. It is infinite at the critical point.</summary>
    /// <param name="susceptibility">The excess susceptibility without unit. It is negative far from this point.</param>
    private static double CorrelationLength(double susceptibility)
    {
        const double Amplitude = 0.13;
        const double SusceptibilityAmplitude = 0.06;
        const double Exponent = 0.630 / 1.239;

        return susceptibility > 0 ? Amplitude * Pow(susceptibility / SusceptibilityAmplitude, Exponent) : 0;
    }

    /// <summary>The crossover function Y for a short correlation length.</summary>
    private static double SeriesOfY(double c, double d) =>
        c * Pow(d, 5) / 5 * (1 - c + c * c - 765.0 / 504 * d * d);

    /// <summary>
    /// The crossover function Y. The variables c and d are the correlation length multiplied by the wave numbers q_C
    /// and q_D.
    /// </summary>
    private static double CompleteY(double c, double d)
    {
        double psi = Acos(1 / Sqrt(1 + d * d));
        double w = Sqrt(Abs((c - 1) / (c + 1))) * Tan(psi / 2);
        double l = c > 1 ? Log((1 + w) / (1 - w)) : 2 * Atan(w);
        return Sin(3 * psi) / 12
            - Sin(2 * psi) / (4 * c)
            + (1 - 1.25 * c * c) * Sin(psi) / (c * c)
            - ((1 - 1.5 * c * c) * psi - Pow(Abs(c * c - 1), 1.5) * l) / (c * c * c);
    }
}

/// <summary>What the enhancement of the conductivity near the critical point depends on. All numbers have no unit.</summary>
internal readonly record struct ReducedFluctuations
{
    /// <summary>T/T*</summary>
    public required double Temperature { get; init; }

    /// <summary>rho/rho*</summary>
    public required double Density { get; init; }

    /// <summary>The excess susceptibility of <see cref="CriticalEnhancement.ExcessSusceptibility"/>.</summary>
    public required double Susceptibility { get; init; }

    /// <summary>cp/R</summary>
    public required double HeatCapacity { get; init; }

    /// <summary>cp/cv</summary>
    public required double HeatCapacityRatio { get; init; }

    /// <summary>The viscosity divided by 1 µPa·s.</summary>
    public required double Viscosity { get; init; }
}
