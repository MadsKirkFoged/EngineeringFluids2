namespace CoolPropSharp.Mixtures.Equilibrium.Diagram;

/// <summary>
/// One of the two phases of a <see cref="TieLine"/>, with its derivatives by its own four variables: ln x_1, ln x_2, ln T and
/// ln rho.
/// </summary>
/// <remarks>
/// The amounts x_1 and x_2 are varied independently. During a search they do not add up to 1 yet, and only their ratio counts for the
/// properties.
/// </remarks>
internal sealed class TieLinePhase
{
    private const int Components = 2;

    /// <summary>The number of ln T among the variables of a phase.</summary>
    private const int LogTemperature = Components;

    /// <summary>The number of ln rho.</summary>
    private const int LogDensity = Components + 1;

    private readonly PartialProperties _properties;

    /// <param name="equation">The equation of the two components.</param>
    /// <param name="logAmounts">ln x_1 and ln x_2.</param>
    /// <param name="logTemperature">ln(T / 1 K).</param>
    /// <param name="logDensity">ln(rho / 1 mol/m³).</param>
    public TieLinePhase(
        IMixtureEquation equation, (double First, double Second) logAmounts, double logTemperature, double logDensity)
    {
        Amounts = [Math.Exp(logAmounts.First), Math.Exp(logAmounts.Second)];
        Mixture = equation.At(
            Composition.FromAmounts([.. Amounts.Select(amount => Math.Max(amount, PhaseFactory.SmallestFraction))]));
        _properties = new PartialProperties(
            Mixture, Math.Exp(logTemperature), Math.Exp(logDensity), CompositionOrder.Second);
        CalculateSlopes();
    }

    /// <summary>x_1 and x_2. They add up to 1 when the search has ended.</summary>
    public double[] Amounts { get; }

    /// <summary>The equation for the composition of this phase.</summary>
    public IMixtureAtComposition Mixture { get; }

    /// <summary>In mol/m³.</summary>
    public double Density => _properties.Density;

    /// <summary>In kg/m³.</summary>
    public double MassDensity => Density * Mixture.Equation.MolarMass;

    /// <summary>In Pa, from the equation of state.</summary>
    public double Pressure => _properties.Pressure;

    /// <summary>
    /// The larger one of the pressure and of rho·(dp/drho), in Pa. A difference of the pressure, divided by it, is about the change of
    /// ln rho that would remove it.
    /// </summary>
    public double Stiffness => Math.Max(Math.Abs(Pressure), Math.Abs(Density * _properties.PressurePerDensity));

    /// <summary>ln f_i of a component.</summary>
    public double LogFugacity(int component) => _properties.LogFugacity(component);

    /// <summary>The derivatives of ln f_i by the four variables. The first index is the component.</summary>
    public double[,] LogFugacitySlopes { get; } = new double[Components, Components + 2];

    /// <summary>The derivatives of the pressure by the four variables, in Pa.</summary>
    public double[] PressureSlopes { get; } = new double[Components + 2];

    private void CalculateSlopes()
    {
        double[,] perAmount = _properties.LogFugacityPerAmount();
        double sum = Amounts.Sum();
        double temperature = _properties.Temperature;
        PressureSlopes[LogTemperature] = temperature * _properties.PressurePerTemperature;
        PressureSlopes[LogDensity] = Density * _properties.PressurePerDensity;
        for (int i = 0; i < Components; i++)
        {
            double perDensity = Density * _properties.LogFugacityPerDensity(i);
            LogFugacitySlopes[i, LogTemperature] = temperature * _properties.LogFugacityPerTemperature(i);
            LogFugacitySlopes[i, LogDensity] = perDensity;

            // More of a component at constant volume also raises the density. Here the density is constant.
            PressureSlopes[i] = (_properties.PressurePerAmount(i) - PressureSlopes[LogDensity]) * Amounts[i] / sum;
            for (int j = 0; j < Components; j++)
            {
                LogFugacitySlopes[i, j] = (perAmount[i, j] - perDensity) * Amounts[j] / sum;
            }
        }
    }
}
