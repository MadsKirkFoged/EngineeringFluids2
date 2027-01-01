namespace ReferenceComparison.Libraries;

/// <summary>Asks the original for properties from its tables. <c>PropsSI</c> refuses them, so this needs state objects.</summary>
/// <remarks>
/// Creating a state can take seconds, because the tables are calculated. So the states of one fluid are kept until another
/// fluid is asked for.
/// </remarks>
internal static class OriginalTables
{
    private const double NoQualityOfGrids = -1000;

    private static readonly Dictionary<string, OriginalCoolProp.State> s_states = [];
    private static string s_fluid = "";

    /// <exception cref="OriginalCoolPropException">The original refuses.</exception>
    public static double Ask(Question question)
    {
        TableFluid table = TableFluid.Parse(question.Fluid);
        OriginalCoolProp.State state = StateOf(table);
        if (question.Inputs == Inputs.None)
        {
            return state[question.Output];
        }

        state.Update(question.Inputs);
        // The original has a quality or a phase even where there is no state at all. For grids, asking for the density has another
        // effect too: without it, some properties would be 0 or infinite. That is 09-T7 in docs/DIFFERENCES.md.
        double hasState = table.IsGrid ? state["Dmolar"] : state["T"] + state["P"];
        if (!double.IsFinite(hasState))
        {
            return question.Output is "T" or "P" ? state[question.Output] : double.NaN;
        }

        double value = DerivativeName.TryParse(question.Output) is { } derivative
            ? Derivative(state, derivative)
            : state[question.Output];

        // PropsSI has -1 for a fluid without a quality. Grids have another number with the same meaning.
        return question.Output == "Q" && value == NoQualityOfGrids ? -1 : value;
    }

    private static double Derivative(OriginalCoolProp.State state, DerivativeName name)
    {
        if (name.IsAlongSaturation)
        {
            return state.SaturationDerivative(name.Of, name.WithRespectTo);
        }

        return state["Q"] is > 0 and < 1
            ? state.TwoPhaseDerivative(name.Of, name.WithRespectTo, name.HeldConstant)
            : state.PartialDerivative(name.Of, name.WithRespectTo, name.HeldConstant);
    }

    private static OriginalCoolProp.State StateOf(TableFluid table)
    {
        if (table.Name != s_fluid)
        {
            foreach (OriginalCoolProp.State old in s_states.Values)
            {
                old.Dispose();
            }

            s_states.Clear();
            s_fluid = table.Name;
        }

        string text = table.ToString();
        if (!s_states.TryGetValue(text, out OriginalCoolProp.State? state))
        {
            s_states[text] = state = new($"{table.Method}&{table.Source}", table.Name + table.Options);
        }

        return state;
    }

    /// <summary>The parts of a name such as "d(Hmolar)/d(T)|P".</summary>
    private sealed record DerivativeName(string Of, string WithRespectTo, string HeldConstant)
    {
        public bool IsAlongSaturation => HeldConstant == "sigma";

        public static DerivativeName? TryParse(string output) =>
            output.Split('(', ')', '|') is ["d", var of, "/d", var withRespectTo, "", var heldConstant]
                ? new DerivativeName(of, withRespectTo, heldConstant)
                : null;
    }
}
