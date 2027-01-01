using static CoolPropSharp.HumidAir.HumidAirConstants;

namespace CoolPropSharp.HumidAir;

/// <summary>
/// One temperature and one pressure, with everything that follows from these two alone and not from the amount of
/// water.
/// </summary>
/// <remarks>
/// This is the expensive part of a calculation. Every value is calculated when it is first needed, and only once. All
/// humid air with this temperature and pressure can share it.
/// </remarks>
internal sealed class Conditions
{
    private readonly Lazy<GasComponentState> _air;
    private readonly Lazy<GasComponentState> _water;
    private readonly Lazy<CrossVirialCoefficients> _crossVirials;
    private readonly Lazy<CondensedPhase> _condensed;
    private readonly Lazy<double> _saturatedWaterFraction;
    private readonly Lazy<double> _molarVolumeOfDryAir;
    private readonly Lazy<TransportOfComponents> _transport;

    /// <exception cref="OutOfRangeException">Temperature or pressure is not positive.</exception>
    public Conditions(HumidAirEquations equations, double temperature, double pressure)
    {
        if (!(temperature > 0 && pressure > 0))
        {
            throw new OutOfRangeException(
                $"Humid air needs a positive temperature and pressure, not {temperature} K and {pressure} Pa.");
        }

        Equations = equations;
        Temperature = temperature;
        Pressure = pressure;

        _air = new(() => equations.Air.At(temperature));
        _water = new(() => equations.Water.At(temperature));
        _crossVirials = new(() => CrossVirialCoefficients.At(temperature));
        _condensed = new(() => equations.CondensedWater.PhaseAt(temperature, pressure));
        _saturatedWaterFraction = new(() =>
            EnhancementFactor.At(this) * equations.CondensedWater.SaturationPressureAt(temperature) / pressure);
        _molarVolumeOfDryAir = new(() =>
            new VirialEquation(temperature, Air.SecondVirial, Air.ThirdVirial, GasConstantOfAir)
                .MolarVolumeOfGas(pressure));
        _transport = new(() => equations.Transport.At(temperature, pressure));
    }

    public HumidAirEquations Equations { get; }

    /// <summary>In K.</summary>
    public double Temperature { get; }

    /// <summary>In Pa.</summary>
    public double Pressure { get; }

    /// <summary>Properties of the pure air.</summary>
    public GasComponentState Air => _air.Value;

    /// <summary>Properties of the pure water vapour.</summary>
    public GasComponentState Water => _water.Value;

    public CrossVirialCoefficients CrossVirials => _crossVirials.Value;

    /// <summary>The liquid water or ice at the surface of which the air is saturated.</summary>
    public CondensedPhase Condensed => _condensed.Value;

    /// <summary>Enthalpy of this water in J/kg.</summary>
    public double CondensedEnthalpy => Equations.CondensedWater.EnthalpyOf(Condensed, Temperature, Pressure);

    /// <summary>
    /// Mole fraction of water in saturated air. It is larger than 1 where water boils, because no air is saturated
    /// there.
    /// </summary>
    public double SaturatedWaterFraction => _saturatedWaterFraction.Value;

    /// <summary>In m³/mol.</summary>
    public double MolarVolumeOfDryAir => _molarVolumeOfDryAir.Value;

    /// <summary>Viscosity and conductivity of both gases.</summary>
    public TransportOfComponents Transport => _transport.Value;

    /// <summary>Returns the equation of state of the mixture.</summary>
    /// <param name="y">Mole fraction of water.</param>
    public VirialEquation MixtureWith(double y)
    {
        double x = 1 - y;
        CrossVirialCoefficients cross = CrossVirials;
        return new VirialEquation(
            Temperature,
            x * x * Air.SecondVirial + 2 * x * y * cross.AirWater + y * y * Water.SecondVirial,
            x * x * x * Air.ThirdVirial
                + 3 * x * x * y * cross.AirAirWater
                + 3 * x * y * y * cross.AirWaterWater
                + y * y * y * Water.ThirdVirial);
    }
}
