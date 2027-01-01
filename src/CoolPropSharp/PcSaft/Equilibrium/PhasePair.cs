namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>A liquid and a vapour with the same temperature, pressure and fugacities.</summary>
/// <param name="Liquid">The phase that is packed more densely.</param>
/// <param name="Vapour">The other phase. If a mixture separates into two liquids, this is the lighter one.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="Quality">Amount of vapour divided by total amount.</param>
internal sealed record PhasePair(UniformPhase Liquid, UniformPhase Vapour, double Pressure, double Quality)
{
    /// <summary>In K.</summary>
    public double Temperature => Liquid.Temperature;

    /// <summary>In mol/m³, of both phases together. Volumes add up, not densities.</summary>
    public double Density => 1 / ((1 - Quality) / Liquid.Density + Quality / Vapour.Density);

    /// <summary>
    /// Whether the lighter phase is a liquid too: a gas of the same composition would have to condense to become like
    /// it. If it can be compressed to this density without condensing, it is a dense gas, as in natural gas at a high
    /// pressure.
    /// </summary>
    public bool HasTwoLiquids
    {
        get
        {
            const double Rounding = 1e-6;
            return Vapour.PackingFraction > PureCriticalPoint.TypicalPacking
                && Vapour.FindIsotherm() is { HasLiquidAndGas: true } isotherm
                && !(isotherm.FindGas(Pressure)?.Density > Vapour.Density * (1 - Rounding));
        }
    }
}
