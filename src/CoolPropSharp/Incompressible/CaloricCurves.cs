using CoolPropSharp.Numerics;

namespace CoolPropSharp.Incompressible;

/// <summary>
/// Density, heat capacity, enthalpy and entropy of a liquid whose density does not depend on pressure.
/// </summary>
/// <remarks>
/// <para>
/// Only the density rho(T) and the heat capacity c(T) are fitted. The rest follows from thermodynamics. With the
/// specific volume v = 1/rho:
/// </para>
/// <code>
/// (dh/dp) at constant T = v - T dv/dT        h = integral of c dT     + p (v - T dv/dT)
/// (ds/dp) at constant T = -dv/dT             s = integral of c/T dT   - p dv/dT
/// </code>
/// <para>
/// These are equations 5 to 9 of I. H. Bell et al., Ind. Eng. Chem. Res. 53 (2014) 2498, in another notation.
/// </para>
/// <para>
/// The heat capacity c is that at zero pressure. The true slope of h is c - p T d²v/dT², which at 100 MPa is up to
/// some per cent smaller. The original uses c as heat capacity at every pressure, and so does this library: see
/// 07-A10.5 in docs/DIFFERENCES.md.
/// </para>
/// </remarks>
internal sealed class CaloricCurves
{
    private readonly ChebyshevSeries _density;
    private readonly ChebyshevSeries _densitySlope;
    private readonly ChebyshevSeries _densityCurvature;

    private readonly ChebyshevSeries _heatCapacity;
    private readonly ChebyshevSeries _enthalpyAtZeroPressure;
    private readonly ChebyshevSeries _entropyAtZeroPressure;

    /// <summary>Is added so that enthalpy and entropy have the agreed values at the reference point.</summary>
    private readonly double _enthalpyShift;
    private readonly double _entropyShift;

    public CaloricCurves(ChebyshevSeries density, ChebyshevSeries heatCapacity, ReferencePoint reference)
    {
        _density = density;
        _densitySlope = density.Derivative();
        _densityCurvature = _densitySlope.Derivative();

        _heatCapacity = heatCapacity;
        _enthalpyAtZeroPressure = heatCapacity.Integral();
        _entropyAtZeroPressure = heatCapacity.IntegralOverTemperature(reference.Temperature);

        _enthalpyShift = reference.MassEnthalpy - EnthalpyAt(reference.Temperature, reference.Pressure);
        _entropyShift = reference.MassEntropy - EntropyAt(reference.Temperature, reference.Pressure);
    }

    /// <summary>The density as a curve over the whole range of temperature.</summary>
    public ChebyshevSeries Density => _density;

    /// <summary>In kg/m³.</summary>
    public double DensityAt(double temperature) => _density.At(temperature);

    /// <summary>In kg/(m³·K).</summary>
    public double DensitySlopeAt(double temperature) => _densitySlope.At(temperature);

    /// <summary>In J/(kg·K).</summary>
    public double HeatCapacityAt(double temperature) => _heatCapacity.At(temperature);

    /// <summary>In J/kg.</summary>
    public double EnthalpyAt(double temperature, double pressure) =>
        _enthalpyAtZeroPressure.At(temperature) + pressure * EnthalpyPerPressureAt(temperature) + _enthalpyShift;

    /// <summary>In J/(kg·K).</summary>
    public double EntropyAt(double temperature, double pressure) =>
        _entropyAtZeroPressure.At(temperature) + pressure * EntropyPerPressureAt(temperature) + _entropyShift;

    /// <summary>
    /// <see cref="EnthalpyAt"/> and <see cref="EnthalpySlopeAt"/> together. They have several numbers in common, so a search that
    /// needs both saves half of the time.
    /// </summary>
    public (double Value, double Slope) EnthalpyWithSlopeAt(double temperature, double pressure)
    {
        VolumeAndSlopes volume = VolumeAt(temperature);
        return (
            _enthalpyAtZeroPressure.At(temperature) + pressure * (volume.Value - temperature * volume.First) + _enthalpyShift,
            HeatCapacityAt(temperature) - temperature * pressure * volume.Second);
    }

    /// <summary><see cref="EntropyAt"/> and <see cref="EntropySlopeAt"/> together.</summary>
    public (double Value, double Slope) EntropyWithSlopeAt(double temperature, double pressure)
    {
        VolumeAndSlopes volume = VolumeAt(temperature);
        return (
            _entropyAtZeroPressure.At(temperature) - pressure * volume.First + _entropyShift,
            HeatCapacityAt(temperature) / temperature - pressure * volume.Second);
    }

    /// <summary>(dh/dp) at constant temperature in J/(kg·Pa).</summary>
    public double EnthalpyPerPressureAt(double temperature) =>
        1 / DensityAt(temperature) - temperature * VolumeSlopeAt(temperature);

    /// <summary>(ds/dp) at constant temperature in J/(kg·K·Pa).</summary>
    public double EntropyPerPressureAt(double temperature) => -VolumeSlopeAt(temperature);

    /// <summary>The slope of <see cref="EnthalpyAt"/> with temperature at constant pressure, in J/(kg·K).</summary>
    public double EnthalpySlopeAt(double temperature, double pressure) =>
        EnthalpyWithSlopeAt(temperature, pressure).Slope;

    /// <summary>The slope of <see cref="EntropyAt"/> with temperature at constant pressure, in J/(kg·K²).</summary>
    public double EntropySlopeAt(double temperature, double pressure) =>
        EntropyWithSlopeAt(temperature, pressure).Slope;

    /// <summary>
    /// The pressure in Pa at which enthalpy and entropy stop rising with temperature. It is the same for both, because the
    /// slope of the enthalpy is the temperature times that of the entropy. It is infinite if they rise at every pressure, and
    /// zero if they never do.
    /// </summary>
    public double PressureOfZeroSlopeAt(double temperature)
    {
        double slopeAtZeroPressure = EntropySlopeAt(temperature, 0);
        double fallPerPascal = VolumeCurvatureAt(temperature);
        if (slopeAtZeroPressure <= 0)
        {
            return 0;
        }

        return fallPerPascal > 0 ? slopeAtZeroPressure / fallPerPascal : double.PositiveInfinity;
    }

    /// <summary>dv/dT in m³/(kg·K).</summary>
    private double VolumeSlopeAt(double temperature)
    {
        // In the same order as in VolumeAt, so that a value and the search for it round alike.
        double volume = 1 / DensityAt(temperature);
        return -DensitySlopeAt(temperature) * volume * volume;
    }

    /// <summary>d²v/dT² in m³/(kg·K²).</summary>
    private double VolumeCurvatureAt(double temperature) => VolumeAt(temperature).Second;

    private VolumeAndSlopes VolumeAt(double temperature)
    {
        double volume = 1 / DensityAt(temperature);
        double slope = -DensitySlopeAt(temperature) * volume * volume;
        double curvature = 2 * slope * slope / volume - _densityCurvature.At(temperature) * volume * volume;
        return new VolumeAndSlopes(volume, slope, curvature);
    }

    /// <summary>The specific volume in m³/kg with its first two derivatives by temperature.</summary>
    private readonly record struct VolumeAndSlopes(double Value, double First, double Second);
}
