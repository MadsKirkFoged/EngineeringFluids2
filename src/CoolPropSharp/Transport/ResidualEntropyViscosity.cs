using CoolPropSharp.Data;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Transport;

/// <summary>
/// Viscosity from the residual entropy, after I. H. Bell, 16th International Refrigeration and Air Conditioning
/// Conference at Purdue (2016). Divided by that of the dilute gas, the viscosity of similar fluids is nearly the same
/// function of the residual entropy per volume.
/// </summary>
internal static class ResidualEntropyViscosity
{
    /// <summary>
    /// How quickly the equation for gases takes over from that for liquids. A constant of the method.
    /// </summary>
    private const double CrossoverSharpness = 100;

    /// <summary>Returns the viscosity in Pa·s.</summary>
    public static double At(ResidualEntropyViscosityData data, Molecule molecule, TransportState state)
    {
        double residualEntropyDensity = state.MolarDensity * state.Uniform[Property.ResidualMolarEntropy];
        double x = residualEntropyDensity / data.CriticalResidualEntropyDensity;

        double liquid = Polynomial.At(x, data.Liquid.AsSpan());
        double vapour = Polynomial.At(x, data.Vapour.AsSpan());
        double weight = 1 / (1 + Math.Exp(-CrossoverSharpness * (x - data.Crossover)));
        double ofReferenceFluid = Math.Exp(weight * liquid + (1 - weight) * vapour);

        double dilute = molecule.DiluteViscosity(state.Temperature, state.Fluid.MolarMass);
        return dilute * (1 + data.C * (ofReferenceFluid - 1));
    }
}
