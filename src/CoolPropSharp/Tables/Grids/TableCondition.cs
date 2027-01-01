namespace CoolPropSharp.Tables.Grids;

/// <summary>What <see cref="GridStateFinder"/> finds: a fluid with one phase, or one that boils.</summary>
internal abstract record TableCondition;

/// <summary>A fluid with one phase.</summary>
/// <param name="Table">The table that describes it.</param>
/// <param name="Point">Its place there.</param>
/// <param name="Side">The side of the saturation curve on which it lies.</param>
internal sealed record UniformCondition(InterpolatedTable Table, GridPoint Point, FluidSide Side) : TableCondition;

/// <summary>Liquid and vapour in equilibrium.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="Quality">Amount of vapour divided by the total amount, from 0 to 1.</param>
internal sealed record SaturatedCondition(double Temperature, double Pressure, double Quality) : TableCondition;
