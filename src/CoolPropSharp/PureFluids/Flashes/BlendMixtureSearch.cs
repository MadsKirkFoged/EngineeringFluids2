using CoolPropSharp.Numerics;
using CoolPropSharp.Saturation;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>
/// Finds a boiling blend, of which neither temperature nor pressure is known, by its pressure. At each pressure one of the two known
/// properties gives the quality of the mixture, and the other one shows whether the pressure is too high.
/// </summary>
/// <remarks>
/// <para>
/// Only the pressure determines both phases of a blend directly. A search for the temperature needs another search for the pressure at
/// each temperature, and the thorough search for mixtures looks at 200 places of the saturation curve first. Both take more than ten
/// times as long. They remain responsible for all that this search does not find.
/// </para>
/// <para>
/// When a mixture is heated in a closed container, pressure and energies rise. So there is only one mixture with a density and an
/// energy. Next to the critical point the fitted curves do not agree with the equation of state well enough for this, and the search
/// does not go there.
/// </para>
/// <para>
/// When a mixture is compressed without exchange of heat, its enthalpy should rise, too: dh = v·dp. But that needs phases in exact
/// equilibrium. With the fitted curves the enthalpy falls again where only few bubbles are left, so a second mixture with a higher
/// pressure can have the same enthalpy and entropy. The first one is the result of the thorough search. This search returns the same
/// one or none, because it only ends where the enthalpy rises above the wanted value.
/// </para>
/// </remarks>
internal sealed class BlendMixtureSearch(PureFluidEquations fluid)
{
    /// <summary>The highest pressure of the search, as a fraction of the highest one of the saturation curve.</summary>
    private const double HighestPressure = 0.9;

    /// <summary>Largest error of a property in a result, as a fraction of its typical size.</summary>
    private const double LargestError = 1e-10;

    /// <summary>
    /// With less vapour than this fraction, or as little liquid, the fluid may as well be a single phase. The curves and the equation
    /// of state do not fit to each other exactly enough to decide it here.
    /// </summary>
    private const double AlmostUniform = 1e-4;

    /// <summary>
    /// The mixture with a density and an energy, or null if this search does not find it. A single phase is mostly recognised after one
    /// evaluation of the equation of state.
    /// </summary>
    /// <param name="density">In mol/m³.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    public FlashResult? FindByDensity(double density, Property property, double value)
    {
        AncillaryCurve curve = density > fluid.Limits.CriticalDensity
            ? fluid.Ancillaries.LiquidDensity
            : fluid.Ancillaries.VapourDensity;
        double boilingEnds = curve.TemperatureAt(density);
        bool boils = value < fluid.Equation.At(boilingEnds, density)[property]; // With more energy it is a single phase.
        FlashResult? mixture = boils ? Find(phases => phases.QualityAtDensity(density), property, value) : null;
        return mixture is null ? null : mixture with { Density = density };
    }

    /// <summary>The mixture with an enthalpy and an entropy, or null if this search does not find it.</summary>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="entropy">In J/(mol·K).</param>
    public FlashResult? FindByEntropy(double enthalpy, double entropy) => Find(
        phases => fluid.QualityOf(phases, Property.MolarEntropy, entropy), Property.MolarEnthalpy, enthalpy);

    private FlashResult? Find(Func<SaturatedPhases, double> qualityIn, Property property, double value)
    {
        // The logarithm of the pressure is nearly a straight line over the temperature.
        double lowest = Math.Log(fluid.Limits.TriplePressure);
        double highest = Math.Log(HighestPressure * fluid.Limits.HighestSaturationPressure);

        // Above the pressure at which the last bubble vanishes, the calculated quality is negative, and with it the energies would
        // fall again. Those of the boiling liquid rise.
        TwoPhaseProperties MixtureAt(double logarithm)
        {
            SaturatedPhases phases = fluid.Saturation.AtPressure(Math.Exp(logarithm));
            return new TwoPhaseProperties(fluid.Equation, phases, Math.Max(qualityIn(phases), 0));
        }

        RootResult root = BracketedRoot.Brent(logarithm => MixtureAt(logarithm)[property] - value, lowest, highest);
        if (!root.Found)
        {
            return null;
        }

        TwoPhaseProperties mixture = MixtureAt(root.Root);
        return mixture.Quality is > AlmostUniform and < 1 - AlmostUniform
            && Math.Abs(mixture[property] - value) <= LargestError * fluid.SizeOf(property)
                ? FlashResult.TwoPhase(mixture)
                : null;
    }
}
