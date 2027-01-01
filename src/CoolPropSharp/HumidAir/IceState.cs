using System.Numerics;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Saturation;
using CoolPropSharp.Water97;

namespace CoolPropSharp;

/// <summary>Ordinary ice, "ice Ih", at one temperature and pressure.</summary>
/// <remarks>
/// <para>
/// The equation gives the Gibbs energy as a function of temperature and pressure: R. Feistel and W. Wagner, J. Phys.
/// Chem. Ref. Data 35 (2006) 1021, and IAPWS R10-06. Every other property follows by differentiation. Enthalpy and
/// entropy have the same zero as those of the pure fluid "Water", so the difference between the two is the heat of
/// fusion.
/// </para>
/// <para>
/// It is valid up to 273.16 K and 210 MPa. The range is not checked, and nothing tells whether water really freezes at
/// these conditions.
/// </para>
/// </remarks>
public sealed class IceState
{
    private const double TripleTemperature = WaterConstants.TripleTemperature;
    private const double TriplePressure = WaterConstants.TriplePressure;
    private const double NormalPressure = 101_325;
    private const double ResidualEntropy = -3327.33756492168;

    /// <summary>Coefficients of the powers of the reduced pressure at zero temperature, in J/kg.</summary>
    private static readonly double[] s_ground =
        [-632020.233449497, 0.655022213658955, -1.89369929326131e-8, 3.39746123271053e-15, -5.56464869058991e-22];

    // The heat capacity comes from two terms with complex numbers. The factors are in J/(kg·K).
    private static readonly ThermalTerm s_term1 = new(new Complex(0.0368017112855051, 0.0510878114959572));
    private static readonly ThermalTerm s_term2 = new(new Complex(0.337315741065416, 0.335449415919309));
    private static readonly Complex s_r1 = new(44.7050716285388, 65.6876847463481);
    private static readonly Complex[] s_r2 =
    [
        new(-72.5974574329220, -78.1008427112870),
        new(-5.57107698030123e-5, 4.64578634580806e-5),
        new(2.34801409215913e-11, -2.85651142904972e-11),
    ];

    /// <summary>The equation is shared with the pure fluid "Water".</summary>
    private static readonly Lazy<SublimationLinePart> s_sublimation = new(
        () => new SublimationLinePart(SolidLinesFile.Find("Water")!.SublimationLine!.Segments.Single()));

    private readonly double _volumePerPressure;

    private IceState(double temperature, double pressure)
    {
        Temperature = temperature;
        Pressure = pressure;

        double theta = temperature / TripleTemperature;
        double x = (pressure - NormalPressure) / TriplePressure;
        (Complex energy1, Complex slope1) = s_term1.At(theta);
        (Complex energy2, Complex slope2) = s_term2.At(theta);
        Complex factor2 = s_r2[0] + x * (s_r2[1] + x * s_r2[2]);
        Complex slopeOfFactor2 = s_r2[1] + 2 * x * s_r2[2];
        (double ground, double groundSlope, double groundCurvature) = Ground(x);

        MassGibbsEnergy = ground - ResidualEntropy * temperature
            + TripleTemperature * (s_r1 * energy1 + factor2 * energy2).Real;
        MassEntropy = ResidualEntropy - (s_r1 * slope1 + factor2 * slope2).Real;
        SpecificVolume = (groundSlope + TripleTemperature * (slopeOfFactor2 * energy2).Real) / TriplePressure;
        _volumePerPressure = (groundCurvature + TripleTemperature * (2 * s_r2[2] * energy2).Real)
            / (TriplePressure * TriplePressure);
    }

    /// <summary>Temperature in K.</summary>
    public double Temperature { get; }

    /// <summary>Pressure in Pa.</summary>
    public double Pressure { get; }

    /// <summary>Gibbs energy in J/kg.</summary>
    public double MassGibbsEnergy { get; }

    /// <summary>Entropy in J/(kg·K).</summary>
    public double MassEntropy { get; }

    /// <summary>Enthalpy in J/kg.</summary>
    public double MassEnthalpy => MassGibbsEnergy + Temperature * MassEntropy;

    /// <summary>Volume in m³/kg.</summary>
    public double SpecificVolume { get; }

    /// <summary>Density in kg/m³.</summary>
    public double MassDensity => 1 / SpecificVolume;

    /// <summary>Relative decrease of volume with pressure at constant temperature, in 1/Pa.</summary>
    public double IsothermalCompressibility => -_volumePerPressure / SpecificVolume;

    /// <summary>Calculates the state of ice.</summary>
    /// <param name="temperature">In K, positive.</param>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="OutOfRangeException">The temperature is not positive, or an input is not a number.</exception>
    public static IceState At(double temperature, double pressure)
    {
        ThrowIfNotPositive(temperature);
        return double.IsFinite(pressure)
            ? new IceState(temperature, pressure)
            : throw new OutOfRangeException($"The pressure of ice must be a finite number, but it is {pressure} Pa.");
    }

    /// <summary>
    /// Returns the pressure in Pa at which ice and water vapour are in equilibrium, for a temperature in K up to 273.16
    /// K.
    /// </summary>
    /// <remarks>
    /// Equation 6 of IAPWS R14-08(2011), "Pressure along the Melting and Sublimation Curves of Ordinary Water
    /// Substance".
    /// </remarks>
    /// <exception cref="OutOfRangeException">The temperature is not positive, or above 273.16 K.</exception>
    public static double SublimationPressureAt(double temperature)
    {
        ThrowIfNotPositive(temperature);
        if (temperature > TripleTemperature)
        {
            throw new OutOfRangeException(
                $"There is no ice in equilibrium with its vapour at {temperature} K, because ice melts at {TripleTemperature} K.");
        }

        return s_sublimation.Value.PressureAt(temperature);
    }

    /// <summary>The polynomial in the reduced pressure x, and its first two derivatives.</summary>
    private static (double Value, double First, double Second) Ground(double x)
    {
        (double value, double first, double second) = (0, 0, 0);
        for (int i = s_ground.Length - 1; i >= 0; i--)
        {
            second = second * x + 2 * first;
            first = first * x + value;
            value = value * x + s_ground[i];
        }

        return (value, first, second);
    }

    /// <summary>The function of temperature that belongs to one of the two complex terms.</summary>
    private sealed class ThermalTerm(Complex t)
    {
        private readonly Complex _atZero = 2 * t * Complex.Log(t);

        /// <summary>Returns the function and its derivative with respect to theta.</summary>
        public (Complex Energy, Complex Slope) At(double theta)
        {
            // Complex logarithms take most of the time of a state of ice, and both results need the same two.
            Complex difference = Complex.Log(t - theta);
            Complex sum = Complex.Log(t + theta);
            return (
                (t - theta) * difference + (t + theta) * sum - _atZero - theta * theta / t,
                sum - difference - 2 * theta / t);
        }
    }

    private static void ThrowIfNotPositive(double temperature)
    {
        if (!(temperature > 0 && double.IsFinite(temperature)))
        {
            throw new OutOfRangeException($"The temperature of ice must be positive, but it is {temperature} K.");
        }
    }
}
