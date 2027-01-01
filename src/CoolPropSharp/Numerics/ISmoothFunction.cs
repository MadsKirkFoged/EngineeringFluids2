namespace CoolPropSharp.Numerics;

/// <summary>A function of one variable with its first three derivatives, for a search that follows the curve.</summary>
/// <remarks>
/// The compiler merges a structure that implements it into the search. A delegate is a call at every step instead, which matters
/// for functions that take less than a tenth of a microsecond.
/// </remarks>
internal interface ISmoothFunction
{
    /// <summary>Returns the value and the derivatives. Halley's method does not look at the third one.</summary>
    (double Value, double First, double Second, double Third) At(double x);
}
