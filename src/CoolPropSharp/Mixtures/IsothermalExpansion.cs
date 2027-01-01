namespace CoolPropSharp.Mixtures;

/// <summary>
/// Tells liquid from gas in a dense mixture of one phase. A liquid boils if it is expanded at the same temperature. A gas stays
/// a gas, or some liquid condenses from it.
/// </summary>
/// <remarks>
/// The phase of a mixture only says whether it is denser than about its critical point. That is true for a compressed natural gas
/// as well. Comparing with the critical point itself takes much longer, and for many natural gases none is found.
/// </remarks>
internal static class IsothermalExpansion
{
    /// <summary>By this factor the density falls in each step. It is small enough to see whether little or most of the fluid boiled.</summary>
    private const double DensityRatio = 0.85;

    /// <summary>After these steps, a sixth of the density is left. A liquid boils long before that.</summary>
    private const int StepCount = 11;

    /// <summary>Whether the fluid would boil.</summary>
    /// <param name="dense">A state of one phase.</param>
    /// <exception cref="SolutionNotFoundException">The state at a lower density could not be found.</exception>
    public static bool LeadsToBoiling(FluidState dense)
    {
        double density = dense.MolarDensity;
        for (int i = 0; i < StepCount; i++)
        {
            density *= DensityRatio;
            FluidState state = dense.Model.StateAt(
                Property.Temperature, dense.Temperature, Property.MolarDensity, density);
            if (state.VapourQuality is { } quality)
            {
                return quality < 0.5;
            }
        }

        return false;
    }
}
