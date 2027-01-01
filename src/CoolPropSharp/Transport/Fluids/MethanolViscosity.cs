using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Numerics;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>
/// Viscosity of methanol after H. W. Xiang, A. Laesecke and M. L. Huber, J. Phys. Chem. Ref. Data 35 (2006) 1597.
/// </summary>
/// <remarks>
/// A gas is described by the kinetic theory, a dense fluid by the theory of Enskog for hard spheres. A smooth function
/// blends the two at the critical density.
/// </remarks>
internal static class MethanolViscosity
{
    private const double CriticalTemperature = 512.6;

    /// <summary>In kg/m³.</summary>
    private const double CriticalDensity = 273;

    /// <summary>Size of a hard sphere at the critical point in m.</summary>
    private const double CriticalDiameter = 0.7193422e-9;

    /// <summary>In kg/mol, as in the publication.</summary>
    private const double MolarMass = 0.03204216;

    /// <summary>Reduced dipole moment of the Stockmayer potential.</summary>
    private const double Polarity = 0.4575;

    private static readonly Molecule s_molecule = new(Diameter: 0.3408e-9, WellDepth: 577.87);

    /// <summary>The second viscosity virial coefficient as a sum of powers of the reduced temperature.</summary>
    private static readonly ImmutableArray<PowerCoefficients> s_virialCoefficient;

    /// <summary>Hard-sphere diameter: factors of the powers 0, 1, ... of the inverse reduced temperature.</summary>
    private static readonly ImmutableArray<double> s_diameterOfTemperature;

    /// <summary>Hard-sphere diameter: factors of the powers 1, 2, ... of the reduced density.</summary>
    private static readonly ImmutableArray<double> s_diameterOfDensity;

    static MethanolViscosity()
    {
        DataNode file = CoefficientFile.Read("methanol-viscosity");
        s_virialCoefficient = file.Child("second_virial").Powers("b", "t");
        s_diameterOfTemperature = file.Numbers("hard_sphere_temperature");
        s_diameterOfDensity = file.Numbers("hard_sphere_density");
    }

    /// <summary>Returns the viscosity in Pa·s.</summary>
    public static double At(TransportState state)
    {
        double reducedDensity = state.MassDensity / CriticalDensity;
        double weightOfGas = 1 / (1 + Exp(5 * (reducedDensity - 1)));
        return Dilute(state.Temperature)
            * (weightOfGas * Gas(state) + (1 - weightOfGas) * HardSpheres(state, reducedDensity));
    }

    /// <summary>The kinetic theory with a correction of the collision integral for polar molecules.</summary>
    private static double Dilute(double temperature)
    {
        double t = s_molecule.ReducedTemperature(temperature);
        double polar = 0.10225 * Pow(t, -0.97346) + 0.10657 * Exp(-0.34528 * t) - 0.44557 * Exp(-2.58055 * t);
        double correction = 1 + Pow(Polarity, 2) / (1 + 0.95976e-3 * Pow(Polarity, 6)) * polar;
        return s_molecule.DiluteViscosity(
            temperature, MolarMass, 26.6957e-9, Molecule.CollisionIntegral(t) * correction);
    }

    /// <summary>Viscosity of the gas relative to the dilute gas: a virial series.</summary>
    private static double Gas(TransportState state)
    {
        double t = s_molecule.ReducedTemperature(state.Temperature);
        double x = s_molecule.MolarVolume * state.MolarDensity;
        double second = s_virialCoefficient.At(t);
        double third = 1.86222085e-3 * Pow(t, 3) * Exp(9.990338 / Sqrt(t));
        return 1 + second * x + third * x * x;
    }

    /// <summary>Viscosity of dense hard spheres relative to the dilute gas.</summary>
    private static double HardSpheres(TransportState state, double reducedDensity)
    {
        double diameter = CriticalDiameter * (
            Polynomial.At(CriticalTemperature / state.Temperature, s_diameterOfTemperature.AsSpan())
            + reducedDensity * Polynomial.At(reducedDensity, s_diameterOfDensity.AsSpan()));

        // Four times the volume that the spheres fill, and the radial distribution function at contact.
        double b = 2 * PI / 3 * Molecule.AvogadroConstant * Pow(diameter, 3) * state.MolarDensity;
        double packing = b / 4;
        double g = (1 - packing / 2) / Pow(1 - packing, 3);
        return 1 / g + 0.8 * b + 0.761 * g * b * b;
    }
}
