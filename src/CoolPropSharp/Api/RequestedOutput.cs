namespace CoolPropSharp.Api;

/// <summary>Something a user can ask of a state: a property, a derivative or a value of a fuel gas.</summary>
internal abstract record RequestedOutput
{
    /// <summary>Whether the value belongs to the fluid, so that no state is needed.</summary>
    public virtual bool IsConstantOfFluid => false;

    public abstract double ReadFrom(FluidState state);

    /// <summary>Returns the value if <see cref="IsConstantOfFluid"/> is true.</summary>
    public virtual double ReadFrom(FluidModel model) =>
        throw new InvalidOperationException("This output depends on the state.");
}

/// <summary>A property, for example "Dmass".</summary>
internal sealed record PropertyOutput(Property Property) : RequestedOutput
{
    /// <summary>The number that CoolProp reports as vapour quality of a single phase.</summary>
    private const double QualityOfSinglePhase = -1;

    public override bool IsConstantOfFluid => PropertyCatalogue.IsConstant(Property);

    public override double ReadFrom(FluidModel model) => model.Constant(Property);

    public override double ReadFrom(FluidState state) => Property switch
    {
        Property.MolarQuality => state.VapourQuality ?? QualityOfSinglePhase,
        _ when IsConstantOfFluid => state.Model.Constant(Property),
        _ => state[Property],
    };
}

/// <summary>A partial derivative, for example "d(Hmass)/d(T)|P".</summary>
internal sealed record PartialDerivativeOutput(Property Of, Property WithRespectTo, Property HeldConstant)
    : RequestedOutput
{
    public override double ReadFrom(FluidState state) => state.PartialDerivative(Of, WithRespectTo, HeldConstant);
}

/// <summary>
/// The derivative of a partial derivative, for example "d(d(P)/d(Dmolar)|T)/d(Dmolar)|T".
/// </summary>
internal sealed record SecondPartialDerivativeOutput(
    PartialDerivativeOutput First, Property WithRespectTo, Property HeldConstant)
    : RequestedOutput
{
    public override double ReadFrom(FluidState state) => state.SecondPartialDerivative(
        First.Of, First.WithRespectTo, First.HeldConstant, WithRespectTo, HeldConstant);
}

/// <summary>A derivative along the saturation curve, for example "d(P)/d(T)|sigma".</summary>
internal sealed record SaturationDerivativeOutput(Property Of, Property WithRespectTo) : RequestedOutput
{
    public override double ReadFrom(FluidState state) => state.SaturationDerivative(Of, WithRespectTo);
}
