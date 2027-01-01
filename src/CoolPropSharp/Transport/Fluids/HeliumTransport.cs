using System.Collections.Immutable;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Numerics;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>Viscosity and thermal conductivity of helium.</summary>
internal static class HeliumTransport
{
    /// <summary>Four functions of temperature: factors of 1/x, 1, x, x² and x³ with x = ln(T/K).</summary>
    private sealed record ViscosityCoefficients(
        ImmutableArray<double> Dilute, ImmutableArray<double> B, ImmutableArray<double> C, ImmutableArray<double> D)
    {
        public static ViscosityCoefficients Read()
        {
            DataNode file = CoefficientFile.Read("helium-viscosity");
            return new(file.Numbers("dilute"), file.Numbers("B"), file.Numbers("C"), file.Numbers("D"));
        }
    }

    private static readonly ViscosityCoefficients s_viscosity = ViscosityCoefficients.Read();

    // Between these temperatures in K, the report takes an average of two equations for the dilute gas.
    private const double EndOfSteward = 100;
    private const double StartOfMaitlandAndSmith = 110;

    /// <summary>
    /// Returns the viscosity in Pa·s after V. D. Arp, R. D. McCarty and D. G. Friend, NIST Technical Note 1334 (1998).
    /// </summary>
    /// <remarks>
    /// The dilute gas follows W. G. Steward in the cold, and G. C. Maitland and E. B. Smith when it is warm. Steward's equations
    /// give the contribution of the density everywhere. The original changes from one to the other in a jump of 2 % at
    /// 100 K: see 04-16.7 in docs/DIFFERENCES.md.
    /// </remarks>
    public static double Viscosity(TransportState state)
    {
        double temperature = state.Temperature;
        double x = Log(Min(temperature, 300));
        double density = state.MassDensity / 1000;

        double logarithmOfSteward = At(s_viscosity.Dilute);
        double excess = density * Polynomial.At(
            density, At(s_viscosity.B), At(s_viscosity.C), At(s_viscosity.D));

        double micropoise = Exp(logarithmOfSteward + excess);
        if (temperature > EndOfSteward)
        {
            double steward = Exp(logarithmOfSteward);
            micropoise += WeightOfMaitlandAndSmith(temperature) * (MaitlandAndSmith(temperature) - steward);
        }

        return micropoise * 1e-7;

        double At(ImmutableArray<double> coefficients) => Polynomial.At(x, coefficients.AsSpan()) / x;
    }

    /// <summary>
    /// The report only says "a linear average" between 100 and 110 K. That the weight grows with the temperature is our reading: in
    /// this way the viscosity has no jump at either end.
    /// </summary>
    private static double WeightOfMaitlandAndSmith(double temperature) =>
        Min(1, (temperature - EndOfSteward) / (StartOfMaitlandAndSmith - EndOfSteward));

    /// <summary>The viscosity of the dilute gas in µP.</summary>
    private static double MaitlandAndSmith(double temperature) => 196 * Pow(temperature, 0.71938)
        * Exp(12.451 / temperature - 295.67 / (temperature * temperature) - 4.1249);

    /// <summary>
    /// Returns the thermal conductivity in W/(m·K) after B. A. Hands and V. D. Arp, Cryogenics 21 (1981) 697.
    /// </summary>
    /// <param name="viscosity">Viscosity of the state in Pa·s.</param>
    /// <param name="state">The state.</param>
    public static double Conductivity(double viscosity, TransportState state)
    {
        double temperature = state.Temperature;
        double density = state.MassDensity;

        double dilute = 2.7870034e-3 * Pow(temperature, 0.7034007057) * Exp(Polynomial.At(
            1 / temperature, 0, 3.739232544, -26.20316969, 59.82252246, -49.26397634));

        double u = Cbrt(temperature);
        double linear = 1.862970530e-4 - 7.275964435e-7 * temperature - 1.427549651e-4 * u + 3.290833592e-5 * u * u;
        double cubic = -5.213335363e-8 + 4.492659933e-8 * u - 5.924416513e-9 * u * u;
        double logarithmic = 7.087321137e-6 - 6.013335678e-6 * u + 8.067145814e-7 * u * u
            + 3.995125013e-7 / temperature;
        double ofDensity = density * (
            linear + density * (logarithmic * Log(density / 68) + density * cubic));

        return dilute + ofDensity + HeliumCriticalEnhancement.At(viscosity, state);
    }
}
