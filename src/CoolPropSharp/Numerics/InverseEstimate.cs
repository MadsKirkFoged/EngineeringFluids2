namespace CoolPropSharp.Numerics;

/// <summary>
/// Estimates the x that belongs to a y, for a curve that only rises or only falls. The estimate is the polynomial x(y) of third
/// degree that has the right values and slopes at both ends of the curve. A search that starts from it needs few steps.
/// </summary>
internal readonly struct InverseEstimate
{
    private readonly CurvePoint _start;
    private readonly double _width;
    private readonly double _height;

    // How far x would go along the slope of an end while y passes the whole height.
    private readonly double _tangentAtStart;
    private readonly double _tangentAtEnd;

    /// <param name="start">The end of the curve with the lower x.</param>
    /// <param name="slopeAtStart">dy/dx there.</param>
    /// <param name="end">The end with the higher x.</param>
    /// <param name="slopeAtEnd">dy/dx there.</param>
    public InverseEstimate(CurvePoint start, double slopeAtStart, CurvePoint end, double slopeAtEnd)
    {
        _start = start;
        _width = end.X - start.X;
        _height = end.Y - start.Y;
        _tangentAtStart = _height / slopeAtStart;
        _tangentAtEnd = _height / slopeAtEnd;
    }

    /// <summary>
    /// Returns the estimate. It always lies between the ends if y does. If the slope vanishes at an end, or is so small that the
    /// polynomial leaves the range, a straight line has to do.
    /// </summary>
    public double At(double y)
    {
        double part = (y - _start.Y) / _height;
        double rest = 1 - part;
        double distance = part * part * (3 - 2 * part) * _width + part * rest * (rest * _tangentAtStart - part * _tangentAtEnd);
        return distance >= 0 && distance <= _width ? _start.X + distance : _start.X + part * _width;
    }
}
