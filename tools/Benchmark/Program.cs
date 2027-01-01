using System.Diagnostics;
using System.Globalization;
using CoolPropSharp;
using CoolPropSharp.Benchmark;

// Prints how many microseconds it takes to find a state from each pair of inputs and to read its enthalpy. Reading belongs to
// it, because liquid and vapour of a boiling fluid are not calculated before somebody asks for a property.
// Only an idle computer gives numbers that can be compared.

const Property T = Property.Temperature;
const Property P = Property.Pressure;
const Property D = Property.MassDensity;
const Property H = Property.MassEnthalpy;
const Property S = Property.MassEntropy;
const Property Q = Property.MassQuality;

(Property, Property)[] onePhase = [(P, T), (P, H), (P, S), (T, S), (H, S), (D, T), (D, P), (D, H), (D, S)];
(Property, Property)[] boiling = [(P, Q), (T, Q), (P, H), (P, S), (T, S), (H, S), (D, T), (D, P), (D, H), (D, S)];
(Property, Property)[] boilingBlend = [.. boiling.Where(pair => pair is not (T, Q))];
(Property, Property)[] liquid = [(P, T), (P, H), (P, S), (D, P)];

const string Help = """
    Prints how many microseconds it takes to find a state from two properties and to read its enthalpy.
    Arguments: names of pure fluids or incompressible liquids, for example Water "INCOMP::MEG[0.3]". Without any,
    the usual ones are measured.
    """;
string[] usualNames =
[
    "Ammonia", "CarbonDioxide", "Ethane", "Ethylene", "IsoButane", "n-Butane", "n-Pentane", "n-Propane", "R134a", "Water",
    "INCOMP::MEG[0.3]", "INCOMP::MPG[0.3]", "INCOMP::MPG2[0.3]",
];

if (args.Any(argument => argument is "--help" or "-h" or "-?"))
{
    Console.WriteLine(Help);
    return 0;
}

try
{
    // All sample states are calculated first, so that a wrong name or fraction is noticed before minutes of measuring.
    MeasureAll([.. (args.Length > 0 ? args : usualNames).SelectMany(name => SetsOf(name, Load(name)))]);
    return 0;
}
catch (FluidPropertyException error)
{
    Console.Error.WriteLine($"{error.Message} Try --help.");
    return 1;
}

static FluidModel Load(string name) => Fluid.Load(name) is var fluid and (PureFluidModel or IncompressibleModel)
    ? fluid
    : throw new UnsupportedInputException(
        $"{name} cannot be measured. There are only sample states for pure fluids and incompressible liquids.");

IEnumerable<SampleSet> SetsOf(string name, FluidModel fluid) => fluid is PureFluidModel pure
    ?
    [
        new($"{name}, one phase", pure, onePhase, SampleStates.OnePhase(pure)),
        new($"{name}, dense", pure, onePhase, SampleStates.DenseSupercritical(pure)),

        // Liquid and vapour of a blend that have the same temperature are not in equilibrium, so (T, Q) has no answer.
        new($"{name}, boiling", pure, pure.Description.IsPure ? boiling : boilingBlend, SampleStates.Boiling(pure)),
        new($"{name}, few bubbles", pure, pure.Description.IsPure ? boiling : boilingBlend, SampleStates.FewBubbles(pure)),
    ]
    : [new(name, fluid, liquid, SampleStates.Liquid(fluid))];

void MeasureAll(IReadOnlyList<SampleSet> sets)
{
    // Windows then prefers the fast cores of a processor that also has slow ones.
    Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;

    // The first measurements include the work of the compiler, so they are not shown.
    foreach (SampleSet set in SetsOf("n-Propane", Fluid.LoadPure("n-Propane")))
    {
        Measure(set);
    }

    Console.WriteLine("Microseconds to find one state from two properties and to read its enthalpy.");
    Console.WriteLine("T temperature, P pressure, D density, H enthalpy, S entropy, Q quality");
    foreach (SampleSet set in sets)
    {
        Print(set.Title, Measure(set));
    }
}

static IReadOnlyList<(string Pair, double Time)> Measure(SampleSet set) =>
[
    .. set.Pairs.Select(pair =>
    {
        (Property first, Property second) = pair;
        (double, double)[] inputs = [.. set.States.Select(state => (state[first], state[second]))];
        double time = Stopwatches.MicrosecondsOf(() =>
        {
            double sum = 0;
            foreach ((double firstValue, double secondValue) in inputs)
            {
                sum += set.Fluid.StateAt(first, firstValue, second, secondValue)[H];
            }

            return sum;
        });
        return ($"{SymbolOf(first)}{SymbolOf(second)}", time / inputs.Length);
    }),
];

static void Print(string title, IReadOnlyList<(string Pair, double Time)> results) => Console.WriteLine(
    $"{title,-29}" + string.Concat(results.Select(result =>
        string.Create(CultureInfo.InvariantCulture, $"  {result.Pair} {result.Time,6:F2}"))));

static char SymbolOf(Property property) => property switch
{
    T => 'T',
    P => 'P',
    D => 'D',
    H => 'H',
    S => 'S',
    _ => 'Q',
};

/// <summary>States of a fluid that are measured together, and the pairs of properties from which they are found.</summary>
internal sealed record SampleSet(
    string Title, FluidModel Fluid, (Property, Property)[] Pairs, IReadOnlyList<FluidState> States);
