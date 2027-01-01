using System.Collections.Immutable;

namespace CoolPropSharp.Data;

/// <summary>What is known about the borders of the solid of a fluid, beyond what its own data file says.</summary>
/// <param name="MeltingLine">Melting pressure curve, or null when there is no other than that of the fluid file.</param>
/// <param name="SublimationLine">Pressure of the vapour over the solid, or null when it is not known.</param>
internal sealed record SolidLinesData(MeltingLineData? MeltingLine, SublimationLineData? SublimationLine);

/// <summary>The forms in which sublimation pressures are published. T0 and p0 are the reference point.</summary>
internal enum SublimationForm
{
    /// <summary>ln(p/p0) = a0 + a1/T + a2/T² + ... with T in K. Called "powers_of_inverse_T" in the data file.</summary>
    InverseTemperature,

    /// <summary>ln(p/p0) = (T0/T)·sum of a·(T/T0)^t. Called "powers_of_Tr" in the data file.</summary>
    ReducedTemperature,

    /// <summary>ln(p/p0) = (T0/T)·sum of a·(1 - T/T0)^t. Called "powers_of_distance" in the data file.</summary>
    DistanceFromReference,

    /// <summary>ln(p/p0) = sum of a·(1 - (T/T0)^t). Called "differences_of_powers" in the data file.</summary>
    DifferenceFromReference,
}

/// <summary>Sublimation pressure as a function of temperature, in one or more segments.</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
/// <param name="Segments">The segments in order of rising temperature, one for each kind of crystal.</param>
internal sealed record SublimationLineData(string Reference, ImmutableArray<SublimationSegmentData> Segments);

/// <summary>A part of a sublimation line.</summary>
/// <param name="Form">What the coefficients mean.</param>
/// <param name="ReferenceTemperature">T0 in K. It has no meaning for <see cref="SublimationForm.InverseTemperature"/>.</param>
/// <param name="ReferencePressure">p0 in Pa.</param>
/// <param name="Rows">The factors a and exponents t.</param>
/// <param name="MinimumTemperature">In K.</param>
/// <param name="MaximumTemperature">In K, for the last segment that of the triple point.</param>
internal sealed record SublimationSegmentData(
    SublimationForm Form,
    double ReferenceTemperature,
    double ReferencePressure,
    ImmutableArray<PowerCoefficients> Rows,
    double MinimumTemperature,
    double MaximumTemperature);
