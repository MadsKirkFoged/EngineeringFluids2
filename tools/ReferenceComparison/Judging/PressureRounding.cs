namespace ReferenceComparison.Judging;

/// <summary>
/// Derivatives of a cold liquid that are inversely proportional to its pressure, such as d(H)/d(U)|S = rho w^2 / p.
/// </summary>
/// <remarks>
/// The pressure of a cold liquid is a tiny difference between terms of the size of rho R T. Two correct
/// implementations round these terms in other places, so their pressures agree only as well as that.
/// </remarks>
internal static class PressureRounding
{
    /// <summary>Relative error of the terms of the pressure.</summary>
    private const double Rounding = 1e-12;

    /// <summary>A liquid counts as cold when its pressure is this small compared with the terms.</summary>
    private const double SmallPressure = 1e-6;

    /// <summary>How well a derivative has to follow a power of the pressure.</summary>
    private const double PowerTolerance = 0.02;

    /// <summary>Returns the largest difference that rounding explains, or 0 for other outputs and states.</summary>
    /// <param name="question">The question whose answers differ.</param>
    /// <param name="value">The answer to it.</param>
    /// <param name="ask">Asks the original.</param>
    public static double ErrorOf(Question question, double value, Func<Question, double> ask)
    {
        if (!question.Output.StartsWith("d(", StringComparison.Ordinal))
        {
            return 0;
        }

        (double temperature, double pressure) = (ask(question.For("T")), ask(question.For("P")));
        double sizeOfTerms = new FluidPoint(temperature, ask(question.For("Dmolar"))).SizeOfTermsInPressure;
        if (!(pressure > 0 && pressure < SmallPressure * sizeOfTerms))
        {
            return 0;
        }

        // Twice the pressure hardly changes the liquid itself, so this shows the power of the pressure.
        double atTwicePressure = ask(question.At(new Inputs("T", temperature, "P", 2 * pressure, "liquid")));
        double power = Math.Log2(Math.Abs(value / atTwicePressure));
        return power > 1 - PowerTolerance && Math.Abs(power - Math.Round(power)) < PowerTolerance
            ? Math.Abs(value) * power * Rounding * sizeOfTerms / pressure
            : 0;
    }
}
