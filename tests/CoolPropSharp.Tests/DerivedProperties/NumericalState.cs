namespace CoolPropSharp.Tests.DerivedProperties;

/// <summary>Derivatives of a fluid at one temperature and density, from the differences between neighbouring states.</summary>
/// <param name="model">The fluid.</param>
/// <param name="temperature">In K.</param>
/// <param name="density">In mol/m³.</param>
internal sealed class NumericalState(FluidModel model, double temperature, double density)
{
    private const double Step = 1e-3;

    /// <summary>How much x changes with y while z stays the same.</summary>
    public double Derivative(Property x, Property y, Property z)
    {
        (double xT, double xD) = Slopes(x);
        (double yT, double yD) = Slopes(y);
        (double zT, double zD) = Slopes(z);
        return (xT * zD - xD * zT) / (yT * zD - yD * zT);
    }

    private (double WithTemperature, double WithDensity) Slopes(Property property) =>
        (Slope(property, temperature * Step, 0), Slope(property, 0, density * Step));

    /// <summary>The five-point formula, whose error is of the fourth order.</summary>
    private double Slope(Property property, double temperatureStep, double densityStep)
    {
        double At(int steps) => model.StateAt(
            Property.Temperature, temperature + steps * temperatureStep,
            Property.MolarDensity, density + steps * densityStep,
            Phase.Gas)[property];

        return (8 * (At(1) - At(-1)) - (At(2) - At(-2))) / (12 * (temperatureStep + densityStep));
    }
}
