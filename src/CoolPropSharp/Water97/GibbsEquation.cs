using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Water97;

/// <summary>
/// An equation for the Gibbs energy as a function of pressure and temperature: gamma(pi, tau) = g/(R·T), where
/// pi = p/p* and tau = T*/T. Regions 1, 2 and 5 have such an equation, and every property is a combination of its
/// derivatives.
/// </summary>
/// <remarks>IAPWS R7-97(2012), equations 7, 15 to 17 and 32 to 34.</remarks>
internal sealed class GibbsEquation
{
    /// <summary>p* in Pa.</summary>
    public required double ReferencePressure { get; init; }

    /// <summary>T* in K.</summary>
    public required double ReferenceTemperature { get; init; }

    /// <summary>The residual part is a sum of powers of pi minus this number.</summary>
    public double PressureOffset { get; init; }

    /// <summary>The residual part is a sum of powers of tau minus this number.</summary>
    public double TemperatureOffset { get; init; }

    /// <summary>The part of an ideal gas without its term ln(pi), or null for a liquid.</summary>
    public PowerSum? Ideal { get; init; }

    public required PowerSum Residual { get; init; }

    /// <summary>Region 1.</summary>
    public static GibbsEquation Liquid { get; } = new()
    {
        ReferencePressure = 16.53e6,
        ReferenceTemperature = 1386,
        PressureOffset = 7.1,
        TemperatureOffset = 1.222,
        Residual = ReadLiquidTerms(),
    };

    /// <summary>Region 2.</summary>
    public static GibbsEquation Vapour { get; } = ReadGas("region-2", 540, temperatureOffset: 0.5);

    /// <summary>Region 5.</summary>
    public static GibbsEquation HotGas { get; } = ReadGas("region-5", 1000, temperatureOffset: 0);

    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public UniformWater At(double temperature, double pressure)
    {
        double pi = pressure / ReferencePressure;
        double tau = ReferenceTemperature / temperature;
        SumWithDerivatives residual = Residual.WithDerivativesAt(pi - PressureOffset, tau - TemperatureOffset);

        // Every derivative is multiplied by the variable it was taken for. Then p* and T* cancel from all properties.
        double gamma = residual.Value;
        double p = pi * residual.X;
        double t = tau * residual.Y;
        double pp = pi * pi * residual.XX;
        double pt = pi * tau * residual.XY;
        double tt = tau * tau * residual.YY;
        if (Ideal is not null)
        {
            // The term ln(pi) contributes 1 to p and -1 to pp.
            SumWithDerivatives ideal = Ideal.WithDerivativesAt(1, tau);
            gamma += Math.Log(pi) + ideal.Value;
            p += 1;
            pp -= 1;
            t += tau * ideal.Y;
            tt += tau * tau * ideal.YY;
        }

        const double R = WaterConstants.GasConstant;
        double energy = R * temperature;
        double expansion = (p - pt) * (p - pt);
        return new UniformWater
        {
            Temperature = temperature,
            Pressure = pressure,
            Density = pressure / (energy * p),
            Enthalpy = energy * t,
            Entropy = R * (t - gamma),
            InternalEnergy = energy * (t - p),
            IsobaricHeatCapacity = -R * tt,
            IsochoricHeatCapacity = R * (expansion / pp - tt),
            SpeedOfSound = Math.Sqrt(energy * p * p / (expansion / tt - pp)),
            DensityPerPressure = -pp / (p * p * energy),
        };
    }

    /// <summary>
    /// The published sum contains powers of 7.1 - pi. Here all sums contain powers of pi minus an offset, so the odd
    /// powers change their sign.
    /// </summary>
    private static PowerSum ReadLiquidTerms() => new(
    [
        .. WaterCoefficients.Read("region-1").Table("residual").Select(row =>
        {
            int i = (int)row[0];
            return new PowerTerm(i, (int)row[1], int.IsOddInteger(i) ? -row[2] : row[2]);
        }),
    ]);

    private static GibbsEquation ReadGas(string file, double referenceTemperature, double temperatureOffset)
    {
        DataNode node = WaterCoefficients.Read(file);
        return new GibbsEquation
        {
            ReferencePressure = 1e6,
            ReferenceTemperature = referenceTemperature,
            TemperatureOffset = temperatureOffset,
            Ideal = PowerSum.ReadInOneVariable(node, "ideal"),
            Residual = PowerSum.Read(node, "residual"),
        };
    }
}
