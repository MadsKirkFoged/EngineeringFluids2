using CoolPropSharp.Helmholtz;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp;

/// <summary>
/// A density of a mixture of liquid and vapour that changes smoothly where the liquid starts to boil.
/// </summary>
/// <remarks>
/// <para>
/// When a liquid starts to boil, the derivative of its density with respect to enthalpy jumps, which stops the solver
/// of a dynamic simulation. Here the density between the saturated liquid and a chosen vapour quality is replaced by a
/// cubic polynomial in enthalpy. It has the same value and slope as the real density at both ends.
/// </para>
/// <para>
/// The derivative with respect to pressure is the exact one of this polynomial. The original has a slightly different
/// value: see 02-B8 in docs/DIFFERENCES.md.
/// </para>
/// </remarks>
public sealed class SplinedDensity
{
    private readonly double _molarMass;

    internal SplinedDensity(TwoPhaseProperties state, double endQuality)
    {
        if (!(endQuality is > 0 and <= 1) || state.Quality > endQuality)
        {
            throw new OutOfRangeException(
                $"The spline ends at the vapour quality {endQuality}. This must be a number up to 1 that is not less "
                + $"than the quality of the state, {state.Quality}.");
        }

        _molarMass = state.MolarMass;
        var end = new TwoPhaseProperties(state, endQuality);
        HomogeneousState liquid = state.Liquid;

        const Property Rho = Property.MolarDensity;
        const Property H = Property.MolarEnthalpy;
        const Property P = Property.Pressure;

        // Enthalpies are measured from that of the saturated liquid. The suffix "Slope" marks a derivative with respect
        // to pressure along the saturation curve, or along the line of constant quality at the end of the spline.
        double liquidEnthalpySlope = state.AlongSaturation(liquid, H);
        double enthalpy = state[H] - liquid.Enthalpy;
        double width = end[H] - liquid.Enthalpy;
        double widthSlope = end.GradientOf(H).X - liquidEnthalpySlope;

        // Density at both ends.
        double startDensity = liquid.Density;
        double startDensitySlope = state.AlongSaturation(liquid, Rho);
        double endDensity = end.Density;
        double endDensitySlope = end.GradientOf(Rho).X;

        // Derivative of density with respect to enthalpy at both ends.
        double startTangent = liquid.PartialDerivative(Rho, H, P);
        double startTangentSlope = liquid.SecondPartialDerivative(Rho, H, P, P, H)
            + liquid.SecondPartialDerivative(Rho, H, P, H, P) * liquidEnthalpySlope;
        double endTangent = end.PartialDerivative(Rho, H, P);
        double endTangentSlope = SaturationCurvature.DensitySlopeAlong(end, endDensity, endDensitySlope);

        // The cubic Hermite polynomial in x = enthalpy / width, from 0 to 1.
        double x = enthalpy / width;
        double startWeight = (1 + 2 * x) * (1 - x) * (1 - x);
        double startTangentWeight = x * (1 - x) * (1 - x);
        double endTangentWeight = -x * x * (1 - x);
        MolarDensity = startWeight * startDensity + (1 - startWeight) * endDensity
            + width * (startTangentWeight * startTangent + endTangentWeight * endTangent);

        // Its derivative with respect to x, and from it that with respect to enthalpy.
        double perX = 6 * x * (1 - x) * (endDensity - startDensity)
            + width * ((1 - x) * (1 - 3 * x) * startTangent + x * (3 * x - 2) * endTangent);
        MolarDensityPerEnthalpy = perX / width;

        // At constant enthalpy, x changes with pressure because both the start and the width of the spline do.
        double xSlope = (-liquidEnthalpySlope - x * widthSlope) / width;
        MolarDensityPerPressure = perX * xSlope
            + startWeight * startDensitySlope + (1 - startWeight) * endDensitySlope
            + widthSlope * (startTangentWeight * startTangent + endTangentWeight * endTangent)
            + width * (startTangentWeight * startTangentSlope + endTangentWeight * endTangentSlope);
    }

    /// <summary>In mol/m³.</summary>
    public double MolarDensity { get; }

    /// <summary>Derivative with respect to molar enthalpy at constant pressure, in mol²/(m³·J).</summary>
    public double MolarDensityPerEnthalpy { get; }

    /// <summary>Derivative with respect to pressure at constant enthalpy, in mol/(m³·Pa).</summary>
    public double MolarDensityPerPressure { get; }

    /// <summary>In kg/m³.</summary>
    public double MassDensity => MolarDensity * _molarMass;

    /// <summary>Derivative with respect to specific enthalpy at constant pressure, in kg²/(m³·J).</summary>
    public double MassDensityPerEnthalpy => MolarDensityPerEnthalpy * _molarMass * _molarMass;

    /// <summary>Derivative with respect to pressure at constant enthalpy, in kg/(m³·Pa).</summary>
    public double MassDensityPerPressure => MolarDensityPerPressure * _molarMass;
}
