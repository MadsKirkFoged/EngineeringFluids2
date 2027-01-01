using CoolPropSharp.Data;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Helmholtz;

/// <summary>
/// An equation of state that gives the Helmholtz energy as a function of temperature and density. Every
/// thermodynamic property follows from it by differentiation.
/// </summary>
/// <param name="idealGas">The part of the ideal gas, alpha0.</param>
/// <param name="residual">The part that distinguishes the real fluid from the ideal gas, alphar.</param>
/// <param name="gasConstant">R in J/(mol·K).</param>
/// <param name="molarMass">M in kg/mol.</param>
/// <param name="reducingTemperature">The temperature in K that gives tau = reducingTemperature / T.</param>
/// <param name="reducingDensity">The density in mol/m³ that gives delta = rho / reducingDensity.</param>
internal sealed class EquationOfState(
    HelmholtzEnergy idealGas,
    PreparedEnergy residual,
    double gasConstant,
    double molarMass,
    double reducingTemperature,
    double reducingDensity)
{
    /// <summary>
    /// The reduced density at which the virial coefficients are evaluated. They are defined at zero density, where the
    /// equation cannot be evaluated because of ln(delta).
    /// </summary>
    private const double NearlyZeroDensity = 1e-12;

    /// <summary>Creates the equation from a residual part that is not prepared yet.</summary>
    /// <inheritdoc cref="EquationOfState" path="/param"/>
    public EquationOfState(
        HelmholtzEnergy idealGas,
        HelmholtzEnergy residual,
        double gasConstant,
        double molarMass,
        double reducingTemperature,
        double reducingDensity)
        : this(idealGas, residual.Prepare(), gasConstant, molarMass, reducingTemperature, reducingDensity)
    {
    }

    /// <summary>R in J/(mol·K).</summary>
    public double GasConstant => gasConstant;

    /// <summary>M in kg/mol.</summary>
    public double MolarMass => molarMass;

    /// <summary>In K.</summary>
    public double ReducingTemperature => reducingTemperature;

    /// <summary>In mol/m³.</summary>
    public double ReducingDensity => reducingDensity;

    public static EquationOfState Create(EquationOfStateData data) => new(
        HelmholtzEnergyFactory.CreateIdealGas(data),
        HelmholtzEnergyFactory.CreateResidual(data),
        data.GasConstant,
        data.MolarMass,
        data.Reducing.Temperature,
        data.Reducing.MolarDensity);

    /// <summary>Returns the equation as a function of the density alone.</summary>
    /// <param name="temperature">In K, positive.</param>
    public EquationAtTemperature AtTemperature(double temperature) =>
        new(this, residual.At(reducingTemperature / temperature), temperature);

    /// <summary>
    /// Returns the properties of the fluid when it fills its volume uniformly. Whether it would rather split into
    /// liquid and vapour is not checked.
    /// </summary>
    /// <param name="temperature">In K, positive.</param>
    /// <param name="density">In mol/m³, positive.</param>
    public HomogeneousState At(double temperature, double density) => AtTemperature(temperature).StateAt(density);

    /// <summary>
    /// Returns the ideal-gas part only, with all its derivatives, multiplied by powers of tau and delta as in
    /// <see cref="HelmholtzDerivatives.MultipliedByPowersOf"/>.
    /// </summary>
    /// <param name="temperature">In K, positive.</param>
    /// <param name="density">In mol/m³, positive.</param>
    public HelmholtzDerivatives IdealAt(double temperature, double density)
    {
        double tau = reducingTemperature / temperature;
        double delta = density / reducingDensity;
        return idealGas.At(tau, delta).MultipliedByPowersOf(tau, delta);
    }

    /// <summary>
    /// Returns the residual part only, with all its derivatives, multiplied by powers of tau and delta as in
    /// <see cref="HelmholtzDerivatives.MultipliedByPowersOf"/>.
    /// </summary>
    /// <param name="temperature">In K, positive.</param>
    /// <param name="density">In mol/m³, positive.</param>
    public HelmholtzDerivatives ResidualAt(double temperature, double density) =>
        residual.At(reducingTemperature / temperature).CompleteAt(density / reducingDensity);

    /// <summary>
    /// Returns the pressure and its derivatives with respect to density. For several densities at one temperature,
    /// <see cref="AtTemperature"/> is faster.
    /// </summary>
    /// <param name="temperature">In K, positive.</param>
    /// <param name="density">In mol/m³, positive.</param>
    public PressureAndSlopes PressureAt(double temperature, double density) =>
        AtTemperature(temperature).PressureAt(density);

    /// <summary>
    /// Goes from a usual temperature towards the end of a range and returns where the heat capacity of the ideal gas becomes
    /// negative, or the end of the range. The heat capacity is often a polynomial that was fitted to a small range. Where it
    /// is negative, two temperatures would belong to one energy, and one of them is meaningless.
    /// </summary>
    /// <param name="start">In K. The heat capacity is positive there, or zero if it is not known.</param>
    /// <param name="end">In K.</param>
    public double EndOfPositiveHeatCapacity(double start, double end)
    {
        const int Steps = 200;
        double Capacity(double temperature) => -idealGas.At(reducingTemperature / temperature, 1).TauTau;

        double previous = start;
        for (int i = 1; i <= Steps; i++)
        {
            double temperature = start * Math.Pow(end / start, (double)i / Steps);
            if (Capacity(temperature) < 0)
            {
                return BracketedRoot.Toms748(Capacity, previous, temperature)
                    .Require("the end of the range in which the heat capacity is positive");
            }

            previous = temperature;
        }

        return end;
    }

    /// <summary>
    /// Returns the coefficients of the virial equation p / (rho·R·T) = 1 + B·rho + C·rho² + D·rho³ + E·rho⁴ + ...
    /// </summary>
    /// <remarks>
    /// They are the terms of the Taylor series of d(alphar)/d(delta), so the derivative of order n + 1 is divided by n!.
    /// </remarks>
    /// <param name="temperature">In K, positive.</param>
    public VirialCoefficients VirialCoefficientsAt(double temperature)
    {
        double tau = reducingTemperature / temperature;
        HelmholtzDerivatives alpha =
            residual.At(tau).CompleteAt(NearlyZeroDensity).DividedByPowersOf(tau, NearlyZeroDensity);

        double tauPerTemperature = -tau / temperature;
        double reducingDensitySquared = reducingDensity * reducingDensity;
        return new VirialCoefficients(
            Second: alpha.Delta / reducingDensity,
            Third: alpha.DeltaDelta / reducingDensitySquared,
            SecondPerTemperature: alpha.DeltaTau / reducingDensity * tauPerTemperature,
            ThirdPerTemperature: alpha.DeltaDeltaTau / reducingDensitySquared * tauPerTemperature)
        {
            SecondPerTemperatureSquared =
                SecondTemperatureDerivative(alpha.DeltaTau, alpha.DeltaTauTau) / reducingDensity,
            ThirdPerTemperatureSquared =
                SecondTemperatureDerivative(alpha.DeltaDeltaTau, alpha.DeltaDeltaTauTau) / reducingDensitySquared,
            Fourth = alpha.DeltaDeltaDelta / (2 * reducingDensitySquared * reducingDensity),
            Fifth = alpha.DeltaDeltaDeltaDelta / (6 * reducingDensitySquared * reducingDensitySquared),
        };

        // From tau = T_reducing / T, which has the derivatives -tau/T and 2·tau/T².
        double SecondTemperatureDerivative(double perTau, double perTauSquared) =>
            tauPerTemperature * tauPerTemperature * perTauSquared - 2 * tauPerTemperature / temperature * perTau;
    }

    /// <summary>
    /// Returns the coefficients of the series w² = w0²·(1 + b·rho + c·rho² + ...) for the speed of sound, where w0 is that in the
    /// ideal gas.
    /// </summary>
    /// <param name="temperature">In K, positive.</param>
    public AcousticVirialCoefficients AcousticVirialCoefficientsAt(double temperature) => AcousticVirialCoefficients.From(
        VirialCoefficientsAt(temperature),
        temperature,
        heatCapacityRatio: 1 - 1 / IdealAt(temperature, reducingDensity).TauTau);
}

/// <summary>Pressure in Pa and its derivatives with respect to molar density at constant temperature.</summary>
internal readonly record struct PressureAndSlopes(double Pressure, double First, double Second, double Third);

/// <summary>Virial coefficients and their temperature derivatives.</summary>
/// <param name="Second">B in m³/mol.</param>
/// <param name="Third">C in m⁶/mol².</param>
/// <param name="SecondPerTemperature">dB/dT in m³/(mol·K).</param>
/// <param name="ThirdPerTemperature">dC/dT in m⁶/(mol²·K).</param>
internal readonly record struct VirialCoefficients(
    double Second, double Third, double SecondPerTemperature, double ThirdPerTemperature)
{
    /// <summary>d²B/dT² in m³/(mol·K²).</summary>
    public double SecondPerTemperatureSquared { get; init; }

    /// <summary>d²C/dT² in m⁶/(mol²·K²).</summary>
    public double ThirdPerTemperatureSquared { get; init; }

    /// <summary>D in m⁹/mol³.</summary>
    public double Fourth { get; init; }

    /// <summary>E in m¹²/mol⁴.</summary>
    public double Fifth { get; init; }
}
