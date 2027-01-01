namespace CoolPropSharp.Tests.Incompressible;

/// <summary>Shorthand for creating states, and samples that cover every liquid.</summary>
internal static class Liquids
{
    /// <summary>In Pa.</summary>
    public const double Atmosphere = 101_325;

    /// <summary>A model of a liquid with the given composition, which a pure liquid ignores.</summary>
    public static IncompressibleModel Model(string name, double? fraction = null, bool useOldFits = false) =>
        IncompressibleLiquid.Find(name).CreateModel(
            fraction, new IncompressibleOptions { PreferChebyshevFits = !useOldFits });

    public static IncompressibleState At(this IncompressibleModel model, double temperature, double pressure) =>
        model.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

    /// <summary>The same liquid at another temperature or pressure.</summary>
    public static IncompressibleState Neighbour(
        this IncompressibleState state, double? temperature = null, double? pressure = null) =>
        ((IncompressibleModel)state.Model).At(temperature ?? state.Temperature, pressure ?? state.Pressure);

    /// <summary>For messages of tests that go through many states.</summary>
    public static string Describe(this IncompressibleState state) =>
        $"{state.Model} at {state.Temperature:R} K and {state.Pressure:R} Pa";

    /// <summary>All liquids; solutions at both limits of composition and three times between them.</summary>
    public static IEnumerable<IncompressibleModel> AllModels(bool useOldFits = false) =>
        from liquid in IncompressibleLiquid.All
        from share in liquid.IsSolution ? new[] { 0, 0.21, 0.5, 0.83, 1 } : [0]
        let fraction = liquid.MinimumFraction + share * (liquid.MaximumFraction - liquid.MinimumFraction)
        select Model(liquid.Name, fraction, useOldFits);

    /// <summary>States all over the range of every liquid, at pressures at which it does not boil.</summary>
    /// <remarks>
    /// The lowest and highest temperatures are 0.1 K away from the limits, so that a derivative can be compared with
    /// neighbouring states.
    /// </remarks>
    public static IEnumerable<IncompressibleState> AllStates(bool useOldFits = false) =>
        from model in AllModels(useOldFits)
        let coldest = LowestTemperatureOf(model) + 0.1
        let hottest = model.Liquid.MaximumTemperature - 0.1
        from share in new[] { 0, 0.05, 0.3, 0.55, 0.8, 1 }
        let temperature = coldest + share * (hottest - coldest)
        from pressure in new[] { Atmosphere, 3e6, 3e7 }
        where pressure > 1.01 * BoilingPressure(model, temperature)
        select model.At(temperature, pressure);

    /// <summary>The freezing temperature or, where it is not known or lower, the beginning of the data.</summary>
    public static double LowestTemperatureOf(IncompressibleModel model) => Math.Max(
        model.Liquid.MinimumTemperature,
        model.Liquid.HasFreezingTemperature ? model.Constant(Property.FreezingTemperature) : 0);

    /// <summary>A central difference over four neighbours, 0.02 K apart.</summary>
    public static double Slope(Func<double, double> function, double temperature)
    {
        const double Step = 0.02;
        double Difference(double distance) => function(temperature + distance) - function(temperature - distance);
        return (8 * Difference(Step) - Difference(2 * Step)) / (12 * Step);
    }

    /// <summary>In Pa, or 0 where it is not known.</summary>
    public static double BoilingPressure(IncompressibleModel model, double temperature)
    {
        try
        {
            return model.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0).Pressure;
        }
        catch (PropertyNotAvailableException)
        {
            return 0;
        }
    }
}
