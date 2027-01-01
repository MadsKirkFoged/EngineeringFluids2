using CoolPropSharp.Data;
using CoolPropSharp.Mixtures.Transport;
using CoolPropSharp.Transport;

namespace CoolPropSharp.Mixtures;

/// <summary>
/// A rough estimate for the viscosity and the thermal conductivity of a mixture. Each component is evaluated as a pure
/// fluid at the temperature and the molar density of the mixture, even where this fluid would boil.
/// </summary>
/// <remarks>
/// This is the estimate of CoolProp 8.1.0, whose authors call it highly approximate. It does not come from a publication, and
/// nothing is known about its error.
/// </remarks>
/// <param name="fluids">The pure components.</param>
/// <param name="library">Contains the reference fluids that some models need.</param>
internal sealed class MixtureTransport(IEnumerable<FluidData> fluids, FluidLibrary library) : IMixtureTransport
{
    /// <summary>
    /// The mixture often is at a temperature where a pure component would be solid. The equations are extrapolated then.
    /// </summary>
    private static readonly PureFluidOptions s_withoutLimits = PureFluidOptions.Default with { CheckLimits = false };

    private readonly Lazy<PureFluidModel>[] _components =
        [.. fluids.Select(fluid => new Lazy<PureFluidModel>(() => new PureFluidModel(fluid, s_withoutLimits, library)))];

    /// <summary>ln eta = sum_i x_i·ln eta_i, with the viscosity eta in Pa·s.</summary>
    /// <exception cref="PropertyNotAvailableException">There is no viscosity model for a component.</exception>
    public double ViscosityAt(MixtureTransportState state) => Math.Exp(
        Average(state.Composition, component =>
            Math.Log(component.Transport.ViscosityOf(StateOf(component, state.Temperature, state.Density)))));

    /// <summary>lambda = sum_i x_i·lambda_i in W/(m·K).</summary>
    /// <exception cref="PropertyNotAvailableException">There is no conductivity model for a component.</exception>
    public double ConductivityAt(MixtureTransportState state) =>
        Average(state.Composition, component =>
            component.Transport.ConductivityOf(StateOf(component, state.Temperature, state.Density)));

    /// <summary>
    /// A component at the density of the mixture. Where it would boil, it still counts as uniform, but its pressure is that
    /// of saturation. Only models of the friction theory depend on the pressure, for example that of hydrogen sulfide.
    /// </summary>
    private static TransportState StateOf(PureFluidModel component, double temperature, double density)
    {
        PureFluidState state = component.StateAt(Property.Temperature, temperature, Property.MolarDensity, density);
        TransportEquations transport = component.Transport;
        return new TransportState(transport, transport.Fluid.Equation.At(temperature, density), state.Pressure);
    }

    /// <summary>Absent components are not evaluated, because they do not need a model.</summary>
    private double Average(Composition composition, Func<PureFluidModel, double> valueOf) =>
        composition.Average(i => composition[i] == 0 ? 0 : valueOf(_components[i].Value));
}
