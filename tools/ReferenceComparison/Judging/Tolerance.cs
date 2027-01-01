namespace ReferenceComparison.Judging;

/// <summary>How far two answers may be apart.</summary>
/// <param name="Relative">Largest allowed difference relative to the size of the value.</param>
/// <param name="NaturalSize">
/// The size that a value close to zero is measured against. Used only for quantities whose zero is arbitrary, such as
/// enthalpy: there a relative difference means nothing near zero. It is 0 for all other quantities.
/// </param>
internal readonly record struct Tolerance(double Relative, double NaturalSize = 0)
{
    /// <summary>For numbers that are only labels, such as the phase.</summary>
    public static readonly Tolerance Exact = new(0);

    public bool IsExact => Relative == 0;

    /// <summary>The difference in units of the allowed difference; up to 1 is accepted.</summary>
    public double Severity(double reference, double value)
    {
        double difference = Math.Abs(value - reference);
        double allowed = Relative * Math.Max(Math.Abs(reference), NaturalSize);
        return difference == 0 ? 0 : difference / allowed;
    }
}
