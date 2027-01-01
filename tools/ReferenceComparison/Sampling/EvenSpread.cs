namespace ReferenceComparison.Sampling;

/// <summary>
/// Pairs of numbers in [0, 1) that fill the unit square evenly, without clusters or gaps, however many are drawn.
/// The same name always gives the same pairs, so a run can be repeated. Another seed in the name gives other pairs.
/// </summary>
/// <remarks>
/// This is the R2 sequence of M. Roberts, "The Unreasonable Effectiveness of Quasirandom Sequences" (2018). It steps
/// through the square by powers of the "plastic number", the root of x^3 = x + 1.
/// </remarks>
internal sealed class EvenSpread
{
    private const double PlasticNumber = 1.324717957244746;
    private const double FirstStep = 1 / PlasticNumber;
    private const double SecondStep = 1 / (PlasticNumber * PlasticNumber);

    private double _first;
    private double _second;

    /// <param name="name">Decides where the sequence starts, so that every fluid gets its own points.</param>
    public EvenSpread(string name)
    {
        uint seed = StableHash(name);
        _first = (seed & 0xFFFF) / 65_536.0;
        _second = (seed >> 16) / 65_536.0;
    }

    public (double First, double Second) Next()
    {
        _first = (_first + FirstStep) % 1;
        _second = (_second + SecondStep) % 1;
        return (_first, _second);
    }

    /// <summary>FNV-1a. The hash built into .NET changes from one process to the next.</summary>
    private static uint StableHash(string text)
    {
        const uint OffsetBasis = 2_166_136_261;
        const uint Prime = 16_777_619;
        return text.Aggregate(OffsetBasis, (hash, character) => (hash ^ character) * Prime);
    }
}
