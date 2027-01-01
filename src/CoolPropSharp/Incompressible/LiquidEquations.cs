namespace CoolPropSharp.Incompressible;

/// <summary>All fits of a liquid at one composition, ready to be evaluated.</summary>
internal sealed class LiquidEquations
{
    /// <param name="data">The liquid.</param>
    /// <param name="label">How messages call it.</param>
    /// <param name="fraction">The composition. It has no influence on a pure liquid.</param>
    /// <param name="options">Which fits to use.</param>
    /// <param name="reference">The zero of enthalpy and entropy.</param>
    public LiquidEquations(
        LiquidData data, string label, double fraction, IncompressibleOptions options, ReferencePoint reference)
    {
        Caloric = new CaloricCurves(
            data.DensityFit(options).SeriesAt(fraction, data.MinimumTemperature, data.MaximumTemperature),
            data.HeatCapacityFit(options).SeriesAt(fraction, data.MinimumTemperature, data.MaximumTemperature),
            reference);
        Problem = FindProblem(Caloric, data, label);
        Range = new LiquidRange(data, label, fraction);
        Search = new TemperatureSearch(Caloric, Range);
        Viscosity = data.Viscosity?.AtFraction(fraction);
        ThermalConductivity = data.ThermalConductivity?.AtFraction(fraction);
    }

    /// <summary>
    /// A sentence that says why the fits cannot be used at this composition, or null when they can. All liquids of the library
    /// can be used in their whole range.
    /// </summary>
    public string? Problem { get; }

    /// <summary>Density, heat capacity, enthalpy and entropy.</summary>
    public CaloricCurves Caloric { get; }

    /// <summary>Where the liquid exists.</summary>
    public LiquidRange Range { get; }

    /// <summary>Finds the temperature from other properties.</summary>
    public TemperatureSearch Search { get; }

    /// <summary>Viscosity in Pa·s as a function of the temperature in K, or null when it is not known.</summary>
    public Func<double, double>? Viscosity { get; }

    /// <summary>Conductivity in W/(m·K) as a function of the temperature in K, or null when it is not known.</summary>
    public Func<double, double>? ThermalConductivity { get; }

    /// <summary>Checks the ends of the range of temperature, where a wrong fit goes astray first.</summary>
    private static string? FindProblem(CaloricCurves caloric, LiquidData data, string label)
    {
        foreach (double temperature in new[] { data.MinimumTemperature, data.MaximumTemperature })
        {
            (double density, double heatCapacity) = (caloric.DensityAt(temperature), caloric.HeatCapacityAt(temperature));
            if (!(density > 0 && heatCapacity > 0))
            {
                return InvariantText.Of($"The fits of {label} are not valid: they give {density:G5} kg/m³ and "
                    + $"{heatCapacity:G5} J/(kg·K) at {temperature:G8} K. Probably \"xmin\" or \"xmax\" is wrong or missing.");
            }
        }

        return null;
    }
}
