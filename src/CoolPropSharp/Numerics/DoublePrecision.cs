namespace CoolPropSharp.Numerics;

/// <summary>What the 53 binary digits of a <see cref="double"/> mean for tolerances.</summary>
internal static class DoublePrecision
{
    /// <summary>
    /// The distance from 1 to the next larger number, 2⁻⁵². Two numbers cannot be closer to each other than by this
    /// fraction. It is not <see cref="double.Epsilon"/>, which is the smallest positive number.
    /// </summary>
    public const double MachineEpsilon = 2.220446049250313e-16;
}
