namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Two phases of a mixture next to each other, on the way to an equilibrium or at its end.
/// </summary>
/// <param name="LogRatios">ln K_i = ln(y_i / x_i) of every component. All compositions follow from them.</param>
/// <param name="Quality">Amount of vapour divided by total amount.</param>
/// <param name="Liquid">The phase with the fractions x_i.</param>
/// <param name="Vapour">The phase with the fractions y_i.</param>
internal sealed record PhasePair(double[] LogRatios, double Quality, UniformPhase Liquid, UniformPhase Vapour)
{
    /// <summary>In K.</summary>
    public double Temperature => Liquid.Point.Temperature;

    /// <summary>In Pa.</summary>
    public double Pressure => Liquid.Point.Pressure;

    /// <summary>Density of both phases together in mol/m³. Volumes add up, not densities.</summary>
    public double Density => 1 / ((1 - Quality) / Liquid.Density + Quality / Vapour.Density);

    /// <summary>Mass of vapour divided by total mass.</summary>
    public double MassQuality
    {
        get
        {
            double vapour = Quality * Vapour.Mixture.Equation.MolarMass;
            return vapour / (vapour + (1 - Quality) * Liquid.Mixture.Equation.MolarMass);
        }
    }

    /// <summary>The molar quality that belongs to a mass quality, if the phases have these compositions.</summary>
    public double MolarQualityFor(double massQuality)
    {
        double vapour = massQuality / Vapour.Mixture.Equation.MolarMass;
        return vapour / (vapour + (1 - massQuality) / Liquid.Mixture.Equation.MolarMass);
    }

    /// <summary>The Gibbs energy of both phases together, to be compared with that of the uniform mixture.</summary>
    public double ReducedGibbsEnergy =>
        (1 - Quality) * Liquid.ReducedGibbsEnergy + Quality * Vapour.ReducedGibbsEnergy;

    /// <summary>
    /// ln K_i for which all components would have the same fugacity in both phases, if the compositions did not change.
    /// </summary>
    public double[] LogRatiosFromFugacities =>
        [.. Liquid.LogCoefficients.Zip(Vapour.LogCoefficients, (liquid, vapour) => liquid - vapour)];

    /// <summary>The largest difference of ln f_i between both phases.</summary>
    public double FugacityError => LogRatios.Zip(LogRatiosFromFugacities, (now, wanted) => Math.Abs(now - wanted)).Max();

    /// <summary>
    /// Whether both phases are so similar that nobody can tell whether they are an equilibrium. If they differ by d, their
    /// fugacities differ by about d^3 only, and that is as small as the accuracy of the equilibrium. Real phases are so
    /// similar only within about d^2 = 1e-6 of the critical temperature. An azeotrope is different: both phases have the same
    /// composition, but not the same density.
    /// </summary>
    public bool IsTrivial
    {
        get
        {
            const double Difference = 1e-3;
            return LogRatios.All(logRatio => Math.Abs(logRatio) < Difference)
                && Math.Abs(Liquid.Density / Vapour.Density - 1) < Difference;
        }
    }

    /// <summary>
    /// Whether both phases have changed places compared with a pair at a similar condition. All equations have such a second
    /// solution, and close to a critical point a search can end there.
    /// </summary>
    public bool IsExchanged(PhasePair before)
    {
        double similarity = LogRatios.Zip(before.LogRatios, (now, then) => now * then).Sum();
        bool isDenseBefore = before.Liquid.Density > before.Vapour.Density;
        return similarity < 0 && isDenseBefore != Liquid.Density > Vapour.Density;
    }

    /// <summary>The same pair with the denser phase as the liquid.</summary>
    public PhasePair WithDenserLiquid() => Liquid.MassDensity >= Vapour.MassDensity
        ? this
        : new PhasePair([.. LogRatios.Select(logRatio => -logRatio)], 1 - Quality, Vapour, Liquid);
}
