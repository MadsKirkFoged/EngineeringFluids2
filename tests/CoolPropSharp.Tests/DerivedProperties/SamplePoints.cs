namespace CoolPropSharp.Tests.DerivedProperties;

/// <summary>Reproducible random states without an interface between liquid and vapour.</summary>
internal static class SamplePoints
{
    public const string Models =
        "Water;CarbonDioxide;Helium;Ammonia;R134a;n-Dodecane;ParaHydrogen;R410A;"
        + "Methane[0.7]&Ethane[0.2]&Nitrogen[0.1];CarbonDioxide[0.6]&Water[0.4];Ammonia[0.5]&Water[0.5];"
        + "GERG2008::Methane[0.9]&Hydrogen[0.1];PR::Propane;SRK::Methane[0.5]&n-Butane[0.5]";

    /// <summary>
    /// Mechanically stable states from thin gases to dense liquids. Some are metastable, which makes no difference for an equation.
    /// </summary>
    public static IEnumerable<(double Temperature, double Density)> Of(string name, int count)
    {
        FluidModel model = Fluid.Load(name);

        // Cubic equations are not reduced by anything near a critical point, so the usual equation of the same fluid gives the scale.
        FluidModel scale = Fluid.Load(name.Split("::")[^1]);
        double critical = scale.Constant(Property.ReducingTemperature);
        double criticalDensity = scale.Constant(Property.ReducingMolarDensity);
        var random = new Random(5);
        while (count > 0)
        {
            double temperature = critical * (0.7 + 1.3 * random.NextDouble());
            double density = criticalDensity * Math.Pow(10, -3 + 3.4 * random.NextDouble());
            FluidState state = model.StateAt(
                Property.Temperature, temperature, Property.MolarDensity, density, Phase.Gas);
            double stiffness = state.PartialDerivative(
                Property.Pressure, Property.MolarDensity, Property.Temperature) / (8.314 * temperature);
            if (stiffness > 0.05 && state[Property.MolarIsochoricHeatCapacity] > 0)
            {
                count--;
                yield return (temperature, density);
            }
        }
    }
}
