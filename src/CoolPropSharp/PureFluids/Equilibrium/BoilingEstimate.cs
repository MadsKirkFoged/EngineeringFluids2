using CoolPropSharp.Numerics;
using CoolPropSharp.Saturation;

namespace CoolPropSharp.PureFluids.Equilibrium;

/// <summary>
/// Estimates the temperature of a boiling pure fluid of which two other properties are known, but neither temperature nor pressure.
/// </summary>
/// <remarks>
/// The superancillary functions for the energies of liquid and vapour reproduce the equation of state to many digits, and one of them
/// takes a tenth of the time of the equation. So the whole search is done with them first. The search with the equation of state,
/// which decides about the result, then starts next to the solution and needs one or two steps instead of about seven.
/// </remarks>
/// <param name="curves">The superancillary functions.</param>
internal sealed class BoilingEstimate(SuperancillaryCurves curves)
{
    /// <summary>In K. The exact search removes a larger error than this with one step.</summary>
    private const double Accuracy = 1e-9;

    /// <summary>
    /// Part of the critical temperature up to which there are estimates. Next to it liquid and vapour can hardly be told apart, and a
    /// search that starts on the other side of the critical point could end at another state.
    /// </summary>
    private const double NearlyCritical = 0.9999;

    /// <summary>
    /// Returns the temperature in K, or null if no mixture of liquid and vapour has these properties or it is nearly critical.
    /// </summary>
    /// <param name="density">Density of the mixture in mol/m³.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    public double? AtDensity(double density, Property property, double value)
    {
        // The mixture ceases to boil at the temperature at which a saturated liquid or vapour has its density.
        SaturatedPhaseCurves nearest = density > curves.CriticalDensity ? curves.Liquid : curves.Vapour;
        if (nearest.Density.FindHighest(density) is not { } highest)
        {
            return null;
        }

        ChebyshevCurve ofLiquid = CurveOf(curves.Liquid, property);
        ChebyshevCurve ofVapour = CurveOf(curves.Vapour, property);
        double Difference(double temperature)
        {
            double liquidVolume = 1 / curves.Liquid.Density.At(temperature);
            double vapourVolume = 1 / curves.Vapour.Density.At(temperature);
            double quality = (1 / density - liquidVolume) / (vapourVolume - liquidVolume);
            double liquid = ofLiquid.At(temperature);
            return liquid + quality * (ofVapour.At(temperature) - liquid) - value;
        }

        // At the end of this range the fluid is saturated, so the value there is that of one curve.
        var end = new CurvePoint(highest, CurveOf(nearest, property).At(highest) - value);
        double lowest = curves.LowestTemperature;
        return end.Y > 0 ? Root(Difference, new CurvePoint(lowest, Difference(lowest)), end) : null;
    }

    /// <summary>Returns the temperature in K, or null if none was found between two others.</summary>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="entropy">In J/(mol·K).</param>
    /// <param name="lowest">In K. The mixture must be hotter than this.</param>
    /// <param name="highest">In K. The mixture must be colder than this.</param>
    public double? AtEntropy(double enthalpy, double entropy, double lowest, double highest)
    {
        // Evaporation at constant temperature adds dh = T·ds, so the curves of the liquid are enough.
        double Difference(double temperature) =>
            curves.Liquid.Enthalpy.At(temperature) + temperature * (entropy - curves.Liquid.Entropy.At(temperature)) - enthalpy;

        double start = Math.Max(lowest, curves.LowestTemperature);
        double? found = Root(Difference, new CurvePoint(start, Difference(start)), new CurvePoint(highest, Difference(highest)));

        // The formula also has solutions with less than no vapour or more than all. They are far away from the single phase.
        return found is { } temperature
            && entropy >= curves.Liquid.Entropy.At(temperature)
            && entropy <= curves.Vapour.Entropy.At(temperature) ? found : null;
    }

    private double? Root(Func<double, double> difference, CurvePoint start, CurvePoint end) =>
        BracketedRoot.Brent(difference, start, end, Accuracy) is { Found: true } root
        && root.Root < NearlyCritical * curves.CriticalTemperature ? root.Root : null;

    private static ChebyshevCurve CurveOf(SaturatedPhaseCurves phase, Property property) => property switch
    {
        Property.MolarEnthalpy => phase.Enthalpy,
        Property.MolarEntropy => phase.Entropy,
        Property.MolarInternalEnergy => phase.InternalEnergy,
        _ => throw new ArgumentOutOfRangeException(nameof(property), property, "There is no curve for this property."),
    };
}
