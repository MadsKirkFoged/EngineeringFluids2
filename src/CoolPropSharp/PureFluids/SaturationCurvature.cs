using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.PureFluids;

/// <summary>Second derivatives on the saturation curve and inside of the two-phase region.</summary>
/// <remarks>A prime in the comments marks a derivative with respect to pressure along the saturation curve.</remarks>
internal static class SaturationCurvature
{
    /// <summary>Returns d²y/dp² of a saturated phase along the saturation curve.</summary>
    /// <param name="boiling">Liquid and vapour.</param>
    /// <param name="phase">One of the two phases.</param>
    /// <param name="property">The property y.</param>
    public static double Of(TwoPhaseProperties boiling, HomogeneousState phase, Property property)
    {
        const Property P = Property.Pressure;
        const Property T = Property.Temperature;
        double slope = boiling.SlopeOfTemperature;

        // With y(T, p) and T(p), the chain rule applied twice gives these terms.
        return phase.SecondPartialDerivative(property, P, T, P, T)
            + 2 * slope * phase.SecondPartialDerivative(property, P, T, T, P)
            + slope * slope * phase.SecondPartialDerivative(property, T, P, T, P)
            + phase.PartialDerivative(property, T, P) * CurvatureOfTemperature(boiling);
    }

    /// <summary>
    /// Returns d²rho/(dh·dp) of a mixture of liquid and vapour in mol²/(m³·J·Pa).
    /// </summary>
    public static double OfDensity(TwoPhaseProperties boiling)
    {
        double density = boiling.Density;
        double withPressure = boiling.PartialDerivative(
            Property.MolarDensity, Property.Pressure, Property.MolarEnthalpy);
        return DensitySlopeAlong(boiling, density, withPressure);
    }

    /// <summary>
    /// Differentiates (drho/dh)_p = -rho²·(dv/dh)_p with respect to pressure, along a path on which the density has the
    /// given derivative.
    /// </summary>
    public static double DensitySlopeAlong(TwoPhaseProperties boiling, double density, double densityPerPressure)
    {
        PhaseChange change = new(boiling);
        double volumePerEnthalpy = change.Volume / change.Enthalpy;
        double volumePerEnthalpySlope =
            (change.VolumeSlope - volumePerEnthalpy * change.EnthalpySlope) / change.Enthalpy;
        return -density * density * volumePerEnthalpySlope
            - 2 * density * densityPerPressure * volumePerEnthalpy;
    }

    /// <summary>d²T/dp² from the equation of Clapeyron, T' = T·dv/dh.</summary>
    private static double CurvatureOfTemperature(TwoPhaseProperties boiling)
    {
        PhaseChange change = new(boiling);
        double temperature = boiling[Property.Temperature];
        double slope = boiling.SlopeOfTemperature;
        return (slope * change.Volume + temperature * change.VolumeSlope - slope * change.EnthalpySlope)
            / change.Enthalpy;
    }

    /// <summary>The differences between vapour and liquid and their derivatives along the saturation curve.</summary>
    private readonly struct PhaseChange(TwoPhaseProperties boiling)
    {
        public double Volume { get; } = 1 / boiling.Vapour.Density - 1 / boiling.Liquid.Density;

        public double Enthalpy { get; } = boiling.Vapour.Enthalpy - boiling.Liquid.Enthalpy;

        public double VolumeSlope { get; } =
            SlopeOfVolume(boiling, boiling.Vapour) - SlopeOfVolume(boiling, boiling.Liquid);

        public double EnthalpySlope { get; } =
            boiling.AlongSaturation(boiling.Vapour, Property.MolarEnthalpy)
            - boiling.AlongSaturation(boiling.Liquid, Property.MolarEnthalpy);

        private static double SlopeOfVolume(TwoPhaseProperties boiling, HomogeneousState phase) =>
            -boiling.AlongSaturation(phase, Property.MolarDensity) / (phase.Density * phase.Density);
    }
}
