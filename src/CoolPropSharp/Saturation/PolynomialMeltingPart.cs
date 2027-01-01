namespace CoolPropSharp.Saturation;

/// <summary>What the powers in a <see cref="PolynomialMeltingPart"/> are taken of.</summary>
internal enum MeltingVariable
{
    /// <summary>p = p0 (1 + sum a_i ((T / T0)^t_i - 1)). Called "polynomial_in_Tr" in the data files.</summary>
    ReducedTemperature,

    /// <summary>p = p0 (1 + sum a_i (T / T0 - 1)^t_i). Called "polynomial_in_Theta" in the data files.</summary>
    DistanceFromReference,
}

/// <summary>A melting equation with several power terms, each of which vanishes at the reference point.</summary>
internal sealed class PolynomialMeltingPart : MeltingLinePart
{
    private readonly MeltingVariable _variable;
    private readonly double _referenceTemperature;
    private readonly double _referencePressure;
    private readonly double[] _coefficients;
    private readonly double[] _exponents;

    /// <param name="variable">What the powers are taken of.</param>
    /// <param name="referenceTemperature">T0 in K.</param>
    /// <param name="referencePressure">p0 in Pa.</param>
    /// <param name="coefficients">a1, a2, ...</param>
    /// <param name="exponents">t1, t2, ...</param>
    /// <param name="startTemperature">Temperature in K at the end with the lower pressure.</param>
    /// <param name="endTemperature">Temperature in K at the end with the higher pressure.</param>
    public PolynomialMeltingPart(
        MeltingVariable variable,
        double referenceTemperature,
        double referencePressure,
        double[] coefficients,
        double[] exponents,
        double startTemperature,
        double endTemperature)
        : base(startTemperature, endTemperature)
    {
        if (coefficients.Length != exponents.Length)
        {
            throw new ArgumentException(
                $"{coefficients.Length} coefficients do not match {exponents.Length} exponents.", nameof(exponents));
        }

        _variable = variable;
        _referenceTemperature = referenceTemperature;
        _referencePressure = referencePressure;
        _coefficients = coefficients;
        _exponents = exponents;
    }

    /// <inheritdoc/>
    public override double PressureAt(double temperature)
    {
        double reduced = temperature / _referenceTemperature;
        double sum = 0;
        for (int i = 0; i < _coefficients.Length; i++)
        {
            double term = _variable == MeltingVariable.ReducedTemperature
                ? Math.Pow(reduced, _exponents[i]) - 1
                : Math.Pow(reduced - 1, _exponents[i]);
            sum += _coefficients[i] * term;
        }

        return _referencePressure * (1 + sum);
    }
}
