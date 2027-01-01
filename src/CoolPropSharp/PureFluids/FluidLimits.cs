using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Saturation;

namespace CoolPropSharp.PureFluids;

/// <summary>The critical point of a fluid and the range of its equation of state.</summary>
internal sealed record FluidLimits
{
    /// <summary>In K.</summary>
    public required double CriticalTemperature { get; init; }

    /// <summary>In Pa.</summary>
    public required double CriticalPressure { get; init; }

    /// <summary>In mol/m³.</summary>
    public required double CriticalDensity { get; init; }

    /// <summary>Highest temperature in K at which liquid and vapour exist together.</summary>
    /// <remarks>For a blend it may differ from the critical temperature.</remarks>
    public required double HighestSaturationTemperature { get; init; }

    /// <summary>
    /// Whether the data file has the critical temperature as the highest one at which liquid and vapour exist together. Among the
    /// fluids of CoolProp, the files of air, R404A, R410A and R507A have a higher one.
    /// </summary>
    public bool BoilsUpToCriticalPoint { get; init; } = true;

    /// <summary>Highest pressure in Pa at which liquid and vapour exist together.</summary>
    public required double HighestSaturationPressure { get; init; }

    /// <summary>In K. Also the lowest temperature of the saturation curve.</summary>
    public required double TripleTemperature { get; init; }

    /// <summary>
    /// Allowance in K for the triple-point temperature and the melting line, which are rounded numbers themselves.
    /// </summary>
    public const double TemperatureMargin = 0.001;

    /// <summary>The lowest temperature in K at which a fluid is taken to boil.</summary>
    public double LowestBoilingTemperature => TripleTemperature - TemperatureMargin;

    /// <summary>In Pa. Also the lowest pressure of the saturation curve.</summary>
    public required double TriplePressure { get; init; }

    /// <summary>In K. The equation can be used above it, but is not validated there.</summary>
    public required double MaximumTemperature { get; init; }

    /// <summary>In Pa. The equation can be used above it, but is not validated there.</summary>
    public required double MaximumPressure { get; init; }

    /// <summary>
    /// The highest pressure in Pa that a search may reach. Far above its range an equation of state only returns
    /// arbitrary numbers.
    /// </summary>
    public double SearchPressure => 100 * MaximumPressure;

    /// <summary>
    /// The highest temperature in K that a search may reach. The factor is that of the original.
    /// </summary>
    public double SearchTemperature => 1.5 * MaximumTemperature;

    /// <summary>In mol/m³. So thin a gas is ideal.</summary>
    public const double NearlyZeroDensity = 1e-10;

    /// <summary>
    /// In mol/m³. The pressure of a cubic equation becomes infinite just above it. Other equations have no such density.
    /// </summary>
    public double HighestDensity { get; init; } = double.PositiveInfinity;

    /// <summary>
    /// In mol/m³. The densest known liquids have about 4 times their critical density. At higher densities some equations have
    /// solutions without a meaning.
    /// </summary>
    public double DensestOrdinaryLiquid => 4 * CriticalDensity;

    /// <summary>
    /// The end of the range in mol/m³ in which a dense liquid is searched. It is <see cref="DensestOrdinaryLiquid"/>, unless the
    /// equation ends before. A liquid under extreme pressure can still be a little denser than <see cref="HighestDensity"/>.
    /// </summary>
    public double DensestLiquid => Math.Min(DensestOrdinaryLiquid, HighestDensity);

    /// <summary>
    /// The highest density in mol/m³ that a search may reach, far above <see cref="DensestLiquid"/>. Beyond it an equation of
    /// state only returns arbitrary numbers.
    /// </summary>
    public double SearchDensity => Math.Min(20 * CriticalDensity, HighestDensity);

    /// <summary>Refuses a density for which a search would only find arbitrary numbers.</summary>
    /// <param name="density">In mol/m³.</param>
    /// <exception cref="OutOfRangeException">The density is above <see cref="SearchDensity"/>.</exception>
    public void ThrowIfTooDense(double density)
    {
        if (density > SearchDensity)
        {
            throw new OutOfRangeException(
                $"The density {density} mol/m³ is too high. The equation of state has no meaning above {SearchDensity} "
                + $"mol/m³.");
        }
    }

    /// <summary>Takes the limits from the data of a fluid.</summary>
    /// <param name="data">The data.</param>
    /// <param name="curves">
    /// The superancillary functions, if they are in use. They come with the critical point at which the equation of
    /// state itself is critical. It differs from the published one in the last digits, and results next to it are only
    /// consistent with the former.
    /// </param>
    /// <param name="bubblePressure">The approximate curve for the pressure of the boiling liquid.</param>
    public static FluidLimits Create(
        FluidData data, SuperancillaryCurves? curves, AncillaryCurve bubblePressure)
    {
        const double SameTemperature = 1e-9; // In K. The two temperatures of SES36 differ by a rounding error.
        EquationOfStateData equation = data.EquationOfState;
        (double temperature, double pressure, double density) = curves is not null
            ? (curves.CriticalTemperature, curves.CriticalPressure, curves.CriticalDensity)
            : (data.Critical.Temperature, data.Critical.Pressure, data.Critical.MolarDensity);

        // The highest pressure in the file is that of the bubble curve. Both phases only exist together up to the
        // pressure where the curves end. For the liquids in between, see BlendSaturation.AtBubblePressure.
        double highestTemperature = equation.HighestSaturationTemperature?.Temperature ?? temperature;
        bool boilsUpToCriticalPoint = Math.Abs(highestTemperature - temperature) < SameTemperature;
        double highestPressure = equation.HighestSaturationPressure?.Pressure ?? pressure;
        if (equation.IsPseudoPure)
        {
            highestTemperature = bubblePressure.EndOfCurve;
            highestPressure = Math.Min(highestPressure, bubblePressure.At(highestTemperature));
        }

        return new FluidLimits
        {
            CriticalTemperature = temperature,
            CriticalPressure = pressure,
            CriticalDensity = density,
            HighestSaturationTemperature = highestTemperature,
            BoilsUpToCriticalPoint = boilsUpToCriticalPoint,
            HighestSaturationPressure = highestPressure,
            TripleTemperature = equation.TripleTemperature,
            // The two agree, except for a few heavy fluids with extremely low pressures. No fluid boils below either.
            TriplePressure = Math.Max(equation.TriplePressure, curves?.LowestPressure ?? 0),
            MaximumTemperature = equation.MaximumTemperature,
            MaximumPressure = equation.MaximumPressure,
            HighestDensity = ReadyTermData.HighestReducedDensityOf(equation) * equation.Reducing.MolarDensity,
        };
    }

    /// <summary>Returns the name of the phase of a uniform fluid.</summary>
    public Phase PhaseOf(double temperature, double pressure, double density) =>
        new CriticalValues(CriticalTemperature, CriticalPressure, CriticalDensity).PhaseOf(temperature, pressure, density);
}
