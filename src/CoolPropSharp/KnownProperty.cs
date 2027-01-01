namespace CoolPropSharp;

/// <summary>One of the two properties that a state is calculated from, with its value in SI units.</summary>
internal readonly record struct KnownProperty(Property Property, double Value)
{
    /// <summary>Whether this is enthalpy, entropy or internal energy per mole.</summary>
    public bool IsMolarEnergy => Property
        is Property.MolarEnthalpy
        or Property.MolarEntropy
        or Property.MolarInternalEnergy;

    /// <exception cref="OutOfRangeException">The value is not a finite number.</exception>
    public static KnownProperty Finite(Property property, double value) => double.IsFinite(value)
        ? new KnownProperty(property, value)
        : throw new OutOfRangeException(
            $"The value {value} is not possible for {property}. It must be a finite number.");

    /// <summary>
    /// Returns two properties in the order of the enumeration. The order in which a user gives them has no meaning, so
    /// sorting halves the number of cases that a model has to distinguish.
    /// </summary>
    public static (KnownProperty First, KnownProperty Second) Sort(KnownProperty a, KnownProperty b) =>
        a.Property <= b.Property ? (a, b) : (b, a);
}
