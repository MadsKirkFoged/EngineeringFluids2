using System.Numerics;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Saturation;

/// <summary>How the sum in a <see cref="PowerLawAncillary"/> leads to the property.</summary>
internal enum PowerLawForm
{
    /// <summary>y = y_r (1 + sum). Used for the density of the saturated liquid.</summary>
    Linear,

    /// <summary>y = y_r exp(sum). Used for the density of the saturated vapour.</summary>
    Exponential,

    /// <summary>y = y_r exp(sum T_r / T). Used for the saturation pressure and the density of the vapour.</summary>
    ExponentialOverTemperature,
}

/// <summary>
/// The usual ancillary equation for saturation pressure and density. It is built on
/// sum = n1 theta^t1 + n2 theta^t2 + ... with theta = 1 - T / T_r, which vanishes at the critical point.
/// </summary>
/// <remarks>
/// The form is that of W. Wagner and A. Pruss, J. Phys. Chem. Ref. Data 31 (2002) 387. Above T_r the equation has no
/// value.
/// </remarks>
internal sealed class PowerLawAncillary : AncillaryCurve
{
    private readonly PowerLawForm _form;
    private readonly double _reducingValue;
    private readonly double _reducingTemperature;
    private readonly double[] _coefficients;
    private readonly double[] _exponents;

    /// <summary>The values at the ends of the fit.</summary>
    private readonly double _lowestValue;
    private readonly double _highestValue;

    /// <param name="form">How the sum leads to the property.</param>
    /// <param name="reducingValue">y_r, in the unit of the property: Pa or mol/m3.</param>
    /// <param name="reducingTemperature">T_r in K.</param>
    /// <param name="coefficients">n1, n2, ...</param>
    /// <param name="exponents">t1, t2, ...</param>
    /// <param name="lowestTemperature">Lowest temperature of the fit in K.</param>
    /// <param name="highestTemperature">Highest temperature of the fit in K, not above T_r.</param>
    public PowerLawAncillary(
        PowerLawForm form,
        double reducingValue,
        double reducingTemperature,
        double[] coefficients,
        double[] exponents,
        double lowestTemperature,
        double highestTemperature)
        : base(lowestTemperature, highestTemperature)
    {
        if (coefficients.Length != exponents.Length)
        {
            throw new ArgumentException(
                $"{coefficients.Length} coefficients do not match {exponents.Length} exponents.", nameof(exponents));
        }

        _form = form;
        _reducingValue = reducingValue;
        _reducingTemperature = reducingTemperature;
        _coefficients = Column.Of(coefficients, value => value);
        _exponents = Column.Of(exponents, value => value);
        _lowestValue = Evaluate(lowestTemperature);
        _highestValue = Evaluate(highestTemperature);
    }

    /// <summary>T_r. The fit ends a tiny step below it, but the critical values are reached only here.</summary>
    public override double EndOfCurve => _reducingTemperature;

    /// <inheritdoc/>
    public override double SlopeAt(double temperature)
    {
        double theta = 1 - (temperature / _reducingTemperature);
        if (theta < 0)
        {
            return double.NaN;
        }

        // The derivative of the sum with respect to temperature. The derivative of theta is -1/T_r.
        double sumSlope = 0;
        for (int i = 0; i < _coefficients.Length; i++)
        {
            // Zeros fill up the last vector, see Column.
            sumSlope -= _coefficients[i] == 0
                ? 0
                : _coefficients[i] * _exponents[i] * Math.Pow(theta, _exponents[i] - 1) / _reducingTemperature;
        }

        return _form switch
        {
            PowerLawForm.Linear => _reducingValue * sumSlope,
            PowerLawForm.Exponential => Evaluate(temperature) * sumSlope,
            _ => Evaluate(temperature) * _reducingTemperature / temperature * (sumSlope - SumAt(theta) / temperature),
        };
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A pressure rises with temperature, and its logarithm is nearly a straight line over 1/T. So Newton's method needs few steps
    /// from the line between the ends of the fit.
    /// </remarks>
    public override double? QuickTemperatureAt(double value)
    {
        bool isPressure = _form == PowerLawForm.ExponentialOverTemperature && _lowestValue > 0;
        if (!isPressure || !(value > _lowestValue && value < _highestValue))
        {
            return null;
        }

        const double Tolerance = 1e-9; // of the logarithm before the last step
        double wanted = Math.Log(value / _reducingValue);
        double fraction = Math.Log(value / _lowestValue) / Math.Log(_highestValue / _lowestValue);
        double start = 1 / (1 / LowestTemperature + fraction * (1 / HighestTemperature - 1 / LowestTemperature));
        RisingRoot root = RisingFunction.FindRoot(
            temperature =>
            {
                double theta = 1 - (temperature / _reducingTemperature);
                (double sum, double slope) = SumAndSlopeAt(theta);
                double logarithm = _reducingTemperature / temperature * sum;
                return (logarithm - wanted, -(slope + logarithm) / temperature);
            },
            LowestTemperature,
            HighestTemperature,
            start,
            Tolerance);
        return root.Position == RootPosition.InRange ? root.X : null;
    }

    /// <inheritdoc/>
    protected override double Evaluate(double temperature)
    {
        double theta = 1 - (temperature / _reducingTemperature);
        if (theta < 0)
        {
            return double.NaN;
        }

        double sum = SumAt(theta);
        return _form switch
        {
            PowerLawForm.Linear => _reducingValue * (1 + sum),
            PowerLawForm.Exponential => _reducingValue * Math.Exp(sum),
            PowerLawForm.ExponentialOverTemperature =>
                _reducingValue * Math.Exp(_reducingTemperature / temperature * sum),
            _ => throw new InvalidOperationException($"Unknown form {_form}."),
        };
    }

    /// <summary>The sum and its derivative by theta, which is not a number where the curve ends.</summary>
    private (double Sum, double Slope) SumAndSlopeAt(double theta)
    {
        if (theta == 0)
        {
            return (0, double.NaN);
        }

        double logTheta = Math.Log(theta);
        Vector<double> sum = Vector<double>.Zero;
        Vector<double> slope = Vector<double>.Zero;
        for (int start = 0; start < _coefficients.Length; start += Vector<double>.Count)
        {
            var exponents = new Vector<double>(_exponents, start);
            Vector<double> summand = new Vector<double>(_coefficients, start) * Vector.Exp(exponents * logTheta);
            sum += summand;
            slope += exponents * summand;
        }

        return (Vector.Sum(sum), Vector.Sum(slope) / theta);
    }

    /// <summary>n1 theta^t1 + n2 theta^t2 + ... The processor calculates several powers at once, as exp(t·ln(theta)).</summary>
    private double SumAt(double theta)
    {
        if (theta == 0)
        {
            return 0; // All exponents in the data are positive.
        }

        double logTheta = Math.Log(theta);
        Vector<double> sum = Vector<double>.Zero;
        for (int start = 0; start < _coefficients.Length; start += Vector<double>.Count)
        {
            sum += new Vector<double>(_coefficients, start) * Vector.Exp(new Vector<double>(_exponents, start) * logTheta);
        }

        return Vector.Sum(sum);
    }
}
