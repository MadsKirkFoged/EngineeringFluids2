namespace CoolPropSharp.Helmholtz;

/// <summary>
/// The coefficients of the series w² = w0²·(1 + b·rho + c·rho² + ...) for the speed of sound of a thin gas, where w0 is the speed of
/// sound in the ideal gas.
/// </summary>
/// <remarks>
/// <para>
/// They follow from w²·M/(R·T) = (dp/drho)/(R·T) + ((dp/dT)/(rho·R))²/(cv/R), when the virial equation is inserted. With g for cp/cv of
/// the ideal gas, the three parts are
/// <code>
/// (dp/drho)/(R·T)   = 1 + 2·B·rho + 3·C·rho²
/// (dp/dT)/(rho·R)   = 1 + (B + T·B')·rho + (C + T·C')·rho²
/// cv/R              = 1/(g - 1) - (2·T·B' + T²·B'')·rho - (T·C' + T²·C''/2)·rho²
/// </code>
/// </para>
/// <para>
/// Measured values are often given for a series with p/(R·T) instead of the density. Its second coefficient is the same, and its
/// third one is c - b·B.
/// </para>
/// </remarks>
/// <param name="Second">b in m³/mol.</param>
/// <param name="Third">c in m⁶/mol².</param>
internal readonly record struct AcousticVirialCoefficients(double Second, double Third)
{
    /// <param name="virial">The ordinary virial coefficients.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="heatCapacityRatio">cp/cv of the ideal gas, g in the formulas.</param>
    public static AcousticVirialCoefficients From(
        in VirialCoefficients virial, double temperature, double heatCapacityRatio)
    {
        double g = heatCapacityRatio;
        double temperatureSquared = temperature * temperature;
        (double b, double c) = (virial.Second, virial.Third);
        double bSlope = temperature * virial.SecondPerTemperature;
        double cSlope = temperature * virial.ThirdPerTemperature;
        double bCurvature = temperatureSquared * virial.SecondPerTemperatureSquared;
        double cCurvature = temperatureSquared * virial.ThirdPerTemperatureSquared;

        double second = 2 * b + 2 * (g - 1) * bSlope + (g - 1) * (g - 1) / g * bCurvature;
        double squared = b + (2 * g - 1) * bSlope + (g - 1) * bCurvature;
        double third = ((g - 1) * squared * squared
            + (2 * g + 1) * c
            + (g * g - 1) * cSlope
            + (g - 1) * (g - 1) / 2 * cCurvature) / g;
        return new AcousticVirialCoefficients(second, third);
    }
}
