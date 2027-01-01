using CoolPropSharp.Api;

namespace CoolPropSharp;

/// <summary>
/// The familiar functions of CoolProp: properties by name, in one line.
/// </summary>
/// <remarks>
/// <para>All values are in SI units. Typical calls:</para>
/// <code>
/// CoolProp.PropsSI("D", "T", 300, "P", 101_325, "Water");                   // density of water
/// CoolProp.PropsSI("P", "T", 300, "Q", 0, "R134a");                         // vapour pressure
/// CoolProp.PropsSI("d(Hmass)/d(T)|P", "T", 300, "P", 1e5, "Air");           // derivative
/// CoolProp.PropsSI("H", "T", 300, "P", 1e5, "Methane[0.9]&amp;Ethane[0.1]");    // mixture
/// CoolProp.PropsSI("D", "T", 300, "P", 1e5, "INCOMP::MEG-20%");             // other equations
/// </code>
/// <para>
/// Unlike the original, which returns infinity, these functions throw an exception that says what is wrong. It is always a
/// <see cref="FluidPropertyException"/>, except for mistakes in the program itself, such as a null argument.
/// <see cref="TryPropsSI(string, string, double, string, double, string, out double)"/> is the form for loops in
/// which failures are expected.
/// </para>
/// <para>
/// Most functions also accept a <see cref="FluidModel"/> instead of a fluid name. Use it for models you create
/// yourself with <see cref="LoadModel"/>.
/// </para>
/// </remarks>
public static partial class CoolProp
{
    /// <summary>The CoolProp release whose results this library reproduces.</summary>
    public const string ReferenceVersion = "8.1.0";

    private static volatile ModelCache s_models = ModelCache.Default;

    /// <summary>Held while the settings or the fluids change, so that no change gets lost.</summary>
    private static readonly Lock s_changeLock = new();

    /// <summary>
    /// The settings of all calls that name a fluid. A new value applies to the whole process, from the next call on.
    /// Models that already exist keep the settings they were created with.
    /// </summary>
    public static Configuration Configuration
    {
        get => s_models.Factory.Configuration;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            lock (s_changeLock)
            {
                ReplaceFactory(s_models.Factory.With(value));
            }
        }
    }

    // ---- Properties of a state. ----

    /// <summary>Returns a property of a fluid at the state given by two other properties.</summary>
    /// <param name="output">
    /// The wanted property, for example "D", "Hmass" or "viscosity", or a derivative: "d(Hmass)/d(T)|P",
    /// "d(P)/d(T)|sigma" along the saturation curve, or "d(d(P)/d(Dmolar)|T)/d(Dmolar)|T".
    /// <see cref="PropertyNames"/> lists all names. For fuel gases there are also "HHVmolar", "HHVmass", "LHVmolar", "LHVmass" and
    /// "FPV", see <see cref="GasQuality"/> and <see cref="Supercompressibility"/>.
    /// </param>
    /// <param name="name1">Name of the first known property. "T|liquid" also imposes a phase.</param>
    /// <param name="value1">Its value.</param>
    /// <param name="name2">Name of the second known property.</param>
    /// <param name="value2">Its value.</param>
    /// <param name="fluid">The fluid, for example "Water", "IF97::Water" or "Methane[0.9]&amp;Ethane[0.1]".</param>
    /// <exception cref="FluidPropertyException">The value cannot be calculated; the message says why.</exception>
    public static double PropsSI(
        string output, string name1, double value1, string name2, double value2, string fluid) =>
        PropsSI(output, name1, value1, name2, value2, s_models.Get(fluid));

    /// <inheritdoc cref="PropsSI(string, string, double, string, double, string)"/>
    public static double PropsSI(
        string output, string name1, double value1, string name2, double value2, FluidModel fluid)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(name1);
        ArgumentNullException.ThrowIfNull(name2);
        ArgumentNullException.ThrowIfNull(fluid);
        return new PropertyRequest([output], name1, name2).CalculateSingle(fluid, value1, value2);
    }

    /// <summary>
    /// Like <see cref="PropsSI(string, string, double, string, double, string)"/>, but returns false instead of
    /// throwing when the value cannot be calculated.
    /// </summary>
    /// <param name="output">The wanted property.</param>
    /// <param name="name1">Name of the first known property.</param>
    /// <param name="value1">Its value.</param>
    /// <param name="name2">Name of the second known property.</param>
    /// <param name="value2">Its value.</param>
    /// <param name="fluid">The fluid.</param>
    /// <param name="value">The result, or 0 when the function returns false.</param>
    public static bool TryPropsSI(
        string output, string name1, double value1, string name2, double value2, string fluid, out double value) =>
        TryCalculate(() => PropsSI(output, name1, value1, name2, value2, fluid), out value);

    /// <inheritdoc cref="TryPropsSI(string, string, double, string, double, string, out double)"/>
    public static bool TryPropsSI(
        string output, string name1, double value1, string name2, double value2, FluidModel fluid, out double value) =>
        TryCalculate(() => PropsSI(output, name1, value1, name2, value2, fluid), out value);

    /// <summary>Returns several properties at several states.</summary>
    /// <param name="outputs">The wanted properties.</param>
    /// <param name="name1">Name of the first known property.</param>
    /// <param name="values1">Its value at each state.</param>
    /// <param name="name2">Name of the second known property.</param>
    /// <param name="values2">Its value at each state.</param>
    /// <param name="fluid">The fluid.</param>
    /// <returns>
    /// A table with one row per state and one column per output. A value that cannot be calculated is null, and so
    /// is the whole row when there is no such state. Constants of the fluid can be requested with empty names and
    /// no values; they fill one row.
    /// </returns>
    /// <exception cref="ArgumentException">There are no outputs, or the lists of values differ in length.</exception>
    /// <exception cref="FluidPropertyException">
    /// A name is wrong, or not a single value could be calculated. In the second case this is the first failure.
    /// </exception>
    public static double?[,] PropsSImulti(
        IReadOnlyList<string> outputs,
        string name1, IReadOnlyList<double> values1,
        string name2, IReadOnlyList<double> values2,
        string fluid) =>
        PropsSImulti(outputs, name1, values1, name2, values2, s_models.Get(fluid));

    /// <inheritdoc cref="PropsSImulti(
    ///     IReadOnlyList{string}, string, IReadOnlyList{double}, string, IReadOnlyList{double}, string)"/>
    public static double?[,] PropsSImulti(
        IReadOnlyList<string> outputs,
        string name1, IReadOnlyList<double> values1,
        string name2, IReadOnlyList<double> values2,
        FluidModel fluid)
    {
        ArgumentNullException.ThrowIfNull(outputs);
        ArgumentNullException.ThrowIfNull(name1);
        ArgumentNullException.ThrowIfNull(values1);
        ArgumentNullException.ThrowIfNull(name2);
        ArgumentNullException.ThrowIfNull(values2);
        ArgumentNullException.ThrowIfNull(fluid);
        if (outputs.Count == 0)
        {
            throw new ArgumentException("Request at least one output.", nameof(outputs));
        }

        if (values1.Count != values2.Count)
        {
            throw new ArgumentException(
                $"Both inputs need the same number of values, but there are {values1.Count} and {values2.Count}.",
                nameof(values2));
        }

        return new PropertyRequest(outputs, name1, name2).CalculateTable(fluid, values1, values2);
    }

    /// <summary>
    /// Returns the phase at a state, for example "liquid", "gas", "twophase" or "supercritical_gas".
    /// </summary>
    /// <param name="name1">Name of the first known property.</param>
    /// <param name="value1">Its value.</param>
    /// <param name="name2">Name of the second known property.</param>
    /// <param name="value2">Its value.</param>
    /// <param name="fluid">The fluid.</param>
    /// <exception cref="FluidPropertyException">The phase cannot be determined; the message says why.</exception>
    public static string PhaseSI(string name1, double value1, string name2, double value2, string fluid) =>
        PhaseSI(name1, value1, name2, value2, s_models.Get(fluid));

    /// <inheritdoc cref="PhaseSI(string, double, string, double, string)"/>
    public static string PhaseSI(string name1, double value1, string name2, double value2, FluidModel fluid) =>
        PhaseNames.NameOf((Phase)PropsSI("Phase", name1, value1, name2, value2, fluid));

    // ---- Constants of a fluid. ----

    /// <summary>
    /// Returns a constant of a fluid, such as the critical temperature. The two arguments may be swapped.
    /// </summary>
    /// <param name="fluid">The fluid, for example "Water".</param>
    /// <param name="output">
    /// The constant, for example "Tcrit" or "molar_mass". "HHVmolar", "HHVmass", "LHVmolar" and "LHVmass" are the gross and net
    /// heating values of the ideal gas at 25 °C, see <see cref="GasQuality"/>.
    /// </param>
    /// <exception cref="FluidPropertyException">The constant is not known; the message says why.</exception>
    public static double Props1SI(string fluid, string output)
    {
        ArgumentNullException.ThrowIfNull(fluid);
        ArgumentNullException.ThrowIfNull(output);

        // No fluid has the name of a property, so there is never a doubt which argument is which.
        bool isSwapped = IsOutput(fluid) && !IsOutput(output);
        return isSwapped
            ? Props1SI(s_models.Get(output), fluid)
            : Props1SI(s_models.Get(fluid), output);

        static bool IsOutput(string name) =>
            PropertyCatalogue.TryFind(name, out _) || FuelGasOutputs.Find(name) is not null;
    }

    /// <summary>Returns a constant of a fluid, such as the critical temperature.</summary>
    /// <param name="fluid">The fluid.</param>
    /// <param name="output">The constant, for example "Tcrit" or "molar_mass".</param>
    /// <exception cref="FluidPropertyException">The constant is not known; the message says why.</exception>
    public static double Props1SI(FluidModel fluid, string output)
    {
        ArgumentNullException.ThrowIfNull(fluid);
        ArgumentNullException.ThrowIfNull(output);
        if (FuelGasOutputs.Find(output) is { IsConstantOfFluid: true } heatingValue)
        {
            return heatingValue.ReadFrom(fluid);
        }

        PropertyDescription constant = PropertyCatalogue.Describe(output);
        return constant.IsConstant
            ? fluid.Constant(constant.Property)
            : throw new UnsupportedInputException(
                $"'{output}' depends on the state. Use {nameof(PropsSI)} with two known properties instead.");
    }

    // ---- Information. ----

    /// <summary>
    /// Every name a property can have, including short forms such as "D" and upper-case forms, in ordinal order.
    /// </summary>
    public static IReadOnlyList<string> PropertyNames => PropertyCatalogue.AllNames;

    /// <summary>Returns the units, the meaning and the other names of a property.</summary>
    /// <param name="name">Any name of the property, for example "D".</param>
    /// <exception cref="UnknownPropertyException">There is no property with this name.</exception>
    public static PropertyDescription DescribeProperty(string name) => PropertyCatalogue.Describe(name);

    /// <summary>Returns names and identifiers of a fluid, such as its CAS number.</summary>
    /// <param name="fluid">The fluid, for example "Water". For a mixture, the first component is described.</param>
    /// <exception cref="FluidPropertyException">The fluid is unknown or has no description.</exception>
    public static FluidDescription DescribeFluid(string fluid) =>
        s_models.GetEvenWithTables(fluid).Description;

    /// <summary>Returns whether there is a model for a fluid string, so that <see cref="LoadModel"/> accepts it.</summary>
    /// <remarks>
    /// The functions that calculate properties in one line accept it too, unless it asks for tables such as
    /// "BICUBIC&amp;HEOS::Water".
    /// </remarks>
    /// <param name="fluid">The fluid string, for example "Water".</param>
    public static bool IsValidFluid(string fluid) => TryCalculate(() => s_models.GetEvenWithTables(fluid), out _);

    /// <summary>Returns the model behind a fluid string, to be reused as often as needed.</summary>
    /// <remarks>
    /// This is the way to use tabular backends such as "BICUBIC&amp;HEOS::Water", which take long to prepare.
    /// Models never change, so a repeated call may return the same one.
    /// </remarks>
    /// <param name="fluid">The fluid, for example "Water".</param>
    /// <exception cref="FluidPropertyException">There is no such fluid, model or option; the message says why.</exception>
    public static FluidModel LoadModel(string fluid) => s_models.GetEvenWithTables(fluid);

    /// <summary>
    /// Runs a calculation and returns false when it reports that something cannot be calculated. Any other exception
    /// is a programming error and passes through.
    /// </summary>
    private static bool TryCalculate<T>(Func<T> calculate, out T? result)
    {
        try
        {
            result = calculate();
            return true;
        }
        catch (FluidPropertyException)
        {
            result = default;
            return false;
        }
    }
}
