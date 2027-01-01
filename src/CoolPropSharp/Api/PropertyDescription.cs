namespace CoolPropSharp;

/// <summary>What the text functions of <see cref="CoolProp"/> know about a property.</summary>
/// <param name="Property">The property itself.</param>
/// <param name="Name">Its main name, for example "Dmass".</param>
/// <param name="Units">Its SI units as text, or "-" for a number without units.</param>
/// <param name="Meaning">A short description.</param>
/// <param name="IsInput">Whether a state can be defined with it. Every property can be an output.</param>
/// <param name="IsConstant">Whether it belongs to the fluid itself, so that no state is needed.</param>
/// <param name="Aliases">Other names, for example "D". The upper-case form of every name works too.</param>
public sealed record PropertyDescription(
    Property Property,
    string Name,
    string Units,
    string Meaning,
    bool IsInput,
    bool IsConstant,
    IReadOnlyList<string> Aliases);
