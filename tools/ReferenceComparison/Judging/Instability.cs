using CoolPropSharp;

namespace ReferenceComparison.Judging;

/// <summary>Proves that a mixture cannot stay uniform.</summary>
internal static class Instability
{
    /// <summary>
    /// Looks for a phase of another composition that would form out of the mixture and lower its Gibbs energy. Only a
    /// scan over mixtures of two components, so it may miss something, but what it finds is certain.
    /// </summary>
    public static bool IsProven(string fluid, PcSaftPhase phase)
    {
        const int Compositions = 25;
        const double Clearly = 1e-4;
        if (phase.Fractions.Length != 2)
        {
            return false;
        }

        double[] potentials = [phase.LogFugacityOf(0), phase.LogFugacityOf(1)];
        PcSaftModel model = PcSaftJudge.ModelOf(fluid);
        return (from i in Enumerable.Range(1, Compositions)
                from imposed in new[] { "liquid", "gas" }
                let x = 0.5 - 0.5 * Math.Cos(Math.PI * i / (Compositions + 1))
                let trial = TrialPhase(model, phase, [x, 1 - x], imposed)
                where trial is not null
                select x * (trial.LogFugacityOf(0) - potentials[0]) + (1 - x) * (trial.LogFugacityOf(1) - potentials[1]))
            .Any(gain => gain < -Clearly);
    }

    /// <summary>
    /// The same with nothing but the equation of the original, also at temperatures at which we refuse everything. The
    /// trial phases have any density instead of the one that belongs to the pressure p. Then A + p V takes the place of
    /// the Gibbs energy, and it can only be larger, so what is found is certain here too.
    /// </summary>
    public static bool IsProvenWithoutUs(PcSaftPhase phase)
    {
        const int Compositions = 9;
        const int Densities = 14;
        const double DensityStep = 0.05;
        const double Clearly = 1e-2;
        if (phase.Fractions.Length != 2)
        {
            return false;
        }

        double[] potentials = [phase.LogFugacityOf(0), phase.LogFugacityOf(1)];
        double pressure = phase.Pressure;
        return (from i in Enumerable.Range(1, Compositions)
                from j in Enumerable.Range(1, Densities)
                let x = (double)i / (Compositions + 1)
                let thin = phase with { Density = 1, Fractions = [x, 1 - x] }
                let trial = thin with { Density = j * DensityStep / thin.PackedShare }
                let volume = pressure / (trial.Density * PcSaftJudge.GasConstant * trial.Temperature)
                select trial.Energy + trial.MixingEnergy + volume - 1 - x * potentials[0] - (1 - x) * potentials[1])
            .Any(gain => gain < -Clearly);
    }

    /// <summary>A phase with the same temperature and pressure, or null.</summary>
    private static PcSaftPhase? TrialPhase(PcSaftModel model, PcSaftPhase phase, double[] fractions, string imposed)
    {
        double pressure = phase.Pressure;
        var inputs = new Inputs("T", phase.Temperature, "P", pressure, imposed);
        PcSaftModel other = model.WithComposition(new Composition(fractions));
        if (!(pressure > 0) || PcSaftJudge.StateOf(other, inputs) is not { } state)
        {
            return null;
        }

        PcSaftPhase trial = phase with { Density = state.MolarDensity, Fractions = fractions };
        return Math.Abs(trial.Pressure - pressure) <= 1e-6 * pressure ? trial : null;
    }
}
