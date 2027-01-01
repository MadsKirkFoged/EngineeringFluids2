namespace ReferenceComparison.Judging;

/// <summary>Tells which tables SVDSBTL the original lacks, and whether our state is that of the equations all the same.</summary>
internal static class SurfaceStates
{
    /// <summary>The original calculates all tables before it answers anything, even the critical temperature.</summary>
    public static bool IsWithoutTables(TableEvidence evidence)
    {
        TableEvidence constants = evidence.At(Inputs.None);
        return constants.Right("T_critical") is not null && constants.Original("T_critical") is null;
    }

    /// <summary>
    /// Whether our quality is 0 or 1 for a state on the saturation curve. The equations have -1 there, except for rounding.
    /// </summary>
    public static bool IsSaturated(Finding finding, TableEvidence evidence)
    {
        const double SameValue = 1e-6;
        return evidence.Question.Output == "Q"
            && evidence.Inputs.Has("P")
            && finding.Ours.ValueOrNull is 0 or 1
            && evidence.Difference(
                "Hmolar",
                evidence.At(new Inputs("P", evidence.Inputs.ValueOf("P"), "Q", finding.Ours.Value)).Right("Hmolar"),
                evidence.Right("Hmolar")) <= SameValue;
    }

    /// <summary>Whether the original does not even know a gas at twice the critical temperature.</summary>
    public static bool IsWithoutDensityTable(TableEvidence evidence)
    {
        double Constant(string name) => evidence.At(Inputs.None).Right(name) ?? double.NaN;
        if (!evidence.Inputs.Are("T", "Dmass"))
        {
            return false;
        }

        if (evidence.Table.Source == "IF97")
        {
            return true; // It has no such function, so the original did not make the table.
        }

        const double Thin = 0.01;
        double density = Thin * Constant("rhomolar_critical") * Constant("molar_mass");
        TableEvidence gas = evidence.At(new Inputs("Dmass", density, "T", 2 * Constant("T_critical")));
        return gas.Right("P") is not null && gas.Original("P") is null;
    }

    /// <summary>
    /// Tables treat the boiling blend at one temperature as a mixture of the saturated liquid and the saturated vapour, although
    /// their pressures are not exactly the same. The original does so too, when the quality is given. The search of the equations
    /// fails for some boiling fluids. Whether our answer is that of such a mixture, which must also have the given property.
    /// </summary>
    public static bool IsMixtureOfBothPhases(Finding finding, TableEvidence evidence)
    {
        const double SameValue = 1e-6;
        double quality = evidence.Ours("Q") ?? double.NaN;
        Inputs inputs = evidence.Inputs;
        if (inputs.HasQuality || quality is not (> 0 and < 1))
        {
            return false;
        }

        string known = inputs.Has("T") ? "T" : "P";
        TableEvidence liquid = evidence.At(new Inputs(known, inputs.ValueOf(known), "Q", 0));
        TableEvidence vapour = evidence.At(new Inputs(known, inputs.ValueOf(known), "Q", 1));
        double? Mixed(string output) => (1 - quality) * liquid.Right(output) + quality * vapour.Right(output);
        double? volume = (1 - quality) / liquid.Right("Dmolar") + quality / vapour.Right("Dmolar");
        string other = inputs.Name1 == known ? inputs.Name2 : inputs.Name1;
        if (!inputs.HasDensity && !(evidence.Difference(other, inputs.ValueOf(other), Mixed(other)) <= SameValue))
        {
            return false;
        }

        string output = evidence.Question.Output;
        double? expected = output switch
        {
            "T" or "P" or "Hmolar" or "Smolar" or "Hmass" or "Smass" => Mixed(output),
            "Dmolar" => 1 / volume,
            "Dmass" => evidence.At(Inputs.None).Right("molar_mass") / volume,
            "Umolar" => Mixed("Hmolar") - Mixed("P") * volume,
            "Umass" => (Mixed("Hmolar") - Mixed("P") * volume) / evidence.At(Inputs.None).Right("molar_mass"),
            "Q" => quality,
            _ => null,
        };
        return evidence.Difference("Dmolar", 1 / volume, evidence.Ours("Dmolar")) <= SameValue
            && evidence.Difference(output, expected, finding.Ours.Value) <= SameValue;
    }
}
