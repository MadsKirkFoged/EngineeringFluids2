using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.IdealGas;
using CoolPropSharp.Mixtures;

namespace CoolPropSharp.Cubics;

/// <summary>The constants of one fluid in a certain cubic equation.</summary>
/// <param name="fluid">The fluid.</param>
/// <param name="form">The cubic equation.</param>
/// <param name="gasConstant">R in J/(mol·K).</param>
internal sealed class CubicComponent(CubicFluid fluid, CubicForm form, double gasConstant)
{
    private readonly double _soaveSlope = form.SoaveSlope(fluid.AcentricFactor);

    private readonly double _rootOfCriticalAttraction = Math.Sqrt(
        form.OmegaA / fluid.CriticalPressure) * gasConstant * fluid.CriticalTemperature;

    public CubicFluid Fluid => fluid;

    /// <summary>b in m³/mol: the volume that remains at infinite pressure, before the translation.</summary>
    public double Covolume { get; } =
        form.OmegaB * gasConstant * fluid.CriticalTemperature / fluid.CriticalPressure;

    /// <summary>c in m³/mol.</summary>
    public double Translation => fluid.VolumeTranslation;

    /// <summary>In mol/m³, from the critical compressibility factor of the equation.</summary>
    public double CriticalDensity { get; } = CriticalDensityOf(fluid, form, gasConstant);

    /// <summary>
    /// The ideal-gas part of the Helmholtz energy. If it is not known, there is only the part that depends on density, so
    /// that the equation still gives the right pressure and fugacity.
    /// </summary>
    public HelmholtzEnergy IdealGas { get; } =
        fluid.IdealGas?.ToHelmholtzEnergy(CriticalDensityOf(fluid, form, gasConstant), gasConstant)
        ?? new HelmholtzEnergy([new LeadTerm(0, 0)]);

    /// <summary>The square root of a(T) as a function of tau = 1 K / T.</summary>
    public PowerSeries RootOfAttractionAt(double tau)
    {
        PowerSeries reducedTemperature = (fluid.CriticalTemperature * PowerSeries.Variable(tau)).Reciprocal();
        return _rootOfCriticalAttraction * fluid.Attraction.RootAt(reducedTemperature, _soaveSlope);
    }

    /// <summary>What the solvers for mixtures need to know.</summary>
    public MixtureComponent ToMixtureComponent() => new()
    {
        Name = fluid.Name,
        MolarMass = fluid.MolarMass,
        CriticalTemperature = fluid.CriticalTemperature,
        CriticalPressure = fluid.CriticalPressure,
        CriticalDensity = CriticalDensity,
        AcentricFactor = fluid.AcentricFactor,
    };

    private static double CriticalDensityOf(CubicFluid fluid, CubicForm form, double gasConstant) => 1 / (
        form.CriticalCompressibility * gasConstant * fluid.CriticalTemperature / fluid.CriticalPressure
        - fluid.VolumeTranslation);
}
