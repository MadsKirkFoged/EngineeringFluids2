using CoolPropSharp.Numerics;

namespace CoolPropSharp.Saturation;

/// <summary>
/// The properties of the saturated liquid, or of the saturated vapour, as functions of temperature in K.
/// </summary>
/// <remarks>
/// Use <see cref="ChebyshevCurve.At"/> for the value at a temperature and <see cref="ChebyshevCurve.FindAll"/> for
/// the temperatures at a value. There can be several: water has its largest liquid density near 277 K, and the
/// enthalpy of a saturated vapour has a maximum.
/// </remarks>
internal sealed class SaturatedPhaseCurves
{
    private readonly Lazy<ChebyshevCurve> _enthalpy;
    private readonly Lazy<ChebyshevCurve> _entropy;
    private readonly Lazy<ChebyshevCurve> _internalEnergy;

    public SaturatedPhaseCurves(ChebyshevCurve density, CaloricEquations equations)
    {
        Density = density;

        // The caloric curves cost thousands of evaluations of the equation of state and are often not needed.
        _enthalpy = new Lazy<ChebyshevCurve>(() => density.Transform(equations.Enthalpy));
        _entropy = new Lazy<ChebyshevCurve>(() => density.Transform(equations.Entropy));
        _internalEnergy = new Lazy<ChebyshevCurve>(() => density.Transform(equations.InternalEnergy));
    }

    /// <summary>Molar density in mol/m3.</summary>
    public ChebyshevCurve Density { get; }

    /// <summary>Molar enthalpy in J/mol.</summary>
    public ChebyshevCurve Enthalpy => _enthalpy.Value;

    /// <summary>Molar entropy in J/(mol K).</summary>
    public ChebyshevCurve Entropy => _entropy.Value;

    /// <summary>Molar internal energy in J/mol.</summary>
    public ChebyshevCurve InternalEnergy => _internalEnergy.Value;
}
