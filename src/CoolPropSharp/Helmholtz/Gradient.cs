namespace CoolPropSharp.Helmholtz;

/// <summary>
/// How a property changes with the two variables that describe a state.
/// </summary>
/// <param name="X">Partial derivative with respect to the first variable; the second is constant.</param>
/// <param name="Y">Partial derivative with respect to the second variable; the first is constant.</param>
/// <remarks>
/// The variables are temperature and density for a uniform fluid, and pressure and quality for a mixture of liquid and
/// vapour. The rule for a derivative with other variables is the same for both.
/// </remarks>
internal readonly record struct Gradient(double X, double Y)
{
    /// <summary>
    /// Returns (dA/dB) at constant C from the gradients of A, B and C. The result is infinite when B and C do not
    /// determine a state, for example pressure and temperature of a boiling pure fluid.
    /// </summary>
    /// <remarks>
    /// M. Thorade and A. Saadat, Environ. Earth Sci. 70 (2013) 3497, doi 10.1007/s12665-013-2394-z.
    /// </remarks>
    public static double Derivative(Gradient a, Gradient b, Gradient c) => Cross(a, c) / Cross(b, c);

    /// <summary>Change of A along a line of constant C, up to a factor that depends on C only.</summary>
    public static double Cross(Gradient a, Gradient c) => a.X * c.Y - a.Y * c.X;

    public static Gradient operator *(double factor, Gradient gradient) =>
        new(factor * gradient.X, factor * gradient.Y);
}

/// <summary>The second partial derivatives of a property with respect to the two variables of a state.</summary>
internal readonly record struct Curvature(double XX, double XY, double YY)
{
    public static Curvature operator *(double factor, Curvature curvature) =>
        new(factor * curvature.XX, factor * curvature.XY, factor * curvature.YY);
}
