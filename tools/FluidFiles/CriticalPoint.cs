namespace FluidFiles;

/// <summary>
/// Finds the critical point of an equation of state, where the first two derivatives of pressure with respect to density vanish. It
/// differs from the published one in the last digits.
/// </summary>
internal static class CriticalPoint
{
    /// <summary>Relative step of the numerical derivatives. With 31 digits, half of them remain.</summary>
    private const double Step = 1e-15;

    /// <summary>Starts at the reducing point of the equation.</summary>
    public static Equilibrium Find(HelmholtzEquation equation)
    {
        DoubleDouble temperature = equation.ReducingTemperature;
        DoubleDouble delta = 1;
        for (int i = 0; i < 50; i++)
        {
            (DoubleDouble temperatureStep, DoubleDouble densityStep) = NewtonStep(equation, temperature, delta);
            temperature *= 1 + temperatureStep;
            delta *= 1 + densityStep;
            if (Math.Abs(temperatureStep.High) + Math.Abs(densityStep.High) < 1e-24)
            {
                return new Equilibrium(temperature, delta, delta);
            }
        }

        throw new InvalidOperationException("The search for the critical point does not converge.");
    }

    private static (DoubleDouble Temperature, DoubleDouble Density) NewtonStep(
        HelmholtzEquation equation, DoubleDouble temperature, DoubleDouble delta)
    {
        HelmholtzEquation.Isotherm isotherm = equation.At(temperature);
        ResidualEnergy here = isotherm.EnergyAt(delta);
        ResidualEnergy warmer = equation.At(temperature * (1 + (DoubleDouble)Step)).EnergyAt(delta);
        ResidualEnergy denser = isotherm.EnergyAt(delta * (1 + (DoubleDouble)Step));

        DoubleDouble slopeByTemperature = (warmer.PressureSlope - here.PressureSlope) / Step;
        DoubleDouble slopeByDensity = (denser.PressureSlope - here.PressureSlope) / Step;
        DoubleDouble curvatureByTemperature = (warmer.PressureCurvature - here.PressureCurvature) / Step;
        DoubleDouble curvatureByDensity = (denser.PressureCurvature - here.PressureCurvature) / Step;
        DoubleDouble determinant = slopeByTemperature * curvatureByDensity - slopeByDensity * curvatureByTemperature;
        return (
            (slopeByDensity * here.PressureCurvature - curvatureByDensity * here.PressureSlope) / determinant,
            (curvatureByTemperature * here.PressureSlope - slopeByTemperature * here.PressureCurvature) / determinant);
    }
}
