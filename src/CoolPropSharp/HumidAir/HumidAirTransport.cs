namespace CoolPropSharp.HumidAir;

/// <summary>Viscosity and thermal conductivity of the two gases in humid air.</summary>
/// <param name="air">Equations of dry air.</param>
/// <param name="water">
/// Equations of water without checks of the range, because vapour of less than about 60 Pa is an extrapolation.
/// </param>
internal sealed class HumidAirTransport(PureFluidModel air, PureFluidModel water)
{
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <remarks>
    /// Pure water vapour does not exist at the temperature and pressure of ordinary air, where it would condense. The
    /// model takes saturated vapour of the same pressure instead, whatever the temperature. This is good for air with
    /// little water, but not for hot and very wet air: see 06-BUG-7 in docs/DIFFERENCES.md.
    /// </remarks>
    public TransportOfComponents At(double temperature, double pressure) => new(
        air.StateAt(Property.Temperature, temperature, Property.Pressure, pressure),
        water.StateAt(Property.Pressure, pressure, Property.MolarQuality, 1),
        air.MolarMass / water.MolarMass);
}

/// <summary>Transport properties of dry air and of water vapour, and the rule to mix them.</summary>
/// <remarks>
/// C. R. Wilke, J. Chem. Phys. 18 (1950) 517, as used for humid air by P. T. Tsilingiris, Energy Convers. Manage. 49
/// (2008) 1098. The factors with the viscosities apply to the conductivity, too.
/// </remarks>
/// <param name="dryAir">Dry air at the temperature and pressure of the humid air.</param>
/// <param name="vapour">Water vapour.</param>
/// <param name="massRatio">Molar mass of air divided by that of water.</param>
internal sealed class TransportOfComponents(PureFluidState dryAir, PureFluidState vapour, double massRatio)
{
    // Each pair is calculated when it is first needed. In Pa·s and W/(m·K).
    private readonly Lazy<(double Air, double Water)> _viscosity = new(() => (dryAir.Viscosity, vapour.Viscosity));
    private readonly Lazy<(double Air, double Water)> _conductivity =
        new(() => (dryAir.ThermalConductivity, vapour.ThermalConductivity));

    /// <param name="y">Mole fraction of water.</param>
    public double ViscosityWith(double y) => Mix(_viscosity.Value, y);

    /// <param name="y">Mole fraction of water.</param>
    public double ConductivityWith(double y) => Mix(_conductivity.Value, y);

    private double Mix((double Air, double Water) property, double y)
    {
        double x = 1 - y;
        double viscosityRatio = _viscosity.Value.Air / _viscosity.Value.Water;
        double airWithWater = Interaction(viscosityRatio, massRatio);
        double waterWithAir = Interaction(1 / viscosityRatio, 1 / massRatio);
        return x * property.Air / (x + y * airWithWater) + y * property.Water / (y + x * waterWithAir);
    }

    /// <summary>How much collisions with the other kind of molecule hinder the transport.</summary>
    private static double Interaction(double viscosityRatio, double massRatio)
    {
        double sum = 1 + Math.Sqrt(viscosityRatio) * Math.Pow(massRatio, -0.25);
        return sum * sum / Math.Sqrt(8 * (1 + massRatio));
    }
}
