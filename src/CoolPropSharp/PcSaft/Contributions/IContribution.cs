namespace CoolPropSharp.PcSaft.Contributions;

/// <summary>One physical effect that contributes to the residual Helmholtz energy.</summary>
/// <remarks>
/// A contribution only states its energy. All derivatives follow from the type <see cref="Differentiable"/>.
/// </remarks>
internal interface IContribution
{
    /// <summary>Returns the Helmholtz energy per molecule, divided by k T.</summary>
    Differentiable EnergyOf(SegmentMixture mixture);
}
