using System.Runtime.CompilerServices;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Helmholtz;

/// <summary>An equation of state at one temperature as a function of the density.</summary>
/// <remarks>
/// A search for a density asks for many pressures of the same temperature. So everything that depends on the temperature alone
/// is calculated once: the residual part when the object is created, and the ideal-gas part with the first state, because the
/// pressure does not need it. The last state is remembered as well: who checks the result of a search and who uses it both ask for
/// the same one.
/// </remarks>
internal sealed class EquationAtTemperature(
    EquationOfState equation, EnergyAtTemperature residual, double temperature)
{
    /// <summary>
    /// Several threads can use the object at once. That is safe without a lock: the reference is replaced in one step, and
    /// <see cref="StateAt"/> compares the density before it uses the state.
    /// </summary>
    private HomogeneousState? _lastState;

    /// <summary>
    /// The ideal-gas part at the reducing density, or null as long as nobody has asked for a state. It is replaced in one step as
    /// well, and every thread calculates the same one.
    /// </summary>
    private StrongBox<HelmholtzDerivatives>? _ideal;

    /// <summary>In K.</summary>
    public double Temperature => temperature;

    /// <summary>Returns the pressure and its derivatives with respect to density.</summary>
    /// <param name="density">In mol/m³, positive.</param>
    public PressureAndSlopes PressureAt(double density)
    {
        DensityDerivatives alpha = residual.AlongDensityAt(density / equation.ReducingDensity);
        double idealPressure = density * equation.GasConstant * temperature;
        double perDensity = 1 / density;
        double slope = idealPressure * perDensity;
        double curvature = slope * perDensity;
        return new PressureAndSlopes(
            Pressure: idealPressure * (1 + alpha.First),
            First: slope * (1 + 2 * alpha.First + alpha.Second),
            Second: curvature * (2 * alpha.First + 4 * alpha.Second + alpha.Third),
            Third: curvature * perDensity * (6 * alpha.Second + 6 * alpha.Third + alpha.Fourth));
    }

    /// <summary>
    /// Returns the properties of the fluid when it fills its volume uniformly. Whether it would rather split into
    /// liquid and vapour is not checked.
    /// </summary>
    /// <param name="density">In mol/m³, positive.</param>
    public HomogeneousState StateAt(double density)
    {
        if (_lastState is { } last && last.Density == density)
        {
            return last;
        }

        var state = new HomogeneousState(
            equation, temperature, density, Ideal, residual.UsualAt(density / equation.ReducingDensity));
        _lastState = state;
        return state;
    }

    /// <summary>
    /// Returns only the energies of <see cref="StateAt"/>. They are the same numbers, and take less than half the time.
    /// </summary>
    /// <param name="density">In mol/m³, positive.</param>
    public UniformEnergies EnergiesAt(double density)
    {
        if (_lastState is { } last && last.Density == density)
        {
            return last.Energies;
        }

        double delta = density / equation.ReducingDensity;
        ref readonly HelmholtzDerivatives ideal = ref Ideal.Value;
        return new UniformEnergies(
            equation.GasConstant,
            temperature,
            ideal.Value + ideal.Delta * Math.Log(delta),
            ideal.Tau,
            residual.EnergiesAt(delta));
    }

    private StrongBox<HelmholtzDerivatives> Ideal =>
        _ideal ??= new StrongBox<HelmholtzDerivatives>(equation.IdealAt(temperature, equation.ReducingDensity));

    /// <summary>
    /// The residual Helmholtz energy with the derivatives that <see cref="HelmholtzDerivatives"/> calls the usual ones,
    /// multiplied by powers of tau and delta.
    /// </summary>
    /// <param name="density">In mol/m³, positive.</param>
    public HelmholtzDerivatives ResidualAt(double density) => residual.UsualAt(density / equation.ReducingDensity);

    /// <summary>
    /// p / (rho_r·R·T) as a function of delta = rho / rho_r, represented by a Chebyshev series on an interval of delta. A fit asks
    /// for the same few intervals for every composition and temperature, and what was calculated there before is used again.
    /// </summary>
    /// <param name="lower">Start of the interval, not negative.</param>
    /// <param name="upper">End of the interval.</param>
    /// <param name="degree">The degree of the polynomial.</param>
    public ChebyshevSeries ReducedPressureOn(double lower, double upper, int degree)
    {
        double[] coefficients = residual.SeriesForFit(lower, upper, degree);

        // The ideal gas: delta itself, a straight line.
        coefficients[0] += (lower + upper) / 2;
        coefficients[1] += (upper - lower) / 2;
        return new ChebyshevSeries(lower, upper, coefficients);
    }
}
