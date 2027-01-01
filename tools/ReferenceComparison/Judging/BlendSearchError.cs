namespace ReferenceComparison.Judging;

/// <summary>
/// How exactly the original knows the properties of a boiling blend at a given pressure.
/// </summary>
/// <remarks>
/// It searches the temperatures of liquid and vapour on the fitted curves for bubble and dew pressure, and stops with
/// an error of the pressure of about 1e-12. Close to the critical point the densities depend so much on the
/// temperature that this shows in the results. With a given temperature there is no search, so this tells who is right.
/// </remarks>
internal static class BlendSearchError
{
    /// <summary>Relative error of a pressure that cannot be improved with double precision.</summary>
    private const double Exact = 1e-14;

    /// <summary>An output may change by a multiple of the change of the density, such as a third derivative.</summary>
    private const double Margin = 5;

    /// <summary>
    /// Returns the difference that the search of the original explains. It is 0 for other fluids and inputs, and when
    /// our own temperatures do not fit exactly to the pressure.
    /// </summary>
    public static double Of(Evidence evidence)
    {
        if (!evidence.Fluid.IsPseudoPure || !evidence.Inputs.Are("P", "Q"))
        {
            return 0;
        }

        if (evidence.Question.Output == "surface_tension")
        {
            return ErrorOfSurfaceTension(evidence);
        }

        double relative = Margin * Math.Max(ErrorOfDensity(evidence, 0), ErrorOfDensity(evidence, 1));
        return relative * Math.Abs(evidence.Original.Value);
    }

    /// <summary>
    /// The surface tension depends on the temperature alone, and vanishes a little below the critical point. Its
    /// change between the two temperatures counts if ours are the exact ones.
    /// </summary>
    private static double ErrorOfSurfaceTension(Evidence evidence)
    {
        double? At(double? temperature) =>
            temperature is { } value ? evidence.AskAt(new Inputs("T", value, "Q", 0)) : null;
        bool areExact = OurTemperature(evidence, 0) is not null && OurTemperature(evidence, 1) is not null;
        return areExact ? Margin * Math.Abs(At(evidence.Ask("T")) - At(evidence.AskUs("T")) ?? 0) : 0;
    }

    /// <summary>
    /// Our temperature of the saturated liquid or vapour, or null if it does not fit exactly to the pressure on the
    /// curve of the original.
    /// </summary>
    private static double? OurTemperature(Evidence evidence, double quality)
    {
        double pressure = evidence.Inputs.ValueOf("P");
        double? temperature = evidence.OurLibrary
            .Ask(evidence.Question.For("T").At(new Inputs("P", pressure, "Q", quality))).ValueOrNull;
        return temperature is { } value
            && Math.Abs(evidence.For("P").AskAt(new Inputs("T", value, "Q", quality)) / pressure - 1 ?? 1) <= Exact
            ? value
            : null;
    }

    /// <summary>The relative error of the density that the original gives for the saturated liquid or vapour.</summary>
    private static double ErrorOfDensity(Evidence evidence, double quality)
    {
        if (OurTemperature(evidence, quality) is not { } temperature)
        {
            return 0;
        }

        Evidence density = evidence.For("Dmolar");
        double? found = density.AskAt(new Inputs("P", evidence.Inputs.ValueOf("P"), "Q", quality));
        double? exact = density.AskAt(new Inputs("T", temperature, "Q", quality));
        return Math.Abs(found / exact - 1 ?? 0);
    }
}
