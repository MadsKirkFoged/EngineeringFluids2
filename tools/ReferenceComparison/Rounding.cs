namespace ReferenceComparison;

/// <summary>Moves numbers by the smallest amounts a double can express.</summary>
internal static class Rounding
{
    private const double MachineEpsilon = 2.220446049250313e-16;

    /// <summary>Shifts a value by about the given number of units in the last place. Zero stays zero.</summary>
    public static double Shift(double value, int unitsInLastPlace) => value * (1 + unitsInLastPlace * MachineEpsilon);
}
