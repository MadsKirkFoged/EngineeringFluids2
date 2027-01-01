using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using static System.Math;

namespace CoolPropSharp.Transport;

/// <summary>
/// The method of T.-H. Chung, M. Ajlan, L. L. Lee and K. E. Starling, Ind. Eng. Chem. Res. 27 (1988) 671. It predicts
/// the viscosity from the critical point, the acentric factor and the dipole moment.
/// </summary>
/// <remarks>
/// The symbols are those of the publication, and so are the units inside: cm³/mol, g/mol and poise. The association
/// parameter kappa of the publication is 0, because no fluid here needs it.
/// </remarks>
internal sealed class ChungViscosity
{
    private const double PascalSecondsPerPoise = 0.1;

    private static readonly ImmutableArray<double>[] s_coefficients = ReadCoefficients();

    private readonly double _criticalTemperature;
    private readonly double _molarMass;

    /// <summary>Critical volume in cm³/mol.</summary>
    private readonly double _criticalVolume;

    /// <summary>Correction of the dilute gas for the shape and polarity of the molecule.</summary>
    private readonly double _shapeFactor;

    /// <summary>The coefficients A1 to A10. The element 0 is not used.</summary>
    private readonly double[] _a;

    public ChungViscosity(ChungViscosityData data)
    {
        _criticalTemperature = data.CriticalTemperature;
        _molarMass = data.MolarMass * 1000;
        _criticalVolume = 1e6 / data.CriticalDensity;

        double reducedDipole = 131.3 * data.DipoleMoment / Sqrt(_criticalVolume * data.CriticalTemperature);
        double polarity = Pow(reducedDipole, 4);
        _shapeFactor = 1 - 0.2756 * data.AcentricFactor + 0.059035 * polarity;

        (ImmutableArray<double> a0, ImmutableArray<double> a1, ImmutableArray<double> a2) =
            (s_coefficients[0], s_coefficients[1], s_coefficients[2]);
        _a = [0, .. a0.Select((constant, i) => constant + a1[i] * data.AcentricFactor + a2[i] * polarity)];
    }

    /// <summary>Returns the viscosity in Pa·s.</summary>
    public double At(TransportState state)
    {
        double temperature = state.Temperature;
        double reducedTemperature = 1.2593 * temperature / _criticalTemperature;
        double area = Pow(_criticalVolume, 2.0 / 3);
        double dilute = 4.0785e-5 * Sqrt(_molarMass * temperature) * _shapeFactor
            / (area * CollisionIntegral(reducedTemperature));

        double y = state.MolarDensity * 1e-6 * _criticalVolume / 6;
        double g1 = (1 - y / 2) / Pow(1 - y, 3);
        double g2 = (_a[1] * (1 - Exp(-_a[4] * y)) / y + _a[2] * g1 * Exp(_a[5] * y) + _a[3] * g1)
            / (_a[1] * _a[4] + _a[2] + _a[3]);

        double kinetic = dilute * (1 / g2 + _a[6] * y);
        double dense = 36.344e-6 * Sqrt(_molarMass * _criticalTemperature) / area * _a[7] * y * y * g2
            * Exp(_a[8] + _a[9] / reducedTemperature + _a[10] / (reducedTemperature * reducedTemperature));
        return (kinetic + dense) * PascalSecondsPerPoise;
    }

    /// <summary>The collision integral of Neufeld et al. with its sine term.</summary>
    private static double CollisionIntegral(double reducedTemperature) =>
        Molecule.CollisionIntegral(reducedTemperature)
        - 6.435e-4 * Pow(reducedTemperature, 0.14874) * Sin(18.0323 * Pow(reducedTemperature, -0.76830) - 7.27371);

    private static ImmutableArray<double>[] ReadCoefficients()
    {
        DataNode file = CoefficientFile.Read("chung-viscosity");
        return [file.Numbers("a0"), file.Numbers("a1"), file.Numbers("a2")];
    }
}
