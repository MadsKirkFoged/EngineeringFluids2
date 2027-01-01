using CoolPropSharp.Data;
using CoolPropSharp.Mixtures.Gerg;

namespace CoolPropSharp;

/// <summary>A single component of <see cref="GergModel"/> as a pure fluid.</summary>
/// <remarks>
/// It is calculated like every other pure fluid, by a <see cref="PureFluidModel"/> with the short equation of the
/// publication. This class adds the range of temperatures, 60 K to 700 K.
/// </remarks>
public sealed class PureGergModel : FluidModel
{
    private readonly PureFluidModel _fluid;
    private readonly bool _checkLimits;

    private PureGergModel(PureFluidModel fluid, bool checkLimits)
    {
        _fluid = fluid;
        _checkLimits = checkLimits;
    }

    /// <param name="edition">The edition of the equation.</param>
    /// <param name="name">For example "methane", or another name of this fluid in the general library.</param>
    /// <param name="options">Settings, or null for the usual ones.</param>
    /// <exception cref="UnknownFluidException">The fluid does not exist, or it is not a component.</exception>
    public static PureGergModel Create(GergEdition edition, string name, PureFluidOptions? options = null) =>
        Create(GergTables.Of(edition).Find(name), options ?? PureFluidOptions.Default);

    /// <param name="fluid">The data of a component, possibly with another reference state.</param>
    /// <param name="options">Settings.</param>
    internal static PureGergModel Create(FluidData fluid, PureFluidOptions options) =>
        new(new PureFluidModel(fluid, options, FluidLibrary.Shipped), options.CheckLimits);

    /// <inheritdoc/>
    public override string Name => _fluid.Name;

    /// <inheritdoc/>
    public override double MolarMass => _fluid.MolarMass;

    /// <inheritdoc/>
    public override FluidDescription Description => _fluid.Description;

    /// <inheritdoc/>
    public override double Constant(Property property) => property switch
    {
        Property.MinimumTemperature => GergTables.MinimumTemperature,
        Property.TriplePointTemperature or Property.TriplePointPressure or Property.MinimumPressure =>
            throw new PropertyNotAvailableException("The GERG equations have no triple point."),
        _ => _fluid.Constant(property),
    };

    /// <inheritdoc/>
    /// <remarks>
    /// The curve is not limited to 60 K. It can go down to the lowest temperature of the saturation curve in the GERG data, about
    /// 0.3 times the critical temperature, or 0.37 times for water. Three of the four curves of helium only begin below 60 K.
    /// </remarks>
    public override IReadOnlyList<IdealCurvePoint> CalculateIdealCurve(IdealCurve curve) => _fluid.CalculateIdealCurve(curve);

    /// <inheritdoc/>
    /// <inheritdoc cref="PureFluidModel.StateAt" path="/remarks"/>
    public override PureFluidState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null)
    {
        PureFluidState state = _fluid.StateAt(first, firstValue, second, secondValue, imposedPhase);
        return _checkLimits
            && state.Temperature is < GergTables.MinimumTemperature or > GergTables.MaximumTemperature
            ? throw new OutOfRangeException(
                $"The equations are valid from {GergTables.MinimumTemperature} K to {GergTables.MaximumTemperature} K, "
                + $"but the temperature is {state.Temperature} K.")
            : state;
    }
}
