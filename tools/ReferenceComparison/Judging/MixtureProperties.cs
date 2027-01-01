using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Right values for properties of a mixture of liquid and vapour that the original calculates as if the fluid were
/// uniform.
/// </summary>
internal static class MixtureProperties
{
    /// <summary>Whether the original evaluates an output at the mixed density, where no uniform fluid exists.</summary>
    /// <remarks>
    /// Outputs that are functions of temperature and density by definition are not in this list: the ideal gas, the
    /// virial coefficients and the terms of the equation of state.
    /// </remarks>
    public static bool NeedUniformFluid(string output) =>
        IsIsochoricHeatCapacity(output)
        || IsDerivativeOfUniformFluid(output)
        || output is LowLevelOutputs.FugacityCoefficient or LowLevelOutputs.Fugacity
        || output.ToUpperInvariant() is "CPMASS" or "CPMOLAR" or "C" or "Z" or "PIP" or "A" or "SPEED_OF_SOUND"
            or "SPEED_SOUND" or "FUNDAMENTAL_DERIVATIVE_OF_GAS_DYNAMICS"
            or "ISOTHERMAL_COMPRESSIBILITY" or "ISOBARIC_EXPANSION_COEFFICIENT" or "ISENTROPIC_EXPANSION_COEFFICIENT"
            or "HMOLAR_RESIDUAL" or "SMOLAR_RESIDUAL" or "GMOLAR_RESIDUAL"
            or "VISCOSITY" or "V" or "CONDUCTIVITY" or "L" or "PRANDTL";

    /// <summary>Returns the right value, or null where the original offers no other way to it.</summary>
    public static double? RightValue(Evidence evidence) => evidence.Question.Output.ToUpperInvariant() switch
    {
        "Z" => evidence.Ask("P") / (evidence.Ask("Dmolar") * evidence.Ask("gas_constant") * evidence.Ask("T")),
        "HMOLAR_RESIDUAL" => evidence.Ask("Hmolar") - evidence.Ask("Hmolar_idealgas"),
        "SMOLAR_RESIDUAL" => evidence.Ask("Smolar") - evidence.Ask("Smolar_idealgas"),
        "GMOLAR_RESIDUAL" => evidence.Ask("Gmolar")
            - (evidence.Ask("Hmolar_idealgas") - evidence.Ask("T") * evidence.Ask("Smolar_idealgas")),
        "CVMOLAR" => IsochoricHeatCapacity(evidence),
        "CVMASS" or "O" => IsochoricHeatCapacity(evidence) / evidence.Fluid.MolarMass,
        _ => null,
    };

    /// <summary>
    /// Along the saturation curve the original only has the wrong rule for quantities that add up, see 05-B2. For heat
    /// capacities and the speed of sound there is no right one.
    /// </summary>
    private static bool IsDerivativeOfUniformFluid(string output)
    {
        string[] uniformOnly = ["d(Cp", "d(Cv", "d(A)", "d(speed_of_sound)"];
        return output.StartsWith("d(", StringComparison.Ordinal)
            && (!output.EndsWith("|sigma", StringComparison.Ordinal)
                || uniformOnly.Any(start => output.StartsWith(start, StringComparison.Ordinal)));
    }

    private static bool IsIsochoricHeatCapacity(string output) =>
        output.ToUpperInvariant() is "CVMOLAR" or "CVMASS" or "O";

    /// <summary>
    /// (du/dT) at constant density, from states of the original with the same density. Null where its saturation curve
    /// is too inexact for this.
    /// </summary>
    private static double? IsochoricHeatCapacity(Evidence evidence)
    {
        if (evidence.Fluid.IsPseudoPure
            || evidence.Ask("T") is not { } temperature
            || evidence.Ask("Dmolar") is not { } density
            || IsSaturationCurveInexact(evidence, temperature, allowedError: 1e-5))
        {
            return null;
        }

        double? EnergyAt(double t) => evidence.For("Umolar").AskAt(new Inputs("T", t, "Dmolar", density));

        // Five points make the error small enough to compare about eight digits. Near the critical point the steps
        // must be small, because they may not leave the mixture.
        const double LargestStep = 2e-4;
        const int Halvings = 16;
        return FiniteDifference.WithBestStep(
            step => (8 * (EnergyAt(temperature + step) - EnergyAt(temperature - step))
                - (EnergyAt(temperature + 2 * step) - EnergyAt(temperature - 2 * step))) / (12 * step),
            LargestStep * temperature,
            Halvings);
    }

    /// <summary>
    /// Whether the slope of the fitted vapour pressure contradicts the equation of Clapeyron. The fit is poor at very
    /// low pressures: at 297 K and 16 Pa, that of propylene glycol is wrong by 0.8 % and its slope by 2.5 %.
    /// </summary>
    public static bool IsSaturationCurveInexact(Evidence evidence, double temperature, double allowedError)
    {
        double step = 3e-6 * temperature;
        double? PressureAt(double t) => evidence.For("P").AskAt(new Inputs("T", t, "Q", 0));
        double? slopeOfFit = (PressureAt(temperature + step) - PressureAt(temperature - step)) / (2 * step);
        double? slopeOfClapeyron = evidence.For("d(P)/d(T)|sigma").AskAt(new Inputs("T", temperature, "Q", 0));
        return Math.Abs(slopeOfFit / slopeOfClapeyron - 1 ?? 0) > allowedError;
    }
}
