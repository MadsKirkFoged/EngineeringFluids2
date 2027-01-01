using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.Gerg;

/// <summary>
/// Reads a component of the GERG equation and describes it like any other pure fluid. The table has the units of the
/// publication.
/// </summary>
internal static class GergComponentReader
{
    /// <summary>In Pa. The end of the extended range. The normal range ends at 35 MPa.</summary>
    private const double MaximumPressure = 70e6;

    /// <summary>
    /// R* in J/(mol·K), with which the ideal-gas heat capacities were fitted: M. Jaeschke and P. Schley, Int. J.
    /// Thermophys. 16 (1995) 1381. The published formula multiplies them by R*/R.
    /// </summary>
    private const double IdealGasConstant = 8.314510;

    // Enthalpy and entropy of the ideal gas are zero at 25 °C and 1 atm.
    private const double CaloricZeroTemperature = 298.15;
    private const double CaloricZeroPressure = 101_325;

    /// <param name="node">An entry of <c>data/gerg/components.json</c>.</param>
    public static FluidData Read(DataNode node)
    {
        double temperature = node.Number("critical_temperature");
        double density = 1000 * node.Number("critical_density");
        ImmutableArray<HelmholtzTermData> residual = [ReadResidual(node.Child("residual"))];
        double pressure = PressureAtReducingPoint(residual, temperature, density);

        var critical = new StatePoint(temperature, pressure, density, null, null);
        DataNode saturation = node.Child("saturation");
        StatePoint liquid = ReadColdestState(saturation, "lowest_liquid_density");
        StatePoint vapour = ReadColdestState(saturation, "lowest_vapour_density");
        var equation = new EquationOfStateData(
            Reference: "Kunz-JCED-2012",
            HeatCapacityReference: "Jaeschke-IJT-1995",
            GergTables.GasConstant,
            MolarMass: node.Number("molar_mass") / 1000,
            AcentricFactor: node.Number("acentric_factor"),
            IsPseudoPure: false,
            GergTables.MaximumTemperature,
            MaximumPressure,
            Reducing: critical,
            ColdestSaturatedLiquid: liquid,
            ColdestSaturatedVapour: vapour,
            CaloricAnchor: null,
            HighestSaturationPressure: null,
            HighestSaturationTemperature: null,
            residual,
            ReadIdealGas(node.Child("ideal_gas"), temperature, density),
            IdealGasPrefactor: 1,
            Superancillary: null,
            CriticalSplines: null);
        return new FluidData(
            ReadIdentity(node),
            Environment: null,
            FormationEnthalpy: null,
            equation,
            critical,
            liquid,
            vapour,
            ReadSaturationCurves(saturation),
            SurfaceTension: null,
            MeltingLine: null,
            Transport: null);
    }

    /// <summary>Formula and identifiers are those of the same substance in the general library.</summary>
    private static FluidIdentity ReadIdentity(DataNode node) =>
        FluidLibrary.Shipped.Find(node.Text("cas")).Identity with { Name = node.Text("name") };

    private static ExponentialTermData ReadResidual(DataNode node) => new(node.Rows(
        row => ExponentialCoefficients.WithDensityDecay(row["n"], row["d"], row["t"], row["l"]), "n", "d", "t", "l"));

    /// <summary>
    /// alpha0 = ln delta + a1 + a2·tau + (R*/R)·(n3·ln tau + n4·ln|sinh(theta4·tau)| - n5·ln cosh(theta5·tau)
    /// + n6·ln|sinh(theta6·tau)| - n7·ln cosh(theta7·tau)).
    /// </summary>
    private static ImmutableArray<HelmholtzTermData> ReadIdealGas(DataNode node, double temperature, double density)
    {
        ImmutableArray<double> n = [.. node.Numbers("n").Select(value => value * IdealGasConstant / GergTables.GasConstant)];
        ImmutableArray<double> theta = node.Numbers("theta");
        ImmutableArray<HelmholtzTermData> heatCapacity = [new LogTauTermData(n[2]), .. VibrationTerms(n, theta, temperature)];
        return [CaloricZero(heatCapacity, temperature, density), .. heatCapacity];
    }

    /// <summary>
    /// The terms with n4 to n7, which describe the internal vibrations of the molecules. AGA 8 has the same ones.
    /// </summary>
    /// <param name="n">n1 to n7.</param>
    /// <param name="theta">theta4 to theta7.</param>
    /// <param name="temperature">The temperature in K by which theta was divided.</param>
    internal static ImmutableArray<HelmholtzTermData> VibrationTerms(
        ImmutableArray<double> n, ImmutableArray<double> theta, double temperature) =>
    [
        new HyperbolicTermData(IsSinh: true, PresentTerms((n[3], theta[0]), (n[5], theta[2])), temperature),
        new HyperbolicTermData(IsSinh: false, PresentTerms((n[4], theta[1]), (n[6], theta[3])), temperature),
    ];

    /// <summary>The noble gases have no internal vibrations. Their coefficients are zero.</summary>
    private static ImmutableArray<HyperbolicCoefficients> PresentTerms(params (double N, double Theta)[] terms) =>
        [.. terms.Where(term => term.N != 0).Select(term => new HyperbolicCoefficients(term.N, term.Theta))];

    /// <summary>
    /// Finds a1 and a2 so that enthalpy and entropy are zero at 25 °C and 1 atm. The published numbers have the same purpose,
    /// but fewer digits, so they are not used.
    /// </summary>
    /// <remarks>
    /// h = 0 means 1 + tau·(d alpha0/d tau) = 0, and s = 0 means tau·(d alpha0/d tau) - alpha0 = 0. So both
    /// tau·(d alpha0/d tau) and alpha0 are -1 at this state.
    /// </remarks>
    private static LeadTermData CaloricZero(
        ImmutableArray<HelmholtzTermData> heatCapacity, double temperature, double density)
    {
        double tau = temperature / CaloricZeroTemperature;
        double delta = CaloricZeroPressure / (GergTables.GasConstant * CaloricZeroTemperature) / density;
        HelmholtzDerivatives unshifted = HelmholtzEnergyFactory
            .Create([new LeadTermData(0, 0), .. heatCapacity], temperature)
            .At(tau, delta);

        double a2 = -1 / tau - unshifted.Tau;
        double a1 = -1 - unshifted.Value - a2 * tau;
        return new LeadTermData(a1, a2);
    }

    private static double PressureAtReducingPoint(
        ImmutableArray<HelmholtzTermData> residual, double temperature, double density)
    {
        double compression = HelmholtzEnergyFactory.Create(residual, temperature).At(1, 1).Delta;
        return density * GergTables.GasConstant * temperature * (1 + compression);
    }

    private static StatePoint ReadColdestState(DataNode saturation, string density) => new(
        saturation.Number("lowest_temperature"),
        saturation.Number("lowest_pressure"),
        saturation.Number(density),
        MolarEnthalpy: null,
        MolarEntropy: null);

    private static SaturationCurvesData ReadSaturationCurves(DataNode saturation)
    {
        SaturationCurveData pressure = ReadCurve(saturation, "pressure", isExponential: true);
        return new SaturationCurvesData(
            BubblePressure: pressure,
            DewPressure: pressure,
            LiquidDensity: ReadCurve(saturation, "liquid_density", isExponential: false),
            VapourDensity: ReadCurve(saturation, "vapour_density", isExponential: true),
            LiquidEnthalpy: null,
            EnthalpyOfVaporisation: null,
            LiquidEntropy: null,
            EntropyOfVaporisation: null);
    }

    private static SaturationCurveData ReadCurve(DataNode saturation, string name, bool isExponential)
    {
        DataNode curve = saturation.Child(name);
        double temperature = saturation.Number("reducing_temperature");
        return new SaturationCurveData(
            curve.Powers("n", "t"),
            temperature,
            curve.Number("reducing_value"),
            IsExponential: isExponential,
            DividesByReducedTemperature: isExponential,
            MinimumTemperature: saturation.Number("lowest_temperature"),
            MaximumTemperature: temperature);
    }
}
