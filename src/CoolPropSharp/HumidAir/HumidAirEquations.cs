namespace CoolPropSharp.HumidAir;

/// <summary>
/// The parts of the humid-air model: the equations of its two gases, of condensed water, and for transport properties.
/// It never changes and can be shared between threads.
/// </summary>
internal sealed class HumidAirEquations
{
    private static readonly Lazy<HumidAirEquations> s_shared = new(() => new HumidAirEquations());

    public HumidAirEquations()
    {
        // Fluids or reference states that a user has changed must not have an influence. So the shipped data are used.
        PureFluidModel air = Fluid.LoadPure("Air");
        PureFluidModel water = Fluid.LoadPure("Water");
        PureFluidModel uncheckedWater = Fluid.LoadPure("Water", new PureFluidOptions { CheckLimits = false });

        Air = new GasComponent(air.Equations.Equation, ZeroPoints.Air);
        Water = new GasComponent(water.Equations.Equation, ZeroPoints.Water);
        CondensedWater = new CondensedWater(water, uncheckedWater);
        Transport = new HumidAirTransport(air, uncheckedWater);
    }

    /// <summary>One instance for all calculations, because reading the equations takes some time.</summary>
    public static HumidAirEquations Shared => s_shared.Value;

    public GasComponent Air { get; }

    public GasComponent Water { get; }

    public CondensedWater CondensedWater { get; }

    public HumidAirTransport Transport { get; }

    /// <summary>Returns the starting point of every calculation for a temperature in K and a pressure in Pa.</summary>
    public Conditions At(double temperature, double pressure) => new(this, temperature, pressure);
}
