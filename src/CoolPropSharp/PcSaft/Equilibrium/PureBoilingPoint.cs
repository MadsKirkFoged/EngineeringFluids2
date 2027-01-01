namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>Finds the temperature at which a single substance boils under a certain pressure.</summary>
/// <remarks>
/// This is the fast way for usual pressures. It returns null whenever it is not sure of the result. Then <see cref="PureFlash"/>
/// searches between two temperatures step by step, which takes about ten times as long.
/// </remarks>
internal static class PureBoilingPoint
{
    /// <summary>
    /// In extreme cold some equations have no liquid any more, and the thorough search refuses a pressure before it comes there.
    /// This happens below 0.21 times the critical temperature for all substances of the library, and one step of that search
    /// is a factor of 0.8. Above this fraction the result is therefore the same.
    /// </summary>
    private const double LowestReducedTemperature = 0.4;

    /// <summary>Returns the saturated phases at a pressure, or null if they were not found.</summary>
    /// <param name="equation">The equation of one substance.</param>
    /// <param name="critical">Its critical state.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="highest">The highest temperature in K that is allowed.</param>
    public static PhasePair? Find(PcSaftEquation equation, UniformPhase critical, double pressure, double highest)
    {
        const int MaximumSteps = 12;
        const double SufficientChange = 1e-9; // The error after a step is about the square of this.
        const double LongestStep = 0.3;
        double lowest = LowestReducedTemperature * highest;
        double temperature = FirstGuess(critical, pressure);
        PhasePair? pair = null;
        for (int i = 0; i < MaximumSteps && temperature >= lowest && temperature <= highest; i++)
        {
            pair = pair is null
                ? PureSaturation.FindAt(equation, temperature)
                : PureSaturation.FindNear(equation, temperature, pair);
            if (pair is null)
            {
                return null;
            }

            // Newton's method for ln p, which is almost a straight line over 1/T.
            double step = Math.Log(pressure / pair.Pressure) / SlopeOf(pair);
            temperature /= 1 - Math.Clamp(step, -LongestStep, LongestStep);
            if (Math.Abs(step) <= SufficientChange)
            {
                return temperature <= highest ? Confirm(PureSaturation.FindAt(equation, temperature), pressure) : null;
            }
        }

        return null;
    }

    /// <summary>
    /// For all substances, ln p falls by about 7 times as much as Tc/T rises above 1. The slope is between 6 and 10 for those of the
    /// library.
    /// </summary>
    private static double FirstGuess(UniformPhase critical, double pressure)
    {
        const double UsualSlope = 7.3;
        return critical.Temperature / (1 - Math.Log(pressure / critical.Pressure) / UsualSlope);
    }

    /// <summary>
    /// d(ln p)/d(ln T) of the vapour pressure. The equation of Clausius and Clapeyron gives it as the difference of h/(R T) between
    /// vapour and liquid, divided by that of p/(rho R T).
    /// </summary>
    private static double SlopeOf(PhasePair pair) => 1
        + (ResidualInternalEnergyOf(pair.Vapour) - ResidualInternalEnergyOf(pair.Liquid))
            / (pair.Vapour.CompressibilityFactor - pair.Liquid.CompressibilityFactor);

    /// <summary>u_res/(R T).</summary>
    private static double ResidualInternalEnergyOf(UniformPhase phase) => -phase.Temperature
        * phase.Equation.EnergyWithTemperature(phase.Temperature, phase.Density, phase.Fractions).First;

    /// <summary>The search on the way does not ask whether the liquid is the most stable one, so the pressure is checked again.</summary>
    private static PhasePair? Confirm(PhasePair? pair, double pressure)
    {
        const double LargestError = 1e-11;
        return pair is not null && Math.Abs(pair.Pressure / pressure - 1) <= LargestError ? pair : null;
    }
}
