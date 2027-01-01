using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// The tables BICUBIC, TTSE and SVDSBTL. The states are chosen with the equations behind the tables, and each is asked for with
/// every pair of properties that tables can be searched for.
/// </summary>
/// <remarks>
/// Most fluids have small tables, which show the same errors as large ones and take less than a second. A few have those of
/// the usual size too.
/// </remarks>
internal static class TablesSuite
{
    public const string Name = "tables";

    /// <summary>
    /// Grids are useless for helium: they reach to 3000 K, and at the usual size, liquid and saturation curve lie between the
    /// first two columns.
    /// </summary>
    private const string Helium = "Helium";

    private const string SmallSurfaces =
        """?{"grid":{"NT":60,"NR":120,"rank":14},"critical_patch":{"mode":"fixed"}}""";

    /// <summary>Twice as many points in both directions, to see whether an error is only that of a small table.</summary>
    public const string FinerSurface =
        """?{"grid":{"NT":120,"NR":240,"rank":20},"critical_patch":{"mode":"fixed"}}""";

    /// <summary>These have tables of the usual size: a fluid with an anomaly of its density, a blend, and two ordinary fluids.</summary>
    private static readonly string[] s_withUsualGrid = [FluidCatalog.Water, "R410A", "Methane", "n-Propane"];

    private static readonly (string First, string Second)[] s_pairsOfGrid =
    [
        ("Hmolar", "P"), ("Dmolar", "P"), ("P", "Smolar"), ("P", "Umolar"), ("Dmolar", "T"), ("Smolar", "T"),
        ("Hmass", "P"), ("Dmass", "T"),
    ];

    private static readonly (string First, string Second)[] s_pairsOfSurfaces =
        [("Hmass", "P"), ("P", "Smass"), ("Dmass", "T"), ("Hmolar", "P")];

    private static readonly string[] s_common =
        ["T", "P", "Dmolar", "Hmolar", "Smolar", "Umolar", "Dmass", "Hmass", "Smass", "Umass", "viscosity", "conductivity"];

    private static readonly string[] s_outputsOfGrid =
    [
        .. s_common, "Q", "Phase", "Cpmolar", "Cvmolar", "Cpmass", "Cvmass", "Cp0molar", "speed_of_sound", "Prandtl",
        "isothermal_compressibility", "isobaric_expansion_coefficient", "isentropic_expansion_coefficient",
        "surface_tension", "d(Dmolar)/d(Hmolar)|P", "d(Dmolar)/d(P)|Hmolar", "d(Hmolar)/d(P)|sigma",
        "d(Dmolar)/d(T)|sigma",
    ];

    private static readonly string[] s_outputsOfSurfaces = [.. s_common, "Q", "speed_of_sound", "Cpmass", "Prandtl"];

    private static readonly string[] s_constants = ["T_critical", "p_critical", "T_min", "T_max", "P_max", "molar_mass"];

    public static IEnumerable<Case> Cases(SuiteContext context) =>
        TablesOf(context).SelectMany(table => CasesOf(table, context));

    private static IEnumerable<TableFluid> TablesOf(SuiteContext context)
    {
        string fluid = context.Fluid.Name;
        yield return new TableFluid(TableFluid.Surfaces, "HEOS", fluid, SmallSurfaces);
        if (fluid != Helium)
        {
            yield return new TableFluid(TableFluid.Bicubic, "HEOS", fluid, SmallGrid(fluid, context));
            yield return new TableFluid(TableFluid.TaylorSeries, "HEOS", fluid, SmallGrid(fluid, context));
        }
        if (s_withUsualGrid.Contains(fluid))
        {
            yield return new TableFluid(TableFluid.Bicubic, "HEOS", fluid);
            yield return new TableFluid(TableFluid.TaylorSeries, "HEOS", fluid);
        }

        if (fluid == FluidCatalog.Water)
        {
            yield return new TableFluid(TableFluid.Surfaces, "IF97", fluid, SmallSurfaces);
        }

        if (CubicSuite.Covers(fluid) && fluid != Helium && !IsTooCoarse($"SRK::{fluid}", context))
        {
            yield return new TableFluid(TableFluid.Bicubic, "SRK", fluid, SmallGrid($"SRK::{fluid}", context));
            yield return new TableFluid(TableFluid.TaylorSeries, "PR", fluid, SmallGrid($"PR::{fluid}", context));
        }
    }

    /// <summary>
    /// Whether the steps of the enthalpy would be larger than the heat of vaporisation. The heat capacity of some cubic fluids
    /// becomes enormous at 15 times the critical temperature. All answers of the original from enthalpy and pressure are then
    /// wrong, and we refuse.
    /// </summary>
    private static bool IsTooCoarse(string equations, SuiteContext context)
    {
        const double LargestStep = 15;
        const int Columns = 375; // What SmallGrid returns for all cubic fluids.
        const double NearlyZeroDensity = 1e-10;
        double Constant(string name) => ValueOf(name, Inputs.None);
        double ValueOf(string output, Inputs inputs) =>
            context.Original.Ask(new Question(equations, output, inputs)).ValueOrNull ?? double.NaN;
        double highest = ValueOf("Hmolar", new Inputs("T", 1.499 * Constant("T_max"), "Dmolar", NearlyZeroDensity));
        return highest / Columns > LargestStep * Constant("gas_constant") * Constant("T_critical");
    }

    /// <summary>
    /// Tables extend to 1.5 times the highest temperature of the equation. Where this is many times the critical temperature,
    /// more columns are needed, or the whole liquid would lie between two of them.
    /// </summary>
    private static string SmallGrid(string equations, SuiteContext context)
    {
        const int ColumnsPerCriticalTemperature = 25;
        const int FewestColumns = 100;
        const int MostColumns = 400;
        double Constant(string name) =>
            context.Original.Ask(new Question(equations, name, Inputs.None)).ValueOrNull ?? double.NaN;
        double columns = ColumnsPerCriticalTemperature * 1.5 * Constant("T_max") / Constant("T_critical");
        int count = double.IsNaN(columns) ? FewestColumns : (int)Math.Clamp(columns, FewestColumns, MostColumns);
        return """?{"grid":{"Nx":COUNT,"Ny":80}}""".Replace("COUNT", $"{count}", StringComparison.Ordinal);
    }

    private static IEnumerable<Case> CasesOf(TableFluid table, SuiteContext context)
    {
        Case CaseOf(string region, string output, Inputs inputs) =>
            new($"{table.Method} {region}", new Question(table.ToString(), output, inputs));

        // The states of ordinary water also serve for IF97, which refuses those beyond its range.
        SuiteContext source = table.Source is "SRK" or "PR"
            ? context with { Fluid = CubicSuite.LoadForSampling(table.WithoutTables, context.Original) }
            : context;
        StateSampler sampler = source.SamplerFor($"tables {table}");
        IEnumerable<SampleState> states =
            sampler.SinglePhase(context.Rounds).Concat(sampler.Saturated(context.Rounds));
        if (table.IsGrid)
        {
            // A sampler of its own leaves the other states as they were.
            states = states.Concat(source.SamplerFor($"tables below Tc {table}").BesideEndOfCurve(context.Rounds));
        }

        return s_constants.Select(name => CaseOf("constant", name, Inputs.None)).Concat(
            from state in states
            from inputs in InputsFor(state, table, source)
            from output in table.IsGrid ? s_outputsOfGrid : s_outputsOfSurfaces
            where !IsGiven(output, inputs)
            select CaseOf(state.Region, output, inputs));
    }

    /// <summary>The same state, given in all ways that tables can be searched for.</summary>
    private static IEnumerable<Inputs> InputsFor(SampleState state, TableFluid table, SuiteContext context)
    {
        if (state.Inputs.HasQuality)
        {
            yield return state.Inputs;
        }
        else if (context.Ask("P", state.Inputs) is { } pressure)
        {
            yield return new Inputs("P", pressure, "T", state.Inputs.ValueOf("T"));
        }

        foreach ((string first, string second) in table.IsGrid ? s_pairsOfGrid : s_pairsOfSurfaces)
        {
            if (context.Ask(first, state.Inputs) is { } value1 && context.Ask(second, state.Inputs) is { } value2)
            {
                yield return new Inputs(first, value1, second, value2);
            }
        }
    }

    /// <summary>Whether an output only repeats an input, perhaps in another unit. This needs no table.</summary>
    private static bool IsGiven(string output, Inputs inputs) => inputs.Has(output)
        || (output[0] is 'D' or 'H' or 'S' or 'U'
            && (inputs.Has($"{output[0]}molar") || inputs.Has($"{output[0]}mass")));
}
