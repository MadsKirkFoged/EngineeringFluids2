namespace CoolPropSharp.Api;

/// <summary>What a fluid string such as "PR::Methane[0.9]&amp;Ethane[0.1]" asks for.</summary>
/// <param name="Backend">The equations to use.</param>
/// <param name="TableSource">For a tabular backend: the backend its tables are calculated with.</param>
/// <param name="FluidNames">One name for a pure fluid, a predefined mixture or a solution; else all components.</param>
/// <param name="Fractions">
/// <para>
/// One fraction per name, or null when the string has none. A mixture always has them. Whether they count moles,
/// mass or volume depends on the backend and, for incompressible solutions, on the fluid.
/// </para>
/// <para>
/// As in CoolProp, their sum is not checked, and a fraction behind a single pure fluid or predefined mixture has
/// no effect: "Water[0.5]" is water. Empty brackets behind a single name, as in "MEG[]", give NaN.
/// </para>
/// </param>
/// <param name="TableOptions">For a tabular backend: its options as JSON text, or null.</param>
internal sealed record FluidSpecification(
    Backend Backend,
    Backend? TableSource,
    IReadOnlyList<string> FluidNames,
    IReadOnlyList<double>? Fractions,
    string? TableOptions);
