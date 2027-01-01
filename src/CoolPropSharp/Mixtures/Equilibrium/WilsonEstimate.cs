namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Estimates for the ratio K_i = y_i / x_i between the mole fractions of a component in the vapour and in the liquid.
/// </summary>
/// <remarks>
/// G. M. Wilson, A modified Redlich-Kwong equation of state, 65th National AIChE Meeting, Cleveland (1969). It is the boiling
/// curve of each pure component as a straight line through its critical point, and ignores that the components influence each
/// other.
/// </remarks>
internal static class WilsonEstimate
{
    /// <summary>ln K_i of every component.</summary>
    /// <param name="equation">The components.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public static double[] LogRatios(IMixtureEquation equation, double temperature, double pressure) =>
        [.. equation.Components.Select(component => LogVapourPressure(component, temperature) - Math.Log(pressure))];

    /// <summary>ln(p_i / 1 Pa) of a pure component.</summary>
    public static double LogVapourPressure(MixtureComponent component, double temperature)
    {
        const double Slope = 5.373;
        return Math.Log(component.CriticalPressure)
            + Slope * (1 + component.AcentricFactor) * (1 - component.CriticalTemperature / temperature);
    }
}
