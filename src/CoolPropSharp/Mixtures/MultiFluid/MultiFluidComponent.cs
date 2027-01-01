using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.MultiFluid;

/// <summary>A component of a multi-fluid equation: the equation of state of the pure substance.</summary>
internal sealed record MultiFluidComponent
{
    /// <summary>What the solvers need to know.</summary>
    public required MixtureComponent Description { get; init; }

    /// <summary>The ideal-gas part as a function of T_r,i / T and rho / rho_r,i.</summary>
    public required HelmholtzEnergy IdealGas { get; init; }

    /// <summary>The residual part. In a mixture it is evaluated with the tau and delta of the mixture.</summary>
    public required HelmholtzEnergy Residual { get; init; }

    /// <summary>
    /// The equation is used up to this multiple of the reducing density. Far below their freezing points, liquid alkanes are
    /// more than 4 times as dense. Beyond 4.5, more artefacts begin: in the equations of R404A and R507A the pressure falls
    /// again, so that their real liquid would not be recognised at 86 K.
    /// </summary>
    public double HighestReducedDensity { get; init; } = 4.5;

    /// <summary>The gas constant of this equation in J/(mol·K).</summary>
    public required double GasConstant { get; init; }

    /// <summary>In K.</summary>
    public required double ReducingTemperature { get; init; }

    /// <summary>In mol/m³.</summary>
    public required double ReducingDensity { get; init; }

    /// <summary>The range of the equation.</summary>
    public required MixtureLimits Limits { get; init; }

    /// <summary>Takes the equation from the data of a pure fluid.</summary>
    public static MultiFluidComponent Create(FluidData fluid)
    {
        EquationOfStateData equation = fluid.EquationOfState;
        var component = new MultiFluidComponent
        {
            Description = new MixtureComponent
            {
                Name = fluid.Identity.Name,
                MolarMass = equation.MolarMass,
                CriticalTemperature = fluid.Critical.Temperature,
                CriticalPressure = fluid.Critical.Pressure,
                CriticalDensity = fluid.Critical.MolarDensity,
                AcentricFactor = equation.AcentricFactor,
                TripleTemperature = equation.TripleTemperature,
                TriplePressure = equation.TriplePressure,
            },
            IdealGas = HelmholtzEnergyFactory.CreateIdealGas(equation),
            Residual = HelmholtzEnergyFactory.CreateResidual(equation),
            GasConstant = equation.GasConstant,
            ReducingTemperature = equation.Reducing.Temperature,
            ReducingDensity = equation.Reducing.MolarDensity,
            Limits = new MixtureLimits(
                equation.TripleTemperature,
                equation.MaximumTemperature,
                equation.TriplePressure,
                equation.MaximumPressure),
        };
        double highest = ReadyTermData.HighestReducedDensityOf(equation);
        return double.IsFinite(highest) ? component with { HighestReducedDensity = highest } : component;
    }
}
