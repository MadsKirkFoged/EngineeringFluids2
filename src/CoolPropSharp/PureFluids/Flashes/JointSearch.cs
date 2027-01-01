using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>
/// Finds temperature and density together for a pressure and enthalpy, entropy or internal energy.
/// </summary>
/// <remarks>
/// <para>
/// This is Newton's method for two equations. It needs about five evaluations of the equation of state, a small fraction of
/// what a search for the density at every temperature takes. But it may fail, stay at a start without a slope, or lead to a
/// density without a meaning, so <see cref="PressureEnergyFlash"/> checks the result and has a slower method for these cases.
/// </para>
/// <para>
/// In a gas, ln(p) is nearly a straight line over ln(rho) and ln(T), so the steps are taken in these variables. In a liquid
/// the smallest change of density multiplies the pressure or makes it negative. There p and rho themselves are used.
/// </para>
/// </remarks>
internal static class JointSearch
{
    private const int MaximumSteps = 12;

    /// <summary>
    /// The number of correct digits doubles with each step. After a relative step of this size only rounding is left.
    /// </summary>
    private const double LastStep = 1e-9;

    /// <param name="equation">The equation of state.</param>
    /// <param name="start">The state from which the search starts.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The state, not checked yet, or null if the search did not converge.</returns>
    public static HomogeneousState? Find(
        EquationOfState equation, HomogeneousState start, double pressure, Property property, double value)
    {
        HomogeneousState state = start;
        for (int i = 0; i < MaximumSteps; i++)
        {
            Gradient y = state.GradientOf(property);
            Gradient p = state.GradientOf(Property.Pressure);
            double atPressure = y.X - y.Y * p.X / p.Y; // the slope of the property with temperature
            double missingPressure = pressure - state.Pressure;
            double temperatureStep = (value - state[property] - y.Y * missingPressure / p.Y) / atPressure;
            double temperature = state.Temperature + temperatureStep;
            double density = NextDensity(state, p, pressure, temperature);
            if (!(temperature > 0 && density > 0 && double.IsFinite(temperature) && double.IsFinite(density)))
            {
                return null;
            }

            bool isLast = Math.Abs(temperatureStep) <= LastStep * temperature
                && Math.Abs(density - state.Density) <= LastStep * density;
            state = equation.At(temperature, density);
            if (isLast)
            {
                return state;
            }
        }

        return null;
    }

    private static double NextDensity(HomogeneousState state, Gradient p, double pressure, double temperature)
    {
        // An ideal gas has the value 1 and a liquid at its boiling point often more than 100.
        const double LargestOfGas = 5;
        double perLogDensity = p.Y * state.Density / state.Pressure;
        if (perLogDensity is not (> 0 and < LargestOfGas))
        {
            return state.Density
                + (pressure - state.Pressure - p.X * (temperature - state.Temperature)) / p.Y;
        }

        double perLogTemperature = p.X * state.Temperature / state.Pressure;
        double step = (Math.Log(pressure / state.Pressure)
            - perLogTemperature * Math.Log(temperature / state.Temperature)) / perLogDensity;
        return state.Density * Math.Exp(step);
    }
}
