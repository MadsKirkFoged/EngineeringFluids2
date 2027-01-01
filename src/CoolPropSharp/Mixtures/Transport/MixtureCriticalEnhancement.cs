using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Transport;

namespace CoolPropSharp.Mixtures.Transport;

/// <summary>
/// The enhancement of the thermal conductivity of a mixture near its critical point. The equations are those of a pure fluid, see
/// <see cref="CriticalEnhancement"/>. Each parameter is the average over the components, weighted with the mole fractions.
/// </summary>
/// <remarks>
/// <para>
/// Z. Li, Y. Duan and X. Yang, Ind. Eng. Chem. Res. 63 (2024) 18160. The equations also need a critical pressure and a critical
/// density. The real critical point of a mixture has to be searched, which takes a thousand times longer than all the rest, and some
/// mixtures have none. So the point that reduces temperature and density in the equation of state stands for it. For a pure fluid
/// both are the same.
/// </para>
/// <para>Helium and heavy water have no parameters. The average is over the others then.</para>
/// </remarks>
internal static class MixtureCriticalEnhancement
{
    // Universal numbers of the publication.
    private const double Amplitude = 1.02;
    private const double CompressibilityExponent = 1.239;

    /// <summary>Returns the enhancement in W/(m·K).</summary>
    /// <param name="state">The state.</param>
    /// <param name="fluids">The components.</param>
    /// <param name="viscosityAt">Returns the viscosity in Pa·s. It is only called when it is needed.</param>
    public static double ConductivityAt(
        MixtureTransportState state,
        ImmutableArray<EntropyScalingFluid> fluids,
        Func<MixtureTransportState, double> viscosityAt)
    {
        if (ParametersOf(state.Composition, fluids) is not { } parameters)
        {
            return 0;
        }

        EquationOfState equation = state.Equation;
        double reference = parameters.ReferenceTemperature!.Value;
        double susceptibility = CriticalEnhancement.ExcessSusceptibilityOf(
            state.Uniform,
            equation.PressureAt(reference, state.Density).First,
            equation.PressureAt(equation.ReducingTemperature, equation.ReducingDensity).Pressure,
            equation.ReducingDensity,
            reference);

        // Far from the critical point the sum of all terms can be negative, which has no meaning.
        return CriticalEnhancement.IsNoticeable(susceptibility)
            ? Math.Max(0, CriticalEnhancement.Conductivity(
                parameters, state.Uniform, susceptibility, viscosityAt(state)))
            : 0;
    }

    private static OlchowySengersData? ParametersOf(Composition composition, ImmutableArray<EntropyScalingFluid> fluids)
    {
        double weight = Sum(_ => 1);
        return weight == 0 ? null : new OlchowySengersData(
            CutoffWaveNumber: Sum(critical => critical.CutoffWaveNumber) / weight,
            CorrelationLength: Sum(critical => critical.CorrelationLength) / weight,
            CompressibilityAmplitude: Sum(critical => critical.CompressibilityAmplitude) / weight,
            CompressibilityExponent,
            Amplitude,
            ReferenceTemperature: Sum(critical => critical.ReferenceTemperature) / weight);

        double Sum(Func<EntropyCriticalParameters, double> valueOf) => composition.Average(
            i => composition[i] > 0 && fluids[i].Conductivity.Critical is { } critical ? valueOf(critical) : 0);
    }
}
