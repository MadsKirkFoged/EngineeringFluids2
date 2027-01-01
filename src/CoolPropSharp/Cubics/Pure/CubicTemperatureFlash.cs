using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Cubics;

/// <summary>Finds the state of a pure fluid for a temperature and pressure, density, entropy or internal energy.</summary>
internal sealed class CubicTemperatureFlash(PureCubic fluid)
{
    private readonly EquationOfState _equation = fluid.Equation;
    private readonly FluidLimits _limits = fluid.Limits;

    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="imposedPhase">The phase if it is known; it is not checked then.</param>
    public FlashResult SolveWithPressure(double temperature, double pressure, Phase? imposedPhase)
    {
        double density = imposedPhase is { } phase
            ? DensityOfPhase(temperature, pressure, phase)
            : fluid.StableDensity(temperature, pressure);
        return new FlashResult(
            temperature, pressure, density, imposedPhase ?? _limits.PhaseOf(temperature, pressure, density));
    }

    /// <summary>
    /// If only one density leads to the pressure, the name of the phase does not matter. Otherwise it must tell whether the
    /// thinnest or the densest fluid is meant.
    /// </summary>
    private double DensityOfPhase(double temperature, double pressure, Phase phase)
    {
        if (phase == Phase.TwoPhase)
        {
            throw new UnsupportedInputException(
                "Pressure and temperature do not determine a mixture of liquid and vapour. Give the vapour quality together "
                + "with one of them.");
        }

        IReadOnlyList<double> densities = fluid.DensitiesAt(temperature, pressure);
        return phase switch
        {
            _ when densities.Count == 1 => densities[0],
            Phase.Gas or Phase.SupercriticalGas => densities[0],
            Phase.Liquid or Phase.SupercriticalLiquid => densities[^1],
            _ => throw new UnsupportedInputException(
                $"At {temperature} K and {pressure} Pa both a liquid and a gas can exist. The imposed phase {phase} does not "
                + $"tell which of them is meant."),
        };
    }

    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <param name="imposedPhase">The phase if it is known; it is not checked then.</param>
    public FlashResult SolveWithDensity(double temperature, double density, Phase? imposedPhase = null)
    {
        if (density >= fluid.DensityOfClosePacking)
        {
            throw new OutOfRangeException(
                $"The density {density} mol/m³ is not possible. The pressure is infinite at {fluid.DensityOfClosePacking} "
                + $"mol/m³.");
        }

        if (imposedPhase == Phase.TwoPhase)
        {
            return ImposedTwoPhase(temperature, phases => phases.QualityAtDensity(density));
        }

        if (imposedPhase is not null || temperature >= _limits.CriticalTemperature)
        {
            return fluid.SinglePhase(temperature, density, imposedPhase);
        }

        if (!fluid.Saturation.Covers(temperature))
        {
            return fluid.RequireStable(fluid.SinglePhase(temperature, density));
        }

        SaturatedPhases phases = fluid.Saturation.AtTemperature(temperature);
        return density < phases.Liquid.Density && density > phases.Vapour.Density
            ? FlashResult.TwoPhase(_equation, phases, phases.QualityAtDensity(density)) with { Density = density }
            : fluid.SinglePhase(temperature, density);
    }

    /// <summary>
    /// At constant temperature, entropy and internal energy fall steadily when the density rises. So they tell without any
    /// search whether the fluid boils.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="property">Molar entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    /// <param name="imposedPhase">
    /// The phase if it is known. A liquid or a gas may then be metastable, but not unstable.
    /// </param>
    public FlashResult SolveWithEnergy(
        double temperature, Property property, double value, Phase? imposedPhase = null)
    {
        ThrowIfImpossible(imposedPhase, temperature);
        if (imposedPhase == Phase.TwoPhase)
        {
            return ImposedTwoPhase(temperature, phases => PureCubic.QualityOf(
                new TwoPhaseProperties(_equation, phases, quality: 0), property, value));
        }

        if (imposedPhase is null && temperature < _limits.CriticalTemperature && fluid.Saturation.Covers(temperature))
        {
            var phases = new TwoPhaseProperties(_equation, fluid.Saturation.AtTemperature(temperature), quality: 0);
            double quality = PureCubic.QualityOf(phases, property, value);
            if (quality is >= 0 and <= 1)
            {
                return FlashResult.TwoPhase(new TwoPhaseProperties(phases, quality));
            }
        }

        double density = property == Property.MolarEntropy
            ? DensityWithEntropy(temperature, value)
            : fluid.DensityWithInternalEnergy(temperature, value) ?? throw NoSuchState(temperature, property, value);
        FlashResult state = fluid.SinglePhase(temperature, density, imposedPhase);
        if (imposedPhase is { } phase)
        {
            return IsPossible(state, phase)
                ? state
                : throw new OutOfRangeException(
                    $"The phase was imposed as {phase}, but at {temperature} K a uniform fluid with {property} = {value} is "
                    + $"not in this phase.");
        }

        return temperature < _limits.TripleTemperature ? fluid.RequireStable(state) : state;
    }

    /// <summary>
    /// Below the critical temperature, the unstable region around the critical density separates liquid from gas.
    /// </summary>
    private bool IsPossible(FlashResult state, Phase phase)
    {
        if (state.Temperature >= _limits.CriticalTemperature)
        {
            return true;
        }

        bool isLiquid = phase is Phase.Liquid or Phase.SupercriticalLiquid;
        return state.Density > _limits.CriticalDensity == isLiquid
            && _equation.PressureAt(state.Temperature, state.Density).First > 0;
    }

    /// <summary>The phases that only exist above the critical temperature cannot be imposed below it.</summary>
    private void ThrowIfImpossible(Phase? imposedPhase, double temperature)
    {
        bool isPossible = imposedPhase
            is null or Phase.Liquid or Phase.SupercriticalLiquid or Phase.Gas or Phase.TwoPhase;
        if (!isPossible && temperature < _limits.CriticalTemperature)
        {
            throw new UnsupportedInputException(
                $"The phase {imposedPhase} cannot be imposed at {temperature} K, below the critical temperature of "
                + $"{_limits.CriticalTemperature} K.");
        }
    }

    private FlashResult ImposedTwoPhase(double temperature, Func<SaturatedPhases, double> qualityIn)
    {
        SaturatedPhases phases = fluid.Saturation.AtTemperature(temperature);
        double quality = qualityIn(phases);
        return quality is >= 0 and <= 1
            ? FlashResult.TwoPhase(_equation, phases, quality)
            : throw new OutOfRangeException(
                $"The phase was imposed as two-phase, but at {temperature} K no mixture of liquid and vapour has the given "
                + $"property. It would need the vapour quality {quality}.");
    }

    /// <summary>
    /// The unknown is the logarithm of the free volume v - (b - c). The entropy is nearly a linear function of it, both for a
    /// thin gas and for a compressed liquid.
    /// </summary>
    private double DensityWithEntropy(double temperature, double entropy)
    {
        const double Accuracy = 1e-13;
        const double LargestGasVolume = 1e30; // In m³/mol.
        const double SmallestFreeVolume = 1e-12; // As a fraction of the volume of close packing.
        double packed = 1 / fluid.DensityOfClosePacking;

        RisingRoot root = RisingFunction.FindRoot(
            logarithm =>
            {
                double freeVolume = Math.Exp(logarithm);
                double density = 1 / (packed + freeVolume);
                HomogeneousState state = _equation.At(temperature, density);
                double slope = state.GradientOf(Property.MolarEntropy).Y * -density * density * freeVolume;
                return (state.Entropy - entropy, slope);
            },
            Math.Log(SmallestFreeVolume * packed),
            Math.Log(LargestGasVolume),
            Math.Log(1 / _limits.CriticalDensity),
            residualTolerance: Accuracy * _equation.GasConstant);
        return root.Position == RootPosition.InRange
            ? 1 / (packed + Math.Exp(root.X))
            : throw NoSuchState(temperature, Property.MolarEntropy, entropy);
    }

    private static OutOfRangeException NoSuchState(double temperature, Property property, double value) =>
        new($"At {temperature} K, no density gives {property} = {value}.");
}
