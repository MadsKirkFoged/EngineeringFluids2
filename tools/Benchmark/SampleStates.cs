namespace CoolPropSharp.Benchmark;

/// <summary>The states that are measured: those in which refrigerants and heat carriers are usually used.</summary>
internal static class SampleStates
{
    /// <summary>
    /// Liquid and gas around the boiling points of three pressures, and two states above the critical pressure.
    /// </summary>
    public static IReadOnlyList<FluidState> OnePhase(PureFluidModel fluid)
    {
        double critical = fluid.Constant(Property.CriticalTemperature);
        double criticalPressure = fluid.Constant(Property.CriticalPressure);
        double coldest = fluid.Constant(Property.TriplePointTemperature) + 1;
        var states = new List<FluidState>
        {
            At(1.1 * critical, 1.3 * criticalPressure),
            At(0.95 * critical, 1.5 * criticalPressure),
        };
        foreach (double boiling in BoilingTemperatures(fluid))
        {
            double pressure = fluid.StateAt(Property.Temperature, boiling, Property.MolarQuality, 0).Pressure;
            foreach (double distance in new[] { -0.08, -0.02, 0.03, 0.12 })
            {
                if (boiling + distance * critical > coldest)
                {
                    states.Add(At(boiling + distance * critical, pressure));
                }
            }
        }

        return states;

        FluidState At(double temperature, double pressure) =>
            fluid.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
    }

    /// <summary>
    /// Two states a little above the critical temperature that are denser than the critical one. A search from enthalpy and entropy
    /// is in danger of looking for boiling states there first.
    /// </summary>
    public static IReadOnlyList<FluidState> DenseSupercritical(PureFluidModel fluid)
    {
        double critical = fluid.Constant(Property.CriticalTemperature);
        double criticalPressure = fluid.Constant(Property.CriticalPressure);
        return
        [
            fluid.StateAt(Property.Temperature, 1.05 * critical, Property.Pressure, 1.5 * criticalPressure),
            fluid.StateAt(Property.Temperature, 1.1 * critical, Property.Pressure, 3 * criticalPressure),
        ];
    }

    /// <summary>Mixtures with little and with much vapour at the same three pressures.</summary>
    public static IReadOnlyList<FluidState> Boiling(PureFluidModel fluid) =>
    [
        .. from temperature in BoilingTemperatures(fluid)
           let pressure = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0).Pressure
           from quality in new[] { 0.1, 0.5, 0.9 }
           select fluid.StateAt(Property.Pressure, pressure, Property.MolarQuality, quality),
    ];

    /// <summary>
    /// A cold liquid with a few bubbles. From enthalpy and entropy it is the hardest kind of mixture to find, because a mixture with a
    /// negative quality at a higher temperature may have the same values.
    /// </summary>
    public static IReadOnlyList<FluidState> FewBubbles(PureFluidModel fluid)
    {
        double temperature = Math.Max(LowestBoilingTemperature(fluid), 0.6 * fluid.Constant(Property.CriticalTemperature));
        double pressure = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0).Pressure;
        return
        [
            .. from quality in new[] { 0.02, 0.05 }
               select fluid.StateAt(Property.Pressure, pressure, Property.MolarQuality, quality),
        ];
    }

    /// <summary>Six states of an incompressible liquid around room temperature.</summary>
    public static IReadOnlyList<FluidState> Liquid(FluidModel liquid) =>
    [
        .. from temperature in new[] { 273.15, 293.15, 303.15 }
           from pressure in new[] { 2e5, 8e5 }
           select liquid.StateAt(Property.Temperature, temperature, Property.Pressure, pressure),
    ];

    private static IEnumerable<double> BoilingTemperatures(PureFluidModel fluid)
    {
        double critical = fluid.Constant(Property.CriticalTemperature);
        double lowest = LowestBoilingTemperature(fluid);
        return new[] { 0.7, 0.8, 0.9 }.Select(reduced => Math.Max(lowest, reduced * critical));
    }

    /// <summary>The lowest temperature that is measured, in K.</summary>
    private static double LowestBoilingTemperature(PureFluidModel fluid)
    {
        double critical = fluid.Constant(Property.CriticalTemperature);
        double triple = fluid.Constant(Property.TriplePointTemperature);

        // Helium boils in a range of only 3 K.
        return triple + Math.Min(5, 0.1 * (critical - triple));
    }
}
