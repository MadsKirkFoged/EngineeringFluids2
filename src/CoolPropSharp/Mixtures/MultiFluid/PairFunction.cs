namespace CoolPropSharp.Mixtures.MultiFluid;

/// <summary>
/// f(x, y) = x·y·(x + y) / (b·x + y), with which two mole fractions x and y enter the reducing state, and its derivatives.
/// </summary>
/// <remarks>
/// <para>
/// With q = (x + y) / (b·x + y) the function is x·y·q. The derivatives of q are short:
/// q_x = (1 - b·q) / (b·x + y) and q_y = (1 - q) / (b·x + y). Those of f follow from the product rule. Because q only depends
/// on the ratio of x and y, x·q_x + y·q_y = 0.
/// </para>
/// <para>
/// For x = y = 0 the value and the first derivatives are 0, which is their limit. The others have none and are not
/// numbers there.
/// </para>
/// </remarks>
internal readonly struct PairFunction
{
    private readonly double _x;
    private readonly double _y;
    private readonly double _b;
    private readonly double _denominator;
    private readonly double _q;
    private readonly double _qx;
    private readonly double _qy;

    private PairFunction(double x, double y, double b)
    {
        (_x, _y, _b) = (x, y, b);
        _denominator = b * x + y;
        bool bothAreAbsent = x == 0 && y == 0;
        _q = bothAreAbsent ? 1 : (x + y) / _denominator;
        _qx = bothAreAbsent ? 0 : (1 - b * _q) / _denominator;
        _qy = bothAreAbsent ? 0 : (1 - _q) / _denominator;
    }

    /// <param name="x">Mole fraction of the first component.</param>
    /// <param name="y">Mole fraction of the second component.</param>
    /// <param name="b">beta².</param>
    public static PairFunction At(double x, double y, double b) => new(x, y, b);

    public double Value => _x * _y * _q;

    /// <summary>The derivatives by x and by y.</summary>
    public (double X, double Y) First => (_y * (_q + _x * _qx), _x * (_q + _y * _qy));

    public (double XX, double XY, double YY) Second
    {
        get
        {
            double qxx = -2 * _b * _qx / _denominator;
            double qxy = -(_b * _qy + _qx) / _denominator;
            double qyy = -2 * _qy / _denominator;
            return (
                _y * (2 * _qx + _x * qxx),
                _q + _x * _y * qxy,
                _x * (2 * _qy + _y * qyy));
        }
    }

    public (double XXX, double XXY, double XYY, double YYY) Third
    {
        get
        {
            double factor = 6 * _b * (_b - 1) / Math.Pow(_denominator, 4);
            return (
                factor * _y * _y * _y,
                -factor * _x * _y * _y,
                factor * _x * _x * _y,
                -factor * _x * _x * _x);
        }
    }
}
