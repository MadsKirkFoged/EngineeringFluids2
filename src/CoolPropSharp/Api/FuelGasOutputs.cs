using System.Collections.Frozen;

namespace CoolPropSharp.Api;

/// <summary>A property that only fuel gases have.</summary>
/// <remarks>
/// They are not in <see cref="PropertyCatalogue"/>, because the models do not calculate them. They follow from other properties, in
/// the same way for every model.
/// </remarks>
internal static class FuelGasOutputs
{
    private static readonly FrozenDictionary<string, RequestedOutput> s_byName = new Dictionary<string, RequestedOutput>
    {
        ["HHVmolar"] = new HeatingValueOutput(quality => quality.MolarGrossHeatingValue),
        ["HHVmass"] = new HeatingValueOutput(quality => quality.MassGrossHeatingValue),
        ["LHVmolar"] = new HeatingValueOutput(quality => quality.MolarNetHeatingValue),
        ["LHVmass"] = new HeatingValueOutput(quality => quality.MassNetHeatingValue),
        ["FPV"] = new SupercompressibilityOutput(),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Returns the output with this name, or null.</summary>
    public static RequestedOutput? Find(string name) => s_byName.GetValueOrDefault(name);
}

/// <summary>A heating value of the ideal gas at 25 °C, for example "HHVmolar". It does not depend on the state.</summary>
/// <param name="Select">Selects the value.</param>
internal sealed record HeatingValueOutput(Func<GasQuality, double> Select) : RequestedOutput
{
    public override bool IsConstantOfFluid => true;

    public override double ReadFrom(FluidState state) => ReadFrom(state.Model);

    public override double ReadFrom(FluidModel model) => Select(GasQuality.Of(model, ReferenceConditions.Celsius25And0));
}

/// <summary>The supercompressibility factor "FPV".</summary>
internal sealed record SupercompressibilityOutput : RequestedOutput
{
    public override double ReadFrom(FluidState state) => Supercompressibility.FactorOf(state);
}
