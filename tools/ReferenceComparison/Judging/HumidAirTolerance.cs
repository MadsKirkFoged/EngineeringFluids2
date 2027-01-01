using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// The difference between two answers about humid air that has a known cause. The causes are inexact steps in the
/// original, and their effect is calculated for each state instead of allowing the largest one everywhere.
/// </summary>
internal sealed class HumidAirTolerance(ILibrary original, ILibrary ours)
{
    /// <summary>In J/(mol K). Only used for sizes.</summary>
    private const double GasConstant = 8.314;

    /// <summary>The difference as a fraction of the value, or of the usual size of a property with arbitrary zero.</summary>
    public static double Difference(string output, double a, double b)
    {
        double size = output[0] switch
        {
            'H' or 'U' => 1e5,
            'S' => 1e3,
            _ => 0,
        };
        double difference = Math.Abs(a - b);
        return difference == 0 ? 0 : difference / Math.Max(Math.Abs(a), size);
    }

    /// <summary>The largest <see cref="Difference"/> that counts as the same.</summary>
    /// <param name="question">Asks for a property, from temperature and humidity.</param>
    /// <param name="value">Our answer.</param>
    public double For(Question question, double value)
    {
        double sensitivity = SensitivityOf(question);
        double allowed = 1e-9
            + EffectOfThirdVirial(question, sensitivity)
            + EffectOfEnhancementFactor(question, value);
        return question.Output switch
        {
            // The search of the original ends where the partial pressure is right within 1e-5 Pa, see 06-BUG-4.
            "D" => allowed + 1e-5 / Math.Max(1e-300, OurValue(question.For("P_w")) ?? 0),

            // Finite differences of the original. Their steps are too large where the volume changes quickly.
            "C" or "Cha" or "CV" or "CVha" =>
                allowed + 1e-8 * sensitivity * sensitivity + ErrorOfFiniteDifference(question),
            "speed_of_sound" or "isentropic_exponent" =>
                allowed + 1e-8 * sensitivity * sensitivity + RoundingErrorOfSlope(question)
                + ErrorOfFiniteDifference(question.For("Cha")),
            _ => allowed,
        };
    }

    private double? OurValue(Question question) => ours.Ask(question).ValueOrNull;

    /// <summary>
    /// The original takes a heat capacity from the enthalpies or energies 0.001 K above and below the temperature. This
    /// is the mean value between the two, and follows from the exact values with Simpson's rule.
    /// </summary>
    private double ErrorOfFiniteDifference(Question question)
    {
        const double Step = 1e-3;
        const double Margin = 1.5;
        Inputs inputs = question.Inputs;
        Inputs sameAir = OurValue(question.For("W")) is { } w ? inputs with { Name2 = "W", Value2 = w } : inputs;
        double? NeighbourAt(double distance) =>
            OurValue(question.At(sameAir with { Value1 = inputs.ValueOf("T") + distance }));

        double? exact = OurValue(question);
        double? mean = (NeighbourAt(-Step) + 4 * exact + NeighbourAt(Step)) / 6;
        return Margin * Math.Abs(mean / exact - 1 ?? 0);
    }

    /// <summary>
    /// The original takes the slope dp/dv from two pressures whose volumes differ by only 2e-8 m3/mol. In a thin gas
    /// these pressures are so close that rounding them matters.
    /// </summary>
    private static double RoundingErrorOfSlope(Question question)
    {
        const double DifferenceOfVolumes = 2e-8;
        const double RoundingOfPressures = 4 * 2.2e-16;
        double volume = GasConstant * question.Inputs.ValueOf("T") / question.Inputs.AirPressure!.Value;
        return RoundingOfPressures * volume / DifferenceOfVolumes;
    }

    /// <summary>
    /// The relative change of volume per relative change of pressure or temperature, whichever is larger. It is 1 for
    /// an ideal gas and large where the gas is nearly as dense as it can be.
    /// </summary>
    private double SensitivityOf(Question question)
    {
        const double Step = 1e-4;
        Inputs inputs = question.Inputs;
        Inputs sameAir = OurValue(question.For("W")) is { } w ? inputs with { Name2 = "W", Value2 = w } : inputs;
        double? VolumeAt(Inputs state) => OurValue(question.For("Vha").At(state));

        double? volume = VolumeAt(sameAir);
        double? expanded = VolumeAt(sameAir with { AirPressure = inputs.AirPressure * (1 - Step) });
        double? heated = VolumeAt(sameAir with { Value1 = inputs.ValueOf("T") * (1 + Step) });
        return new[] { 1, (expanded / volume - 1) / Step ?? 1, (heated / volume - 1) / Step ?? 1 }.Max();
    }

    /// <summary>
    /// The third virial coefficients of the original have three to six correct digits, see 02-7.3. Their errors are
    /// measured here, and count with the square of the density.
    /// </summary>
    private double EffectOfThirdVirial(Question question, double sensitivity)
    {
        // Enthalpy, entropy and the heat capacities contain temperature derivatives and small multiples of them.
        const double LargestFactor = 5;
        double temperature = question.Inputs.ValueOf("T");
        double y = OurValue(question.For("psi_w")) ?? 0;
        double z = OurValue(question.For("Z")) ?? 1;
        double density = question.Inputs.AirPressure!.Value / (z * GasConstant * temperature);
        return LargestFactor * ErrorOfThirdVirial(y, temperature) * density * density * sensitivity * sensitivity;
    }

    /// <summary>
    /// The effect of saturated air, which decides about the relative humidity. The original ends the search for the
    /// enhancement factor when a step is smaller than 1e-8, and does not take this step. The factor also contains the
    /// third virial coefficients of saturated air.
    /// </summary>
    private double EffectOfEnhancementFactor(Question question, double value)
    {
        Inputs inputs = question.Inputs;
        double temperature = inputs.ValueOf("T");
        Question saturated = question.For("psi_w").At(inputs with { Name2 = "R", Value2 = 1 });
        double y = Math.Min(1, OurValue(saturated) ?? 1);
        double density = inputs.AirPressure!.Value / (GasConstant * temperature);
        double errorOfFactor = 1e-8 + 5 * ErrorOfThirdVirial(y, temperature) * density * density;
        if (question.Output == "R")
        {
            return errorOfFactor;
        }

        return inputs.Has("R")
            && OurValue(question.At(inputs with { Value2 = inputs.Value2 * (1 - errorOfFactor) })) is { } other
                ? Difference(question.Output, value, other)
                : 0;
    }

    /// <summary>The error in m6/mol2 of humid air with a mole fraction y of water.</summary>
    private double ErrorOfThirdVirial(double y, double temperature) =>
        Math.Pow(1 - y, 3) * ErrorOfThirdVirial("Air", temperature)
        + Math.Pow(y, 3) * ErrorOfThirdVirial("Water", temperature);

    /// <summary>It is 0 where the air is too cold to contain water.</summary>
    private double ErrorOfThirdVirial(string fluid, double temperature)
    {
        const double AnyDensity = 1e-3;
        var question = new Question(fluid, "Cvirial", new Inputs("T", temperature, "Dmolar", AnyDensity));
        return Math.Abs(original.Ask(question).ValueOrNull - OurValue(question) ?? 0);
    }
}
