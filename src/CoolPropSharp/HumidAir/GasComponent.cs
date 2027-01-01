using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.HumidAir;

/// <summary>
/// One of the two gases that humid air consists of. Its virial coefficients and its properties as an ideal gas come
/// from the reference equation of state of the pure fluid.
/// </summary>
internal sealed class GasComponent
{
    /// <summary>
    /// The virial coefficients are defined at zero density, where the equation of state cannot be evaluated. This
    /// reduced density is close enough.
    /// </summary>
    private const double NearlyZero = 1e-12;

    private readonly EquationOfState _equation;
    private readonly Convention _convention;
    private readonly double _enthalpyShift;
    private readonly double _entropyShift;

    /// <param name="equation">The equation of state of the pure fluid.</param>
    /// <param name="convention">Gas constants and zero points of the humid-air model.</param>
    public GasComponent(EquationOfState equation, Convention convention)
    {
        _equation = equation;
        _convention = convention;

        GasComponentState reference = At(convention.ReferenceTemperature);
        _enthalpyShift = convention.ReferenceEnthalpy - reference.Enthalpy;
        _entropyShift = convention.ReferenceEntropy - reference.EntropyAt(convention.ReferenceDensity);
    }

    /// <summary>
    /// Returns everything that the humid-air model needs to know about the gas at a temperature in K.
    /// </summary>
    /// <remarks>
    /// All of it follows from a single evaluation of the equation of state, because the density only appears as its
    /// logarithm in the ideal-gas part. The two parts of the equation are asked for separately, because the residual one is
    /// needed with more derivatives than a <see cref="HomogeneousState"/> calculates at first.
    /// </remarks>
    public GasComponentState At(double temperature)
    {
        // The derivatives are multiplied by powers of tau and delta. So those by delta, divided by the density as often, are
        // the virial coefficients.
        double density = NearlyZero * _equation.ReducingDensity;
        HelmholtzDerivatives ideal = _equation.IdealAt(temperature, density);
        HelmholtzDerivatives residual = _equation.ResidualAt(temperature, density);

        double enthalpyR = _convention.EnthalpyGasConstant;
        double entropyR = _convention.EntropyGasConstant;
        return new GasComponentState(
            SecondVirial: VirialCoefficient(residual.Delta, residual.DeltaTau, residual.DeltaTauTau, density),
            ThirdVirial: VirialCoefficient(
                residual.DeltaDelta, residual.DeltaDeltaTau, residual.DeltaDeltaTauTau, density * density),
            Enthalpy: enthalpyR * temperature * (1 + ideal.Tau) + _enthalpyShift,
            IsobaricHeatCapacity: enthalpyR * (1 - ideal.TauTau),
            EntropyAtUnitDensity: entropyR * (ideal.Tau - ideal.Value + Math.Log(density)) + _entropyShift,
            entropyR);

        // Turns the derivatives with respect to tau into derivatives with respect to temperature.
        TemperatureFunction VirialCoefficient(double value, double perTau, double perTauTau, double unit) => new(
            value / unit,
            -perTau / (temperature * unit),
            (2 * perTau + perTauTau) / (temperature * temperature * unit));
    }

    /// <summary>Gas constants and zero points that the humid-air model has chosen for a component.</summary>
    /// <param name="EnthalpyGasConstant">Used for the enthalpy, in J/(mol·K).</param>
    /// <param name="EntropyGasConstant">Used for the entropy, in J/(mol·K).</param>
    /// <param name="ReferenceTemperature">In K.</param>
    /// <param name="ReferenceDensity">In mol/m³.</param>
    /// <param name="ReferenceEnthalpy">Enthalpy of the ideal gas at the reference temperature, in J/mol.</param>
    /// <param name="ReferenceEntropy">
    /// Entropy of the ideal gas at the reference temperature and density, in J/(mol·K).
    /// </param>
    public sealed record Convention(
        double EnthalpyGasConstant,
        double EntropyGasConstant,
        double ReferenceTemperature,
        double ReferenceDensity,
        double ReferenceEnthalpy,
        double ReferenceEntropy);
}

/// <summary>Properties of a pure gas that depend on temperature only, or on density in a simple way.</summary>
/// <param name="SecondVirial">Second virial coefficient in m³/mol.</param>
/// <param name="ThirdVirial">Third virial coefficient in m⁶/mol².</param>
/// <param name="Enthalpy">Of the ideal gas, in J/mol.</param>
/// <param name="IsobaricHeatCapacity">Of the ideal gas, in J/(mol·K).</param>
/// <param name="EntropyAtUnitDensity">Of the ideal gas at 1 mol/m³, in J/(mol·K).</param>
/// <param name="EntropyGasConstant">The gas constant for the entropy, in J/(mol·K).</param>
internal readonly record struct GasComponentState(
    TemperatureFunction SecondVirial,
    TemperatureFunction ThirdVirial,
    double Enthalpy,
    double IsobaricHeatCapacity,
    double EntropyAtUnitDensity,
    double EntropyGasConstant)
{
    /// <summary>Returns the entropy in J/(mol·K) of the ideal gas at a density in mol/m³.</summary>
    public double EntropyAt(double density) => EntropyAtUnitDensity - EntropyGasConstant * Math.Log(density);
}
