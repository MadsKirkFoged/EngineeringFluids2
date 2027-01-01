namespace ReferenceComparison.Judging;

/// <summary>
/// The deviation of a dilute gas from an ideal one, where rounding hides it.
/// </summary>
/// <remarks>
/// Some older equations of state, such as that of R13, contain pairs of terms n tau^t and -n tau^t exp(-g delta^2). At
/// zero density they cancel each other, so alphar vanishes there. But their last digits remain, however thin the gas.
/// </remarks>
internal static class ResidualRounding
{
    /// <summary>
    /// Absolute error of alphar and its derivative. Those terms reach a size of about 100 in a cold gas, and the last
    /// digit of such a number is 1.4e-14.
    /// </summary>
    private const double Rounding = 1.4e-14;

    /// <summary>Returns the largest difference that rounding explains, or 0 for other outputs.</summary>
    /// <param name="output">The output whose values differ.</param>
    /// <param name="valueOf">Returns another property at the same state.</param>
    public static double ErrorOf(string output, Func<string, double> valueOf) => output switch
    {
        "alphar" or "dalphar_dtau_constdelta" => Rounding,
        "Hmolar_residual" or "Gmolar_residual" =>
            Rounding * valueOf("gas_constant") * valueOf("T") * Math.Max(valueOf("Tau"), 1),
        "Smolar_residual" => Rounding * valueOf("gas_constant") * Math.Max(valueOf("Tau"), 1),
        _ => 0,
    };
}
