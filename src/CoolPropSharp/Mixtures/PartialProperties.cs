namespace CoolPropSharp.Mixtures;

/// <summary>
/// What the single components of a uniform mixture have as properties: fugacity, chemical potential and partial volume, and
/// the derivatives that solvers for phase equilibria need.
/// </summary>
/// <remarks>
/// <para>
/// The formulas are those of M. L. Michelsen and J. M. Mollerup, Thermodynamic Models (2007), chapter 2, for any equation of
/// state. "Per amount" means n·d/dn_j, the change when a little of component j is added, multiplied by the total amount.
/// </para>
/// <para>
/// <b>Use in a Newton method.</b> A change of the mole fractions whose sum is zero changes ln phi_i by
/// sum_j <see cref="LogCoefficientPerAmount"/>[i, j]·dx_j. If the last fraction is replaced by 1 minus the others, the
/// derivative by x_j is therefore the difference between the columns j and N.
/// </para>
/// <para>
/// Absent components have coefficients like all others, which tells whether they would enter this phase. But the
/// derivatives per amount need the second order, which may not exist when a component is absent.
/// </para>
/// </remarks>
internal sealed class PartialProperties
{
    private readonly IMixtureAtComposition _mixture;
    private readonly ResidualByAmounts _residual;
    private readonly double _gasConstant;

    /// <summary>delta·(d alphar / d delta).</summary>
    private readonly double _compression;

    /// <param name="mixture">The equation for the composition.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <param name="order">
    /// First for everything except derivatives per amount, which need the second order.
    /// <see cref="ThirdDerivatives"/> needs the third.
    /// </param>
    public PartialProperties(
        IMixtureAtComposition mixture,
        double temperature,
        double density,
        CompositionOrder order = CompositionOrder.First)
        : this(mixture, temperature, density, new ResidualByAmounts(mixture, temperature, density, order))
    {
    }

    private PartialProperties(
        IMixtureAtComposition mixture, double temperature, double density, ResidualByAmounts residual)
    {
        _mixture = mixture;
        _residual = residual;
        _gasConstant = mixture.Equation.GasConstant;
        _compression = _residual.DeltaValue * _residual.Alpha.Delta;
        Temperature = temperature;
        Density = density;

        double delta = _residual.DeltaValue;
        double tau = _residual.TauValue;
        PressurePerDensity = _gasConstant * temperature
            * (1 + 2 * _compression + delta * delta * _residual.Alpha.DeltaDelta);
        PressurePerTemperature = density * _gasConstant
            * (1 + _compression - delta * tau * _residual.Alpha.DeltaTau);
    }

    /// <summary>
    /// The same phase with the derivatives per amount. If the equation has already given what they need, it is not evaluated again.
    /// </summary>
    public PartialProperties WithSecondOrder() => new(
        _mixture,
        Temperature,
        Density,
        new ResidualByAmounts(_mixture, Temperature, Density, CompositionOrder.Second, _residual));

    /// <summary>In K.</summary>
    public double Temperature { get; }

    /// <summary>In mol/m³.</summary>
    public double Density { get; }

    /// <summary>In Pa.</summary>
    public double Pressure => IdealPressure * CompressibilityFactor;

    /// <summary>Z = p / (rho·R·T).</summary>
    public double CompressibilityFactor => 1 + _compression;

    /// <summary>(dp/drho) at constant temperature and composition, in Pa·m³/mol. Positive when the mixture is not
    /// falling apart at once.</summary>
    public double PressurePerDensity { get; }

    /// <summary>(dp/dT) at constant density and composition, in Pa/K.</summary>
    public double PressurePerTemperature { get; }

    /// <summary>rho·R·T in Pa.</summary>
    private double IdealPressure => Density * _gasConstant * Temperature;

    /// <summary>
    /// ln phi_i, the logarithm of fugacity divided by mole fraction and pressure. It does not exist for a stretched
    /// liquid, whose pressure is negative.
    /// </summary>
    public double LogCoefficient(int component) => _residual.First(component) - Math.Log(CompressibilityFactor);

    /// <summary>The same with a pressure in Pa that is more exact, see <see cref="FugacityCoefficient"/>.</summary>
    public double LogCoefficient(int component, double pressure) =>
        _residual.First(component) + Math.Log(IdealPressure / pressure);

    /// <summary>phi_i, the fugacity divided by mole fraction and pressure.</summary>
    /// <param name="component">The index of the component.</param>
    /// <param name="pressure">
    /// In Pa. The pressure of the state is more exact than <see cref="Pressure"/>, which is a tiny difference between large terms
    /// in a cold liquid.
    /// </param>
    public double FugacityCoefficient(int component, double pressure) =>
        IdealPressure / pressure * Math.Exp(_residual.First(component));

    /// <summary>
    /// Fugacity of a component in Pa: x_i·rho·R·T·exp(dF/dn_i). This form also holds for a negative pressure.
    /// </summary>
    public double Fugacity(int component) =>
        _mixture.Composition[component] * IdealPressure * Math.Exp(_residual.First(component));

    /// <summary>ln(f_i / 1 Pa). The component must be present.</summary>
    public double LogFugacity(int component) =>
        Math.Log(_mixture.Composition[component] * IdealPressure) + _residual.First(component);

    /// <summary>
    /// Chemical potential of a component in J/mol. The component must be present.
    /// </summary>
    /// <remarks>
    /// The 1 is the derivative of the ideal-gas part by the amount through the density: every mole of any component has the
    /// pressure rho·R·T with the gas constant R of the mixture.
    /// </remarks>
    public double ChemicalPotential(int component) => _gasConstant * Temperature
        * (_mixture.IdealGasShareOf(component, Temperature, Density) + 1 + _residual.First(component));

    /// <summary>
    /// Partial molar volume in m³/mol: how much the mixture grows at constant temperature and pressure, per mole added.
    /// </summary>
    public double PartialVolume(int component) =>
        PressurePerAmount(component) / (Density * Density * PressurePerDensity);

    /// <summary>n·(dp/dn_i) at constant temperature and volume, in Pa.</summary>
    public double PressurePerAmount(int component) => IdealPressure * (1 + _residual.FirstByDelta(component));

    // ---- Derivatives of ln phi_i at constant pressure or temperature. For ln f_i they are the same, except
    // ---- that by pressure, which is 1/p larger. Only that of ln f_i is needed.

    /// <summary>(d ln phi_i / dT) at constant pressure and composition, in 1/K.</summary>
    public double LogCoefficientPerTemperature(int component) =>
        (1 - _residual.FirstByTau(component)) / Temperature
        - PartialVolume(component) * PressurePerTemperature / (_gasConstant * Temperature);

    /// <summary>(d ln f_i / dp) at constant temperature and composition, in 1/Pa.</summary>
    public double LogFugacityPerPressure(int component) => PartialVolume(component) / (_gasConstant * Temperature);

    /// <summary>
    /// n·(d ln phi_i / dn_j) at constant temperature and pressure for all components. The matrix is symmetric, and its
    /// product with the vector of mole fractions is zero (Gibbs and Duhem).
    /// </summary>
    public double[,] LogCoefficientPerAmount()
    {
        double stiffness = _gasConstant * Temperature * Density * Density * PressurePerDensity;
        return Matrix((i, j) =>
            _residual.Second(i, j) + 1 - PressurePerAmount(i) * PressurePerAmount(j) / stiffness);
    }

    // ---- Derivatives of ln f_i with density instead of pressure as a variable. ----

    /// <summary>(d ln f_i / dT) at constant density and composition, in 1/K.</summary>
    public double LogFugacityPerTemperature(int component) => (1 - _residual.FirstByTau(component)) / Temperature;

    /// <summary>(d ln f_i / drho) at constant temperature and composition, in m³/mol.</summary>
    public double LogFugacityPerDensity(int component) => (1 + _residual.FirstByDelta(component)) / Density;

    /// <summary>
    /// n·(d ln f_i / dn_j) at constant temperature and volume for all components. The mixture withstands small disturbances
    /// as long as this symmetric matrix is positive definite. Its determinant is zero on the spinodal. All components must
    /// be present.
    /// </summary>
    /// <remarks>
    /// This is the matrix L* of J. Gernert, A. Jäger and R. Span, Fluid Phase Equilib. 375 (2014) 209, and of I. H. Bell
    /// and A. Jäger, J. Res. NIST 121 (2016) 238.
    /// </remarks>
    public double[,] LogFugacityPerAmount() => Matrix((i, j) =>
        _residual.Second(i, j) + (i == j ? 1 / _mixture.Composition[i] : 0));

    /// <summary>
    /// n²·(d² ln f_i / (dn_j·dn_k)) at constant temperature and volume, for the second condition of a critical point: the
    /// change of the determinant of <see cref="LogFugacityPerAmount"/> along the direction in which the mixture falls
    /// apart is zero as well. All components must be present.
    /// </summary>
    public double[,,] ThirdDerivatives()
    {
        double[,,] result = _residual.Third();
        for (int i = 0; i < _mixture.Composition.Count; i++)
        {
            result[i, i, i] -= 1 / (_mixture.Composition[i] * _mixture.Composition[i]);
        }

        return result;
    }

    private double[,] Matrix(Func<int, int, double> element)
    {
        int count = _mixture.Composition.Count;
        var result = new double[count, count];
        for (int i = 0; i < count; i++)
        {
            for (int j = i; j < count; j++)
            {
                result[i, j] = result[j, i] = element(i, j);
            }
        }

        return result;
    }
}
