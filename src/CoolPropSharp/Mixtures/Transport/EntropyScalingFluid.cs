using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Transport;

namespace CoolPropSharp.Mixtures.Transport;

/// <summary>A component of a mixture, as entropy scaling sees it.</summary>
/// <remarks>Everything is only looked up when it is needed, because a component can be absent.</remarks>
internal sealed class EntropyScalingFluid
{
    /// <summary>5/16·(k·1 g/mol·1 K/(pi·N_A))^0.5/(1 nm)² in Pa·s: the factor of the kinetic theory.</summary>
    private static readonly double s_kineticFactor = 5.0 / 16 * 1e18
        * Math.Sqrt(EntropyScaling.BoltzmannConstant * 1e-3 / (Math.PI * EntropyScaling.AvogadroConstant));

    private readonly Lazy<EntropyViscosityParameters> _viscosity;
    private readonly Lazy<EntropyConductivityParameters> _conductivity;
    private readonly Lazy<EquationOfState> _equation;

    /// <param name="fluid">The pure fluid. Only its ideal gas and its molar mass are used.</param>
    /// <param name="names">Names of the fluid, if those in its data are not the usual ones.</param>
    public EntropyScalingFluid(FluidData fluid, FluidIdentity? names = null)
    {
        FluidIdentity identity = names ?? fluid.Identity;
        Name = identity.Name;
        MolarMass = fluid.EquationOfState.MolarMass;
        _viscosity = new(() => EntropyScalingTables.Viscosity.Find(identity));
        _conductivity = new(() => EntropyScalingTables.Conductivity.Find(identity));
        _equation = new(() => EquationOfState.Create(fluid.EquationOfState));
    }

    /// <summary>The name for messages.</summary>
    public string Name { get; }

    /// <summary>In kg/mol.</summary>
    public double MolarMass { get; }

    /// <exception cref="PropertyNotAvailableException">There are no parameters for this fluid.</exception>
    public EntropyViscosityParameters Viscosity => _viscosity.Value;

    /// <inheritdoc cref="Viscosity"/>
    public EntropyConductivityParameters Conductivity => _conductivity.Value;

    /// <summary>
    /// Returns the viscosity in Pa·s of the dilute gas at a temperature in K. If it is not given, the published parameters are used.
    /// </summary>
    public Func<double, double>? OwnDiluteViscosity { get; init; }

    /// <summary>The viscosity of the dilute gas in Pa·s.</summary>
    /// <param name="temperature">In K.</param>
    public double DiluteViscosityAt(double temperature) =>
        OwnDiluteViscosity?.Invoke(temperature) ?? KineticViscosityAt(temperature);

    /// <summary>The viscosity of the dilute gas in Pa·s, from the kinetic theory with the published parameters.</summary>
    private double KineticViscosityAt(double temperature)
    {
        Molecule molecule = Viscosity.Molecule;
        return molecule.DiluteViscosity(
            temperature, MolarMass, s_kineticFactor, Molecule.CollisionIntegral(molecule.ReducedTemperature(temperature)));
    }

    /// <summary>The thermal conductivity of the dilute gas in W/(m·K).</summary>
    /// <param name="temperature">In K.</param>
    /// <remarks>
    /// The published polynomial is only used where it was fitted. A little outside it can be negative. A mixture is often colder
    /// than the triple point of a component, where the polynomials begin. There the relation of Eucken, see R. C. Reid, J. M.
    /// Prausnitz and B. E. Poling, The Properties of Gases and Liquids (1987), chapter 10-3, continues the polynomial:
    /// lambda is proportional to eta·(cp + 5/4·R).
    /// </remarks>
    public double DiluteConductivityAt(double temperature)
    {
        EntropyConductivityParameters parameters = Conductivity;
        double nearest = Math.Clamp(temperature, parameters.LowestTemperature, parameters.HighestTemperature);
        double value = 0;
        for (int power = parameters.DiluteGas.Length - 1; power >= 0; power--)
        {
            value = value * nearest + parameters.DiluteGas[power];
        }

        return nearest == temperature ? value : value * EuckenProductAt(temperature) / EuckenProductAt(nearest);
    }

    private double EuckenProductAt(double temperature)
    {
        // The heat capacity of the ideal gas does not depend on the density.
        const double AnyDensity = 1;
        double heatCapacity = _equation.Value.At(temperature, AnyDensity)[Property.IdealGasMolarIsobaricHeatCapacity];
        return DiluteViscosityAt(temperature) * (heatCapacity + 1.25 * _equation.Value.GasConstant);
    }
}
