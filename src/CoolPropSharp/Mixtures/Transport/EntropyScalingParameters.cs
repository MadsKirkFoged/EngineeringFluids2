using System.Collections.Immutable;
using CoolPropSharp.Transport;

namespace CoolPropSharp.Mixtures.Transport;

/// <summary>What entropy scaling needs to know about a fluid for its viscosity.</summary>
/// <param name="Curve">The curve of ln(1 + scaled viscosity).</param>
/// <param name="Molecule">Gives the viscosity of the dilute gas.</param>
internal sealed record EntropyViscosityParameters(EntropyCurve Curve, Molecule Molecule);

/// <summary>What entropy scaling needs to know about a fluid for its thermal conductivity.</summary>
/// <param name="Curve">The curve of the scaled conductivity.</param>
/// <param name="DiluteGas">Factors of T^0 to T^4 in W/(m·K) for the dilute gas.</param>
/// <param name="LowestTemperature">In K. The factors were fitted from here on.</param>
/// <param name="HighestTemperature">In K. The factors were fitted up to here.</param>
/// <param name="Critical">Parameters of the enhancement near the critical point, or null when there are none.</param>
internal sealed record EntropyConductivityParameters(
    EntropyCurve Curve,
    ImmutableArray<double> DiluteGas,
    double LowestTemperature,
    double HighestTemperature,
    EntropyCriticalParameters? Critical);

/// <summary>Parameters of the enhancement of the conductivity near the critical point.</summary>
/// <param name="CorrelationLength">Amplitude phi_0 of the correlation length in m.</param>
/// <param name="CompressibilityAmplitude">Gamma.</param>
/// <param name="CutoffWaveNumber">q_D in 1/m.</param>
/// <param name="ReferenceTemperature">In K. There the critical point has no influence any more.</param>
internal sealed record EntropyCriticalParameters(
    double CorrelationLength, double CompressibilityAmplitude, double CutoffWaveNumber, double ReferenceTemperature);
