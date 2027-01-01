using System.Globalization;

namespace ReferenceComparison;

/// <summary>One call of <c>PropsSI</c> or <c>HAPropsSI</c> that can be put to both libraries.</summary>
internal sealed record Question(string Fluid, string Output, Inputs Inputs)
{
    /// <summary>The same condition, but asking for something else.</summary>
    public Question For(string output) => this with { Output = output };

    /// <summary>The same output, at another condition.</summary>
    public Question At(Inputs inputs) => this with { Inputs = inputs };

    /// <summary>The call as it can be pasted into code. Numbers are written with all their digits.</summary>
    public override string ToString() => Inputs.AirPressure is { } pressure
        ? string.Create(CultureInfo.InvariantCulture, $"HAPropsSI(\"{Output}\", {Inputs}, \"P\", {pressure:R})")
        : $"PropsSI(\"{Output}\", {Inputs}, \"{Fluid}\")";
}

/// <summary>The two known properties of a question, in SI units.</summary>
/// <param name="Name1">Name of the first property as <c>PropsSI</c> knows it.</param>
/// <param name="Value1">Value of the first property.</param>
/// <param name="Name2">Name of the second property.</param>
/// <param name="Value2">Value of the second property.</param>
/// <param name="ImposedPhase">
/// A phase such as "liquid" that is not to be determined but taken for granted, or null.
/// </param>
internal sealed record Inputs(string Name1, double Value1, string Name2, double Value2, string? ImposedPhase = null)
{
    /// <summary>In Pa. Only humid air has it: its state needs three properties, and one is always the pressure.</summary>
    public double? AirPressure { get; init; }

    /// <summary>Used for constants of the fluid, which need no condition.</summary>
    public static readonly Inputs None = new("", 0, "", 0);

    /// <summary>The first name as it is passed on: an imposed phase is attached with a vertical bar.</summary>
    public string Name1WithPhase => ImposedPhase is null ? Name1 : $"{Name1}|{ImposedPhase}";

    public bool Has(string name) => Name1 == name || Name2 == name;

    public bool HasDensity => Has("Dmolar") || Has("Dmass");

    public bool HasQuality => Has("Q") || Has("Qmass");

    /// <summary>The molar quality, or the one by mass. At 0 and 1, and for a fluid without components, both are the same.</summary>
    public double Quality => ValueOf(Has("Q") ? "Q" : "Qmass");

    public bool HasEnthalpyOrEntropy => Has("Hmolar") || Has("Hmass") || Has("Smolar") || Has("Smass");

    public bool HasEnthalpyAndEntropy => Are("Hmolar", "Smolar") || Are("Hmass", "Smass");

    /// <summary>Whether enthalpy, entropy or internal energy is given.</summary>
    public bool HasEnergy => HasEnthalpyOrEntropy || Has("Umolar") || Has("Umass");

    public bool Are(string nameA, string nameB) => nameA != nameB && Has(nameA) && Has(nameB);

    public double ValueOf(string name) =>
        Name1 == name ? Value1
        : Name2 == name ? Value2
        : throw new ArgumentException($"'{name}' is not one of the inputs {this}.", nameof(name));

    /// <summary>The same condition with the two properties given in the other order.</summary>
    public Inputs Swapped() => ImposedPhase is null
        ? this with { Name1 = Name2, Value1 = Value2, Name2 = Name1, Value2 = Value1 }
        : throw new InvalidOperationException("The imposed phase belongs to the first input.");

    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture, $"\"{Name1WithPhase}\", {Value1:R}, \"{Name2}\", {Value2:R}");
}
