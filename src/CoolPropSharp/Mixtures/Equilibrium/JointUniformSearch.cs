using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>Finds temperature and density of a uniform mixture together, from any two of its properties.</summary>
/// <remarks>
/// This is Newton's method for two equations, as in <see cref="PureFluids.Flashes.JointSearch"/> for pure fluids. It needs five to ten
/// evaluations of the equation of state. But it follows slopes from a start and can end anywhere, also where a uniform mixture is not
/// stable. So <see cref="DirectFlash"/> checks the result.
/// </remarks>
internal static class JointUniformSearch
{
    private const int MaximumSteps = 15;

    /// <summary>
    /// The number of correct digits doubles with each step. After a relative step of this size only rounding is left.
    /// </summary>
    private const double LastStep = 1e-9;

    // The densities of a fluid span many powers of ten, its temperatures hardly one. So a step of the density may be longer.
    private const double LargestFactorOfTemperature = 1.5;
    private const double LargestFactorOfDensity = 7;

    /// <param name="equation">The equation of the mixture as if it were one fluid.</param>
    /// <param name="temperature">In K. The search starts here.</param>
    /// <param name="density">In mol/m³. The same.</param>
    /// <param name="first">Temperature, pressure, or a molar density or energy.</param>
    /// <param name="second">Another one of them.</param>
    /// <returns>The state, not checked yet, or null if the search did not converge.</returns>
    public static HomogeneousState? Find(
        EquationOfState equation, double temperature, double density, KnownProperty first, KnownProperty second)
    {
        for (int i = 0; i < MaximumSteps; i++)
        {
            HomogeneousState state = equation.At(temperature, density);
            (double missingFirst, Gradient a) = Linearise(state, first);
            (double missingSecond, Gradient b) = Linearise(state, second);
            double determinant = Gradient.Cross(a, b);
            double temperatureStep = (missingFirst * b.Y - missingSecond * a.Y) / determinant / temperature;
            double densityStep = (missingSecond * a.X - missingFirst * b.X) / determinant / density;
            if (!double.IsFinite(temperatureStep) || !double.IsFinite(densityStep))
            {
                return null;
            }

            temperature *= FactorOf(temperatureStep, LargestFactorOfTemperature);
            density *= FactorOf(densityStep, LargestFactorOfDensity);
            if (Math.Abs(temperatureStep) <= LastStep && Math.Abs(densityStep) <= LastStep)
            {
                return equation.At(temperature, density);
            }
        }

        return null;
    }

    /// <summary>
    /// Turns a relative step into a factor. Only the direction of a long step can be trusted, and it must not lead below zero.
    /// </summary>
    private static double FactorOf(double step, double largest)
    {
        const double ShortStep = 0.1;
        return Math.Abs(step) < ShortStep ? 1 + step : Math.Clamp(Math.Exp(step), 1 / largest, largest);
    }

    /// <summary>What is missing to the wanted value of a property, and its slopes with temperature and density.</summary>
    /// <remarks>
    /// In a gas, ln(p) is nearly a straight line over ln(rho). In a liquid the smallest change of density multiplies the pressure or
    /// makes it negative, and there p itself is used.
    /// </remarks>
    private static (double Missing, Gradient Slopes) Linearise(HomogeneousState state, KnownProperty wanted)
    {
        const double LargestOfGas = 5; // d ln p / d ln rho is 1 in an ideal gas, and often more than 100 in a liquid that boils.
        Gradient slopes = state.GradientOf(wanted.Property);
        double value = state[wanted.Property];
        bool isPressureOfGas = wanted.Property == Property.Pressure && value > 0
            && slopes.Y * state.Density / value is > 0 and < LargestOfGas;
        return (isPressureOfGas ? value * Math.Log(wanted.Value / value) : wanted.Value - value, slopes);
    }
}
