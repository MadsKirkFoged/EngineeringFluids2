using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Mixtures.Transport;

namespace CoolPropSharp.Mixtures.AmmoniaWater;

/// <summary>Viscosity and thermal conductivity of ammonia and water.</summary>
/// <remarks>
/// <para>
/// The viscosity, and the conductivity of the gas, come from <see cref="EntropyScaling"/>. That method gives a viscosity of thin
/// ammonia gas that is 18 % too high, because the potential it uses does not know that the molecule is polar. So the correlations
/// of the pure fluids give the viscosity of both dilute gases here.
/// </para>
/// <para>
/// For the conductivity of the liquid, entropy scaling is wrong by 43 % on average and by up to 94 %, compared with the
/// measurements of the publication in <see cref="AmmoniaWaterLiquidConductivity"/>. So the liquid has a value only where that
/// publication gives one.
/// </para>
/// </remarks>
internal sealed class AmmoniaWaterTransport : IMixtureTransport
{
    /// <summary>In mol/m³. A gas of this density has the viscosity of the dilute gas.</summary>
    private const double DiluteDensity = 1e-6;

    private readonly EntropyScaling _scaling;
    private readonly AmmoniaWaterLiquidConductivity _liquid;

    /// <param name="fluids">Ammonia and water in any order.</param>
    /// <param name="indexOfAmmonia">0 if ammonia is the first component, 1 if it is the second.</param>
    public AmmoniaWaterTransport(ImmutableArray<FluidData> fluids, int indexOfAmmonia)
    {
        PureFluidOptions withoutLimits = PureFluidOptions.Default with { CheckLimits = false };
        ImmutableArray<Lazy<PureFluidModel>> pure = [.. fluids.Select(fluid =>
            new Lazy<PureFluidModel>(() => new PureFluidModel(fluid, withoutLimits, FluidLibrary.Shipped)))];
        _scaling = new EntropyScaling([.. fluids.Select((fluid, i) => new EntropyScalingFluid(fluid)
        {
            OwnDiluteViscosity = temperature => DiluteViscosityOf(pure[i].Value, temperature),
        })]);
        _liquid = new AmmoniaWaterLiquidConductivity(pure[indexOfAmmonia], pure[1 - indexOfAmmonia], indexOfAmmonia);
    }

    /// <inheritdoc/>
    public double ViscosityAt(MixtureTransportState state) => _scaling.ViscosityAt(state);

    /// <inheritdoc/>
    /// <exception cref="OutOfRangeException">The liquid is outside the range of the measurements.</exception>
    public double ConductivityAt(MixtureTransportState state) => state.Density > state.Equation.ReducingDensity
        ? _liquid.At(state.Temperature, state.Pressure, state.Composition)
        : _scaling.ConductivityAt(state);

    private static double DiluteViscosityOf(PureFluidModel fluid, double temperature) =>
        fluid.Transport.Viscosity.At(fluid.Transport.StateAt(temperature, DiluteDensity));
}
