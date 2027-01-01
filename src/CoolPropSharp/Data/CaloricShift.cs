namespace CoolPropSharp.Data;

/// <summary>A constant that is added to enthalpy and entropy, to use another reference state.</summary>
/// <param name="Enthalpy">In J/mol. Internal energy grows by the same amount.</param>
/// <param name="Entropy">In J/(mol·K).</param>
internal readonly record struct CaloricShift(double Enthalpy, double Entropy)
{
    public static CaloricShift operator +(CaloricShift a, CaloricShift b) =>
        new(a.Enthalpy + b.Enthalpy, a.Entropy + b.Entropy);

    public static CaloricShift operator -(CaloricShift a, CaloricShift b) =>
        new(a.Enthalpy - b.Enthalpy, a.Entropy - b.Entropy);

    public static CaloricShift operator *(CaloricShift shift, double factor) =>
        new(shift.Enthalpy * factor, shift.Entropy * factor);
}
