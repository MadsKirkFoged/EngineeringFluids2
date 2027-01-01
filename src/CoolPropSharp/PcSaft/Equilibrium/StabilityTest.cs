namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>
/// Tells whether a uniform mixture is stable, or would separate into two phases: M. L. Michelsen, Fluid Phase Equilib. 9
/// (1982) 1.
/// </summary>
/// <remarks>
/// A phase is unstable if a small amount of another composition could leave it and thereby lower the Gibbs energy. All
/// compositions cannot be tried, so the search starts from several very different ones, and from each it goes to the
/// next composition at which the gain is largest. An ion never leaves its phase, because it could only go together with
/// others.
/// </remarks>
/// <param name="equation">The equation of state.</param>
/// <param name="volatility">Estimates for its components.</param>
internal sealed class StabilityTest(PcSaftEquation equation, Volatility volatility)
{
    /// <summary>Smaller gains can be rounding errors.</summary>
    private const double SmallestGain = 1e-9;

    /// <summary>
    /// Returns phases that would lower the Gibbs energy if they were formed. There are none if the phase is stable.
    /// </summary>
    /// <param name="phase">The phase to be tested.</param>
    /// <param name="pressure">Its pressure in Pa.</param>
    public IEnumerable<UniformPhase> FindBetterPhases(UniformPhase phase, double pressure)
    {
        double[] potentials = PotentialsOf(phase);
        foreach (Start start in StartsFor(phase, pressure))
        {
            if (Improve(phase, potentials, pressure, start) is { } better)
            {
                yield return better;
            }
        }
    }

    /// <summary>Whether a uniform phase is stable.</summary>
    /// <inheritdoc cref="FindBetterPhases"/>
    public bool IsStable(UniformPhase phase, double pressure) => !FindBetterPhases(phase, pressure).Any();

    /// <summary>ln(x_i phi_i p/(R T)), which would be the same in every phase in equilibrium with this one.</summary>
    private static double[] PotentialsOf(UniformPhase phase)
    {
        var potentials = new double[phase.Fractions.Length];
        for (int i = 0; i < potentials.Length; i++)
        {
            potentials[i] = phase.Equation.Components[i].IsIon
                ? double.NegativeInfinity
                : Math.Log(phase.Fractions[i]) + phase.EscapingTendencyOf(i);
        }

        return potentials;
    }

    /// <summary>
    /// The vapour and the liquid that belong to the phase by Raoult's law, and every component almost pure.
    /// </summary>
    private IEnumerable<Start> StartsFor(UniformPhase phase, double pressure)
    {
        const double AlmostPure = 0.98;
        int count = phase.Fractions.Length;
        double[] ratios =
            [.. Enumerable.Range(0, count).Select(i => volatility.VapourPressureOf(i, phase.Temperature) / pressure)];

        // The vapour is searched among gases even if a liquid of the same composition would be more stable. Close to an
        // azeotrope the liquid would only lead back to the phase itself.
        yield return new Start(
            [.. ratios.Select((ratio, i) => ratio * phase.Fractions[i])], isotherm => isotherm.FindGas(pressure));
        yield return new Start(
            [.. ratios.Select((ratio, i) => ratio == 0 ? 0 : phase.Fractions[i] / ratio)],
            isotherm => isotherm.FindLiquid(pressure));

        for (int pure = 0; pure < count; pure++)
        {
            if (ratios[pure] > 0)
            {
                yield return new Start(
                    [.. ratios.Select((ratio, i) => ratio == 0 ? 0 : i == pure ? AlmostPure : (1 - AlmostPure) / (count - 1))],
                    isotherm => isotherm.FindStable(pressure));
            }
        }
    }

    /// <summary>
    /// Searches the composition with the largest gain, starting from another one. Returns null if there is no gain.
    /// </summary>
    private UniformPhase? Improve(UniformPhase phase, double[] potentials, double pressure, Start start)
    {
        const int MaximumSteps = 1000;
        const double SmallestChange = 1e-10;

        // If the gain is certain, a composition with a few correct digits is a good start for the phases.
        const double ClearGain = 1e-6;
        const double SmallChange = 1e-4;

        double[] fractions = MaterialBalance.Normalise(start.Amounts);
        UniformPhase? trial = null;
        for (int step = 0; step < MaximumSteps; step++)
        {
            trial = FindTrial(phase.Temperature, pressure, fractions, trial, start);
            if (trial is null)
            {
                return null;
            }

            double[] amounts = NextAmounts(trial, potentials);
            double gain = GainOf(trial, amounts);
            double[] next = MaterialBalance.Normalise(amounts);
            double change = next.Zip(fractions, (a, b) => Math.Abs(a - b)).Max();
            bool isFinished = change <= SmallestChange;
            bool isClear = gain > ClearGain && change <= SmallChange;
            if (isClear || (isFinished && gain > SmallestGain))
            {
                return trial;
            }

            if (isFinished || IsSame(trial, phase))
            {
                return null;
            }

            fractions = next;
        }

        return null;
    }

    /// <summary>
    /// Returns a phase with a composition: the one close to the last trial phase, or one of the wanted kind, or whatever there
    /// is if this kind does not exist.
    /// </summary>
    private UniformPhase? FindTrial(
        double temperature, double pressure, double[] fractions, UniformPhase? last, Start start)
    {
        if (last is not null
            && UniformPhase.FindNear(equation, temperature, pressure, fractions, last.Density) is { } near)
        {
            return near;
        }

        var isotherm = new Isotherm(equation, temperature, fractions);
        return start.Choose(isotherm) ?? isotherm.FindStable(pressure);
    }

    /// <summary>
    /// The amounts that the trial phase would have if its components were in equilibrium with the tested phase. Their sum is
    /// 1 + gain when the composition no longer changes.
    /// </summary>
    private static double[] NextAmounts(UniformPhase trial, double[] potentials) => [.. potentials.Select((potential, i) =>
        double.IsNegativeInfinity(potential) ? 0 : Math.Exp(potential - trial.EscapingTendencyOf(i)))];

    /// <summary>
    /// The decrease of the Gibbs energy, divided by R T, per mole of the trial phase: minus the distance between the
    /// tangent plane and the Gibbs energy.
    /// </summary>
    private static double GainOf(UniformPhase trial, double[] amounts)
    {
        double gain = 0;
        for (int i = 0; i < amounts.Length; i++)
        {
            double fraction = trial.Fractions[i];
            gain += fraction > 0 ? fraction * Math.Log(amounts[i] / fraction) : 0;
        }

        return gain;
    }

    private static bool IsSame(UniformPhase a, UniformPhase b)
    {
        const double Same = 1e-5;
        bool isSame = Math.Abs(a.Density / b.Density - 1) < Same;
        for (int i = 0; i < a.Fractions.Length; i++)
        {
            isSame &= Math.Abs(a.Fractions[i] - b.Fractions[i]) < Same;
        }

        return isSame;
    }

    /// <summary>A composition from which the search starts.</summary>
    /// <param name="Amounts">The amounts of the components in any unit.</param>
    /// <param name="Choose">Chooses the phase if there are several with this composition.</param>
    private sealed record Start(double[] Amounts, Func<Isotherm, UniformPhase?> Choose);
}
