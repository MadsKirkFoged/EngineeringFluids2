using System.Runtime.CompilerServices;

namespace CoolPropSharp.Helmholtz;

/// <summary>
/// The thermodynamic properties of a fluid that fills its volume uniformly: a gas, a liquid, or one of the two phases
/// of a boiling fluid.
/// </summary>
/// <remarks>
/// <para>
/// The formulas are those of W. Wagner and A. Pruß, J. Phys. Chem. Ref. Data 31 (2002) 387, table 6.3. They use the
/// derivatives of the reduced Helmholtz energy multiplied by powers of delta and tau, see
/// <see cref="HelmholtzDerivatives.MultipliedByPowersOf"/>.
/// </para>
/// <para>
/// Derivatives with respect to temperature and density, and properties that combine several others, are in the other parts of this class.
/// </para>
/// </remarks>
internal sealed partial class HomogeneousState
{
    private readonly EquationOfState _equation;

    /// <summary>
    /// The ideal-gas part at the reducing density, multiplied by powers of delta and tau. It depends on the density only through
    /// the summand ln(delta), whose derivatives are constant in this form. So all states of one temperature share this object, and
    /// only the value differs: see <see cref="_idealValue"/>.
    /// </summary>
    private readonly StrongBox<HelmholtzDerivatives> _idealAtReducingDensity;

    private readonly double _idealValue;

    /// <summary>
    /// The usual derivatives of the residual part, multiplied by powers of delta and tau. See
    /// <see cref="CompleteResidual"/> for the others.
    /// </summary>
    private readonly HelmholtzDerivatives _residual;

    /// <summary>All derivatives of the residual part, or null as long as nobody asked for them.</summary>
    private StrongBox<HelmholtzDerivatives>? _completeResidual;

    /// <summary>
    /// tau² times the second tau derivative of the whole Helmholtz energy. It is -cv/R, and appears nearly everywhere.
    /// </summary>
    private readonly double _tauTau;

    /// <summary>(dp/dT) at constant density, divided by rho·R. It is 1 for an ideal gas.</summary>
    private readonly double _thermalPressure;

    /// <summary>(dp/drho) at constant temperature, divided by R·T. It is 1 for an ideal gas.</summary>
    private readonly double _stiffness;

    /// <param name="equation">The equation the derivatives belong to.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <param name="idealAtReducingDensity">
    /// The ideal-gas part of the reduced Helmholtz energy at this temperature and the reducing density, multiplied by powers of tau
    /// and delta.
    /// </param>
    /// <param name="residual">The residual part in the same form. The usual derivatives are enough.</param>
    public HomogeneousState(
        EquationOfState equation,
        double temperature,
        double density,
        StrongBox<HelmholtzDerivatives> idealAtReducingDensity,
        in HelmholtzDerivatives residual)
    {
        _equation = equation;
        Temperature = temperature;
        Density = density;
        Tau = equation.ReducingTemperature / temperature;
        Delta = density / equation.ReducingDensity;

        _idealAtReducingDensity = idealAtReducingDensity;
        _idealValue = Ideal.Value + Ideal.Delta * Math.Log(Delta);
        _residual = residual;
        _tauTau = Ideal.TauTau + _residual.TauTau;
        _thermalPressure = 1 + _residual.Delta - _residual.DeltaTau;
        _stiffness = 1 + 2 * _residual.Delta + _residual.DeltaDelta;
    }

    /// <summary>In K.</summary>
    public double Temperature { get; }

    /// <summary>In mol/m³.</summary>
    public double Density { get; }

    /// <summary>Inverse reduced temperature.</summary>
    public double Tau { get; }

    /// <summary>Reduced density.</summary>
    public double Delta { get; }

    /// <summary>The ideal-gas part of the reduced Helmholtz energy with its plain derivatives.</summary>
    public HelmholtzDerivatives IdealHelmholtz => (Ideal with { Value = _idealValue }).DividedByPowersOf(Tau, Delta);

    /// <summary>The residual part of the reduced Helmholtz energy with its plain derivatives.</summary>
    public HelmholtzDerivatives ResidualHelmholtz => CompleteResidual.DividedByPowersOf(Tau, Delta);

    /// <summary>In Pa. Negative for a stretched liquid.</summary>
    public double Pressure => Density * R * Temperature * (1 + _residual.Delta);

    /// <summary>In J/mol.</summary>
    public double Enthalpy => R * Temperature * (1 + Ideal.Tau + _residual.Tau + _residual.Delta);

    /// <summary>In J/(mol·K).</summary>
    public double Entropy => R * (Ideal.Tau + _residual.Tau - _idealValue - _residual.Value);

    /// <summary>In J/mol.</summary>
    public double InternalEnergy => R * Temperature * (Ideal.Tau + _residual.Tau);

    /// <summary>In J/mol.</summary>
    public double GibbsEnergy => R * Temperature * (1 + _idealValue + _residual.Value + _residual.Delta);

    /// <summary>In J/mol.</summary>
    public double HelmholtzEnergy => R * Temperature * (_idealValue + _residual.Value);

    /// <summary>
    /// In Pa. From mu(T, rho) = mu_ideal(T, p = f): ln(f / (rho·R·T)) = alpha_r + delta·(d alpha_r / d delta).
    /// </summary>
    public double Fugacity => Density * R * Temperature * Math.Exp(_residual.Value + _residual.Delta);

    /// <summary>In J/(mol·K).</summary>
    public double IsochoricHeatCapacity => -R * _tauTau;

    /// <summary>In J/(mol·K).</summary>
    public double IsobaricHeatCapacity =>
        IsochoricHeatCapacity + R * _thermalPressure * _thermalPressure / _stiffness;

    /// <summary>In m/s.</summary>
    /// <exception cref="PropertyNotAvailableException">The state is mechanically unstable.</exception>
    public double SpeedOfSound => SpeedOfSoundSquared >= 0
        ? Math.Sqrt(SpeedOfSoundSquared)
        : throw new PropertyNotAvailableException(
            $"There is no speed of sound at {Temperature} K and {Density} mol/m³, because no fluid is stable there.");

    /// <summary>
    /// Whether the uniform fluid resists small disturbances: it warms up when heated and yields when compressed.
    /// </summary>
    public bool IsStable => _tauTau < 0 && _stiffness > 0;

    /// <summary>Only the energies, for those who can also get them without a whole state.</summary>
    public UniformEnergies Energies => new(
        R, Temperature, _idealValue, Ideal.Tau, new EnergyTerms(_residual.Value, _residual.Delta, _residual.Tau));

    /// <summary>
    /// The derivatives of the residual part that <see cref="HelmholtzDerivatives"/> calls the usual ones, multiplied by powers of tau
    /// and delta.
    /// </summary>
    public ref readonly HelmholtzDerivatives UsualResidual => ref _residual;

    private double R => _equation.GasConstant;

    private ref readonly HelmholtzDerivatives Ideal => ref _idealAtReducingDensity.Value;

    /// <summary>
    /// All derivatives of the residual part up to order four, multiplied by powers of delta and tau. Few properties need more
    /// than the usual ones, so these are calculated when they are needed for the first time.
    /// </summary>
    private HelmholtzDerivatives CompleteResidual
    {
        get
        {
            _completeResidual ??= new StrongBox<HelmholtzDerivatives>(_equation.ResidualAt(Temperature, Density));
            return _completeResidual.Value;
        }
    }

    private double SpeedOfSoundSquared => R * Temperature / _equation.MolarMass * ReducedSpeedOfSoundSquared;

    /// <summary>w²·M/(R·T), which is cp/cv for an ideal gas.</summary>
    private double ReducedSpeedOfSoundSquared => _stiffness - _thermalPressure * _thermalPressure / _tauTau;

    /// <summary>Returns a property in SI units.</summary>
    /// <exception cref="PropertyNotAvailableException">The equation of state does not give this property.</exception>
    public double this[Property property]
    {
        get
        {
            (Property molar, double factor) = MolarBasis.Of(property, _equation.MolarMass);
            return factor * MolarValue(molar);
        }
    }

    private double MolarValue(Property property) => property switch
    {
        Property.Temperature => Temperature,
        Property.Pressure => Pressure,
        Property.MolarDensity => Density,
        Property.Tau => Tau,
        Property.Delta => Delta,

        Property.MolarEnthalpy => Enthalpy,
        Property.MolarEntropy => Entropy,
        Property.MolarInternalEnergy => InternalEnergy,
        Property.MolarGibbsEnergy => GibbsEnergy,
        Property.MolarHelmholtzEnergy => HelmholtzEnergy,
        Property.MolarIsobaricHeatCapacity => IsobaricHeatCapacity,
        Property.MolarIsochoricHeatCapacity => IsochoricHeatCapacity,
        Property.SpeedOfSound => SpeedOfSound,

        Property.IdealGasMolarIsobaricHeatCapacity => R * (1 - Ideal.TauTau),
        Property.IdealGasMolarEnthalpy => R * Temperature * (1 + Ideal.Tau),
        Property.IdealGasMolarEntropy => R * (Ideal.Tau - _idealValue),
        Property.IdealGasMolarInternalEnergy => R * Temperature * Ideal.Tau,
        Property.IdealGasMolarIsochoricHeatCapacity => -R * Ideal.TauTau,
        Property.IdealGasMolarGibbsEnergy => R * Temperature * (1 + _idealValue),
        Property.IdealGasMolarHelmholtzEnergy => R * Temperature * _idealValue,
        Property.IdealGasSpeedOfSound => IdealGasSpeedOfSound,
        Property.ResidualMolarEnthalpy => R * Temperature * (_residual.Tau + _residual.Delta),
        Property.ResidualMolarEntropy => R * (_residual.Tau - _residual.Value),
        Property.ResidualMolarGibbsEnergy => R * Temperature * (_residual.Value + _residual.Delta),
        Property.ResidualMolarInternalEnergy => R * Temperature * _residual.Tau,
        Property.ResidualMolarHelmholtzEnergy => R * Temperature * _residual.Value,
        Property.ResidualMolarIsochoricHeatCapacity => -R * _residual.TauTau,
        Property.ResidualMolarIsobaricHeatCapacity => ResidualIsobaricHeatCapacity,
        Property.ResidualPressure => Density * R * Temperature * _residual.Delta,

        Property.CompressibilityFactor => 1 + _residual.Delta,
        Property.IsothermalCompressibility => 1 / (Density * R * Temperature * _stiffness),
        Property.IsobaricExpansionCoefficient => _thermalPressure / (Temperature * _stiffness),
        Property.IsentropicExpansionCoefficient => ReducedSpeedOfSoundSquared / (1 + _residual.Delta),
        Property.FundamentalDerivativeOfGasDynamics => FundamentalDerivative(),
        Property.PhaseIdentificationParameter => PhaseIdentificationParameter(),
        Property.HeatCapacityRatio => IsobaricHeatCapacity / IsochoricHeatCapacity,
        Property.JouleThomsonCoefficient => -IsothermalThrottlingCoefficient / IsobaricHeatCapacity,
        Property.MolarIsothermalThrottlingCoefficient => IsothermalThrottlingCoefficient,
        Property.IsentropicCompressibility => 1 / IsentropicBulkModulus,
        Property.IsothermalBulkModulus => IsothermalBulkModulus,
        Property.IsentropicBulkModulus => IsentropicBulkModulus,
        Property.InternalPressure => InternalPressure,

        Property.SecondVirialCoefficient => _equation.VirialCoefficientsAt(Temperature).Second,
        Property.ThirdVirialCoefficient => _equation.VirialCoefficientsAt(Temperature).Third,
        Property.SecondVirialCoefficientTemperatureDerivative =>
            _equation.VirialCoefficientsAt(Temperature).SecondPerTemperature,
        Property.ThirdVirialCoefficientTemperatureDerivative =>
            _equation.VirialCoefficientsAt(Temperature).ThirdPerTemperature,
        Property.SecondVirialCoefficientSecondTemperatureDerivative =>
            _equation.VirialCoefficientsAt(Temperature).SecondPerTemperatureSquared,
        Property.ThirdVirialCoefficientSecondTemperatureDerivative =>
            _equation.VirialCoefficientsAt(Temperature).ThirdPerTemperatureSquared,
        Property.FourthVirialCoefficient => _equation.VirialCoefficientsAt(Temperature).Fourth,
        Property.FifthVirialCoefficient => _equation.VirialCoefficientsAt(Temperature).Fifth,
        Property.SecondAcousticVirialCoefficient => _equation.AcousticVirialCoefficientsAt(Temperature).Second,
        Property.ThirdAcousticVirialCoefficient => _equation.AcousticVirialCoefficientsAt(Temperature).Third,

        Property.IdealHelmholtz => IdealHelmholtz.Value,
        Property.IdealHelmholtzTau => IdealHelmholtz.Tau,
        Property.IdealHelmholtzDelta => IdealHelmholtz.Delta,
        Property.IdealHelmholtzDeltaDelta => IdealHelmholtz.DeltaDelta,
        Property.IdealHelmholtzDeltaDeltaDelta => IdealHelmholtz.DeltaDeltaDelta,
        Property.ResidualHelmholtz => ResidualHelmholtz.Value,
        Property.ResidualHelmholtzTau => ResidualHelmholtz.Tau,
        Property.ResidualHelmholtzDelta => ResidualHelmholtz.Delta,

        _ => throw new PropertyNotAvailableException($"The equation of state does not give the property {property}."),
    };

    /// <summary>
    /// 1 + (rho/w)·(dw/drho) at constant entropy: P. Colonna, N. R. Nannan, A. Guardone and T. P. van der Stelt, Fluid
    /// Phase Equilib. 286 (2009) 43. The more common form is 1 + rho/(2·w²)·(d²p/drho²) at constant entropy.
    /// </summary>
    private double FundamentalDerivative() =>
        1 + Density / SpeedOfSound
        * PartialDerivative(Property.SpeedOfSound, Property.MolarDensity, Property.MolarEntropy);

    /// <summary>
    /// The number that G. Venkatarathnam and L. R. Oellrich, Fluid Phase Equilib. 301 (2011) 225, use to tell liquids
    /// (above 1) from gases (below 1).
    /// </summary>
    private double PhaseIdentificationParameter()
    {
        Gradient slope = GradientOf(Property.Pressure);
        Curvature curvature = CurvatureOf(Property.Pressure);
        return 2 - Density * (curvature.XY / slope.X - curvature.YY / slope.Y);
    }
}
