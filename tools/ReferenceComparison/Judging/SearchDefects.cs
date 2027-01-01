namespace ReferenceComparison.Judging;

/// <summary>Errors of the original in the search for the state that belongs to the inputs.</summary>
internal static class SearchDefects
{
    public static readonly DefectRule[] All =
    [
        new("05-B5", "Temperature with enthalpy or internal energy works per mole but not per kilogram",
            e => e.OnlyWeAnswer && (e.Inputs.Are("T", "Hmass") || e.Inputs.Are("T", "Umass")))
        {
            SameQuestion = e => e.Question.At(PerMole(e)),
        },

        new("03-17.8", "Quality with enthalpy or entropy is refused as text input",
            e => e.OnlyWeAnswer && e.Inputs is { HasQuality: true, HasEnthalpyOrEntropy: true }),

        new("03-12.2", "Pressure and density lead to a temperature below the range, although there is one within it",
            e => e.Inputs.Has("P") && e.Inputs.HasDensity && e.Original.IsValue && e.Ours.IsValue
                && e.Ask("T") < e.Fluid.MinimumTemperature),

        new("03-12.2", "Pressure and density lead to a temperature far below the range of the equation",
            e => e.Inputs.Has("P") && e.Inputs.HasDensity && e.OnlyOriginalAnswers
                && e.Ask("T") is { } temperature
                && (temperature < 0.5 * e.Fluid.MinimumTemperature || IsBetweenSaturatedPhases(e, temperature)))
        {
            RefusalIsRight = true,
        },

        new("03-17.6", "The search ends where the equation has no meaning: negative heat capacity or huge pressure",
            e => e.Original.IsValue && !e.Inputs.Has("P")
                && (e.Ask("Cvmolar") < 0 || e.Ask("P") > 10 * e.Fluid.MaximumPressure))
        {
            RefusalIsRight = true,
        },

        new("03-17.6", "The search ends above the highest pressure of the equation, although there is a state below it",
            e => e.Inputs.Has("T") && e.Inputs.HasEnergy && e.Original.IsValue
                && e.Ask("P") > e.Fluid.MaximumPressure && e.AskUs("P") <= e.Fluid.MaximumPressure)
        {
            HasSeveralSolutions = true,
        },

        new("03-17.6", "The search ends at a negative pressure, although there is a state with a positive one",
            e => e.Inputs.Has("T") && e.Inputs.HasEnergy && e.Ours.IsValue && e.Ask("P") < 0 && e.AskUs("P") > 0)
        {
            HasSeveralSolutions = true,
        },

        new("03-12.5", "Temperature and pressure lead to the density of an unstable fluid",
            e => e.Inputs.Are("T", "P") && e.Ours.IsValue && e.Ask("d(P)/d(Dmolar)|T") < 0),

        new("03-12.5", "Temperature with h, s or u leads to the density of an unstable fluid",
            e => e.Inputs is { HasEnergy: true, ImposedPhase: null } && e.Inputs.Has("T") && e.Ours.IsValue
                && e.Ask("d(P)/d(Dmolar)|T") < 0)
        {
            // Compressing a liquid first lowers its enthalpy and then raises it.
            HasSeveralSolutions = true,
        },

        new("03-12.5", "Temperature with h, s or u leads to an unstable fluid, and no stable one has these properties",
            e => e.OnlyOriginalAnswers && e.Inputs is { HasEnergy: true, ImposedPhase: null } && e.Inputs.Has("T")
                && e.Ask("d(P)/d(Dmolar)|T") < 0 && e.Ask("Q") is < 0 or > 1 && HasNoStableState(e))
        {
            RefusalIsRight = true,
        },

        new("03-20", "Temperature with h or u leads to the denser one of two states, but beside it to the thinner one",
            e => e.Inputs is { HasEnergy: true, ImposedPhase: null } && e.Inputs.Has("T") && JumpsToDenserState(e))
        {
            HasSeveralSolutions = true,
        },

        new("03-12.5", "Temperature and pressure lead to a density at which the fluid is not stable",
            e => (e.Inputs.Are("T", "P") || e.Inputs.Are("T", "Q")) && e.Inputs.ImposedPhase is not ("gas" or "liquid")
                && IsBetweenSaturatedPhases(e, e.Inputs.ValueOf("T"))),

        new("03-15.4", "Enthalpy and entropy that no state has give a state with other values",
            e => e.Inputs.HasEnthalpyAndEntropy && IsOutOfReach(e))
        {
            RefusalIsRight = true,
        },

        new("03-20", "The state that is returned does not have the properties that were given",
            ReturnedState.ContradictsInputs),
    ];

    /// <summary>
    /// Whether the uniform fluid is unstable wherever it has the given enthalpy, entropy or internal energy at the given
    /// temperature. This follows from the isotherm of the original, up to the highest pressure of its equation.
    /// </summary>
    private static bool HasNoStableState(Evidence e)
    {
        const int Steps = 400;
        const double HighestReducedDensity = 5;
        string energy = e.Inputs.Name1 == "T" ? e.Inputs.Name2 : e.Inputs.Name1;
        double value = e.Inputs.ValueOf(energy);
        (double? Difference, double? Slope)[] isotherm =
        [
            .. Enumerable.Range(1, Steps)
                .Select(i => e.Fluid.CriticalMolarDensity * HighestReducedDensity * i / Steps)
                .Select(density => new Inputs("T", e.Inputs.ValueOf("T"), "Dmolar", density, "gas")) // Never boiling.
                .TakeWhile(state => e.For("P").AskAt(state) <= e.Fluid.MaximumPressure)
                .Select(state => (e.For(energy).AskAt(state) - value, e.For("d(P)/d(Dmolar)|T").AskAt(state))),
        ];
        return isotherm.Length is > 1 and < Steps && isotherm.Zip(isotherm.Skip(1)).All(pair =>
            pair.First.Difference * pair.Second.Difference > 0 || (pair.First.Slope < 0 && pair.Second.Slope < 0));
    }

    /// <summary>
    /// Whether the original returns our state instead of a denser one when the temperature is a little higher.
    /// </summary>
    private static bool JumpsToDenserState(Evidence e)
    {
        const double LittleHigher = 1 + 1e-5;
        const double Similar = 1e-2;
        Inputs warmer = e.Inputs.Name1 == "T"
            ? e.Inputs with { Value1 = LittleHigher * e.Inputs.Value1 }
            : e.Inputs with { Value2 = LittleHigher * e.Inputs.Value2 };
        return e.AskUs("Dmolar") is { } ours
            && e.Ask("Dmolar") > (1 + Similar) * ours
            && Math.Abs(e.For("Dmolar").AskAt(warmer) / ours - 1 ?? 1) <= Similar;
    }

    /// <summary>
    /// Whether the original returns another state, or one with a pressure at which the equation has no meaning, and it
    /// is not known that the right state exists.
    /// </summary>
    private static bool IsOutOfReach(Evidence e)
    {
        const double Impossible = 1e12; // Pa
        return e.KnownValue is null && (ReturnedState.ContradictsInputs(e) || e.Ask("P") > Impossible);
    }

    /// <summary>
    /// Whether the density is clearly between those of saturated vapour and liquid. A fluid with such a density boils,
    /// unless a phase was imposed that is not stable.
    /// </summary>
    private static bool IsBetweenSaturatedPhases(Evidence e, double temperature)
    {
        const double Clearly = 1e-3;

        // At lower temperatures the liquid is denser and the vapour thinner than at the lowest one of the curve.
        double closest = Math.Max(temperature, e.Fluid.MinimumTemperature);
        double? Saturated(double quality) => e.For("Dmolar").AskAt(new Inputs("T", closest, "Q", quality));
        return e.Ask("Dmolar") is { } density
            && density > (1 + Clearly) * Saturated(1) && density < (1 - Clearly) * Saturated(0);
    }

    private static Inputs PerMole(Evidence e)
    {
        string name = e.Inputs.Has("Hmass") ? "Hmass" : "Umass";
        return new Inputs(
            "T", e.Inputs.ValueOf("T"),
            name.Replace("mass", "molar"), e.Inputs.ValueOf(name) * e.Fluid.MolarMass,
            e.Inputs.ImposedPhase);
    }
}
