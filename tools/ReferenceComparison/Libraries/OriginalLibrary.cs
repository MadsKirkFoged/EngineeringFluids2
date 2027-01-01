namespace ReferenceComparison.Libraries;

/// <summary>The original CoolProp 8.1.0, the yardstick of every comparison.</summary>
internal sealed class OriginalLibrary : ILibrary
{
    public Answer Ask(Question question)
    {
        if (question.Inputs.AirPressure is { } airPressure)
        {
            return OriginalHumidAir.Ask(question, airPressure);
        }

        try
        {
            return TableFluid.IsTable(question.Fluid)
                ? AskTables(question)
                : Answer.Of(LowLevelOutputs.Contain(question.Output) ? AskState(question) : AskPropsSI(question));
        }
        catch (OriginalCoolPropException refusal)
        {
            return Answer.Refused(refusal.Message);
        }
    }

    /// <summary>
    /// The tables return NaN or infinity where there is no value. That is the way in which they refuse. Our library must not do
    /// so, but when the original takes its place in the self-test, this is not an error.
    /// </summary>
    private static Answer AskTables(Question question)
    {
        double value = OriginalTables.Ask(question);
        return double.IsFinite(value) ? Answer.Of(value) : Answer.Refused($"returned {value} instead of reporting a failure");
    }

    private static double AskPropsSI(Question question)
    {
        Inputs inputs = question.Inputs;
        return OriginalCoolProp.PropsSI(
            question.Output, inputs.Name1WithPhase, inputs.Value1, inputs.Name2, inputs.Value2, question.Fluid);
    }

    private static double AskState(Question question)
    {
        Inputs inputs = question.Inputs;
        if (LowLevelOutputs.IsAncillary(question.Output))
        {
            string given = inputs.Name1 == "Q" ? inputs.Name2 : inputs.Name1;
            return OriginalCoolProp.SaturationAncillary(
                question.Fluid, LowLevelOutputs.PropertyOfAncillary(question.Output),
                (int)inputs.ValueOf("Q"), given, inputs.ValueOf(given));
        }

        // A new state for each question, because the original keeps splined densities, see 02-B10.
        using var state = new OriginalCoolProp.State("HEOS", question.Fluid);
        state.Update(inputs);
        return question.Output switch
        {
            LowLevelOutputs.Fugacity => state.Fugacity,
            LowLevelOutputs.FugacityCoefficient => state.FugacityCoefficient,
            LowLevelOutputs.ChemicalPotential => state.ChemicalPotential,
            LowLevelOutputs.TwoPhaseDensityPerEnthalpy => state.TwoPhaseDerivative("Dmolar", "Hmolar", "P"),
            LowLevelOutputs.TwoPhaseDensityPerPressure => state.TwoPhaseDerivative("Dmolar", "P", "Hmolar"),
            LowLevelOutputs.TwoPhaseSecondDerivative =>
                state.SecondTwoPhaseDerivative("Dmolar", "Hmolar", "P", "P", "Hmolar"),

            // The original returns the density itself for this combination.
            LowLevelOutputs.SplinedDensity => Splined("Dmolar", "Dmolar", "Dmolar"),
            LowLevelOutputs.SplinedDensityPerEnthalpy => Splined("Dmolar", "Hmolar", "P"),
            LowLevelOutputs.SplinedDensityPerPressure => Splined("Dmolar", "P", "Hmolar"),
            _ => throw new ArgumentException($"There is no output '{question.Output}'.", nameof(question)),
        };

        double Splined(string of, string withRespectTo, string heldConstant) =>
            state.SplinedDerivative(of, withRespectTo, heldConstant, LowLevelOutputs.EndOfSpline);
    }
}
