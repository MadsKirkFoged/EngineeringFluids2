using CoolPropSharp.Numerics;

namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>Boiling of a single substance.</summary>
internal static class PureSaturation
{
    /// <summary>In Pa. The vapour pressure may be extremely low, but it must be a number with full accuracy.</summary>
    private const double LowestPressure = 1e-250;

    private static readonly double[] s_onlyComponent = [1];

    /// <summary>
    /// Returns saturated liquid and vapour at a temperature, or null when the substance does not boil at this
    /// temperature, because it is above the critical one.
    /// </summary>
    /// <param name="equation">The equation of one substance.</param>
    /// <param name="temperature">In K.</param>
    public static PhasePair? FindAt(PcSaftEquation equation, double temperature)
    {
        var isotherm = new Isotherm(equation, temperature, s_onlyComponent);
        if (!isotherm.HasLiquidAndGas)
        {
            return null;
        }

        // If there are several liquid branches, the one that boils at the lowest pressure is the most stable one.
        IsothermBranch gas = isotherm.Branches[0];
        return isotherm.Branches.Skip(1)
            .Select(liquid => FindBetween(gas, liquid))
            .OfType<PhasePair>()
            .MinBy(pair => pair.Pressure);
    }

    /// <summary>
    /// Returns the saturated phases at a temperature that is close to that of known ones, or null if the way from there does not
    /// lead to a solution. It is not checked whether the liquid is the most stable one.
    /// </summary>
    /// <param name="equation">The equation of one substance.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="near">Saturated phases at another temperature.</param>
    public static PhasePair? FindNear(PcSaftEquation equation, double temperature, PhasePair near)
    {
        var liquid = new UniformPhase(equation, temperature, near.Liquid.Density, s_onlyComponent);
        return FindFrom(liquid.WithDensity(near.Vapour.Density), liquid);
    }

    /// <summary>Finds the pressure at which the Gibbs energies of both branches are the same.</summary>
    /// <remarks>
    /// There is only one, because the Gibbs energy rises with pressure in proportion to the volume, so faster in the gas. A
    /// solution of the fast search is therefore the right one if both phases lie on their branches.
    /// </remarks>
    private static PhasePair? FindBetween(IsothermBranch gas, IsothermBranch liquid) =>
        FindFast(gas, liquid) ?? FindThoroughly(gas, liquid);

    /// <summary>
    /// Starts from those known points of the isotherm whose Gibbs energies are nearly the same. Returns null if this is not enough,
    /// also when there is a solution.
    /// </summary>
    public static PhasePair? FindFast(IsothermBranch gas, IsothermBranch liquid)
    {
        UniformPhase dense = liquid.Points[0];
        UniformPhase thin = gas.Points[^1];
        foreach (UniformPhase vapour in gas.Points)
        {
            dense = liquid.Points.LastOrDefault(point => point.Pressure <= vapour.Pressure) ?? dense;
            if (vapour.Pressure >= dense.Pressure && vapour.GibbsEnergy >= dense.GibbsEnergyNear(vapour.Pressure))
            {
                thin = vapour;
                break;
            }
        }

        return FindFrom(thin, dense) is { } pair
            && pair.Pressure > LowestPressure
            && gas.Contains(pair.Vapour.Density)
            && liquid.Contains(pair.Liquid.Density)
            ? pair
            : null;
    }

    /// <summary>
    /// Newton's method for both densities at once. The unknown pressure is that at which the tangents of both Gibbs energies
    /// meet: dG/(R T) = Z d(ln p) = dp/(rho R T).
    /// </summary>
    /// <returns>The pair, or null if the steps do not become small or lead to a density at which no phase can exist.</returns>
    private static PhasePair? FindFrom(UniformPhase vapour, UniformPhase liquid)
    {
        const int MaximumSteps = 15;
        const double SufficientChange = 1e-9; // The error after a step is about the square of this.
        const double LongestRiseOfVapour = 2; // In ln rho. Downwards the gas becomes ideal, and then the step is exact.
        const double LongestStepOfLiquid = 0.1;
        for (int i = 0; i < MaximumSteps; i++)
        {
            double start = vapour.Pressure;
            if (!(start > 0 && vapour.PressureSlope > 0 && liquid.PressureSlope > 0 && liquid.Density > vapour.Density))
            {
                return null;
            }

            double change = (liquid.GibbsEnergyNear(start) - vapour.GibbsEnergy)
                / (vapour.CompressibilityFactor * (1 - vapour.Density / liquid.Density));
            double pressure = start * Math.Exp(change);
            double ofVapour = change * start / (vapour.Density * vapour.PressureSlope);
            double ofLiquid = (pressure - liquid.Pressure) / (liquid.Density * liquid.PressureSlope);
            double thin = vapour.Density * Math.Exp(Math.Min(ofVapour, LongestRiseOfVapour));
            double dense = liquid.Density * (1 + Math.Clamp(ofLiquid, -LongestStepOfLiquid, LongestStepOfLiquid));

            // Close to the critical point the pressure hardly changes with density, so a step can go much too far.
            double densest = liquid.Density / liquid.PackingFraction * UniformPhase.HighestPacking;
            if (!(thin > 0 && thin < densest && dense < densest))
            {
                return null;
            }

            vapour = vapour.WithDensity(thin);
            liquid = liquid.WithDensity(dense);
            if (Math.Abs(ofVapour) <= SufficientChange && Math.Abs(ofLiquid) <= SufficientChange)
            {
                return new PhasePair(liquid, vapour, pressure, Quality: 0);
            }
        }

        return null;
    }

    /// <summary>
    /// Newton's method for the pressure, with the densities of both phases found for each one. Returns null if both do not exist at
    /// the same pressure.
    /// </summary>
    public static PhasePair? FindThoroughly(IsothermBranch gas, IsothermBranch liquid)
    {
        double lowest = Math.Max(liquid.LowestPressure * (1 + 1e-14), LowestPressure);
        double highest = Math.Min(gas.HighestPressure, liquid.HighestPressure) * (1 - 1e-14);
        if (lowest >= highest)
        {
            return null;
        }

        // The Gibbs energy rises with pressure in proportion to the volume, so faster in the gas.
        (double, double) DifferenceAt(double logPressure)
        {
            (UniformPhase vapour, UniformPhase dense) = PhasesAt(Math.Exp(logPressure));
            return (
                vapour.GibbsEnergy - dense.GibbsEnergy,
                vapour.CompressibilityFactor - dense.CompressibilityFactor);
        }

        (UniformPhase Vapour, UniformPhase Liquid) PhasesAt(double pressure) => (
            gas.FindPhase(Math.Clamp(pressure, lowest, highest))!,
            liquid.FindPhase(Math.Clamp(pressure, lowest, highest))!);

        RisingRoot root = RisingFunction.FindRoot(
            DifferenceAt, Math.Log(lowest), Math.Log(highest), Math.Log(highest), residualTolerance: 1e-13);
        if (root.Position != RootPosition.InRange)
        {
            return null;
        }

        double pressure = Math.Exp(root.X);
        (UniformPhase saturatedVapour, UniformPhase saturatedLiquid) = PhasesAt(pressure);
        return new PhasePair(saturatedLiquid, saturatedVapour, pressure, Quality: 0);
    }
}
