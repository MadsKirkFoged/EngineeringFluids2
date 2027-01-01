using System.Globalization;
using ReferenceComparison.Judging;
using ReferenceComparison.Libraries;
using ReferenceComparison.Reporting;
using ReferenceComparison.Sampling;
using ReferenceComparison.Suites;

namespace ReferenceComparison;

/// <summary>What the user asked for on the command line.</summary>
internal sealed record Options
{
    private const int QuickRounds = 1;
    private const int StandardRounds = 3;
    private const int ThoroughRounds = 20;

    public static string Help =>
        $"""
        Compares CoolPropSharp with the original CoolProp 8.1.0 on the same inputs.

        Usage: ReferenceComparison [options]

          --suite a,b      Suites to run (default: all of them)
        {SuiteList}
          --fluid a,b      Only these fluids. An asterisk stands for any text, as in "R1*" or "INCOMP::M*". The special
                           models of water are compared with the fluid "Water", and humid air is called
                           "{FluidCatalog.HumidAir}". The names of PC-SAFT start with "PCSAFT::". A mixture belongs to its first
                           fluid. Each suite covers only the kind of fluid that it is made for.
          --shard i/n      Only part i of n. Start n processes with i = 1 to n to cover all fluids.
          --effort e       Samples per region: quick {QuickRounds}, standard {StandardRounds} (default),
                           thorough {ThoroughRounds}
          --seed text      Chooses other states. Nothing counts as finished before several seeds have passed,
                           because one sample only shows the errors that it happens to meet.
          --time-limit s   Stop asking after s seconds. The rest is counted as skipped.
          --report file    Write the worst case of every fluid and output, with its exact inputs, to a text file
          --ours name      What is compared with the original:
                             sharp      CoolPropSharp (default)
                             original   the original itself; there must be no difference
                             nudged     the original with inputs changed in the last digit: shows its rounding noise
                             refined    the original with a more exact solver
                             disturbed  the original, or our own tables, with errors added on purpose; nearly all must be found
          --self-test      Prove with the last four that the comparison finds errors and invents none
          --help           This text

        Columns of the result; those in capital letters are failures:
        {ColumnList}

        Exit code: 0 no unexplained difference, 1 differences or too many unchecked values, 2 wrong usage,
                   3 run cut short or nothing compared, 4 unexpected numbers in the data of CoolPropSharp.
        """;

    private static string SuiteList => string.Join(
        Environment.NewLine, Suite.All.Select(suite => $"                     {suite.Name,-20} {suite.Description}"));

    private static string ColumnList => string.Join(
        Environment.NewLine, Enum.GetValues<Verdict>().Select(verdict =>
            $"  {Wording.ShortFor(verdict),-16} {Wording.Of(verdict)}"));

    public bool ShowHelp { get; private init; }

    public bool SelfTest { get; private init; }

    public Suite[] Suites { get; init; } = Suite.All;

    /// <summary>Patterns of fluid names; empty means all fluids.</summary>
    public string[] Fluids { get; init; } = [];

    /// <summary>Which part of the fluids to take, counted from 1.</summary>
    public int Shard { get; init; } = 1;

    public int ShardCount { get; init; } = 1;

    /// <summary>How often each region of the phase diagram is sampled.</summary>
    public int Rounds { get; init; } = StandardRounds;

    /// <summary>Any text. The same seed always leads to the same states.</summary>
    public string Seed { get; init; } = "";

    public TimeSpan TimeLimit { get; init; } = TimeSpan.MaxValue;

    public string? ReportFile { get; private init; }

    public string OursName { get; init; } = "sharp";

    /// <exception cref="ArgumentException">An option is unknown or has an impossible value.</exception>
    public static Options Parse(string[] arguments)
    {
        var options = new Options();
        var remaining = new Queue<string>(arguments);
        while (remaining.TryDequeue(out string? name))
        {
            string Value() => remaining.TryDequeue(out string? value)
                ? value
                : throw new ArgumentException($"{name} needs a value.");

            options = name switch
            {
                "--help" or "-h" => options with { ShowHelp = true },
                "--self-test" => options with { SelfTest = true },
                "--suite" => options with { Suites = [.. SplitList(Value()).Select(ParseSuite)] },
                "--fluid" => options with { Fluids = SplitList(Value()) },
                "--shard" => options.WithShard(Value()),
                "--effort" => options with { Rounds = ParseEffort(Value()) },
                "--seed" => options with { Seed = Value() },
                "--time-limit" => options with { TimeLimit = TimeSpan.FromSeconds(ParsePositive(Value())) },
                "--report" => options with { ReportFile = Value() },
                "--ours" => options with { OursName = ParseOurs(Value()) },
                _ => throw new ArgumentException($"Unknown option '{name}'."),
            };
        }

        return options;
    }

    /// <summary>Creates the library that stands on our side of the comparison.</summary>
    public ILibrary CreateOurs() => OursName switch
    {
        "sharp" => new SharpLibrary(),
        "original" => new OriginalLibrary(),
        "nudged" => new NudgedLibrary(new OriginalLibrary()),
        "refined" => new RefinedLibrary(new OriginalLibrary()),
        "disturbed" => new DisturbedLibrary(new OriginalLibrary(), new SharpLibrary()),
        _ => throw new InvalidOperationException($"There is no library called '{OursName}'."),
    };

    private Options WithShard(string text)
    {
        string[] parts = text.Split('/');
        return parts.Length == 2
            && int.TryParse(parts[0], out int shard) && int.TryParse(parts[1], out int count)
            && 1 <= shard && shard <= count
                ? this with { Shard = shard, ShardCount = count }
                : throw new ArgumentException($"'{text}' is not a shard. It should look like 2/6.");
    }

    private static string[] SplitList(string text) =>
        text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static Suite ParseSuite(string name) =>
        Suite.All.FirstOrDefault(suite => suite.Name == name)
        ?? throw new ArgumentException($"There is no suite '{name}'.");

    private static string ParseOurs(string name) =>
        name is "sharp" or "original" or "nudged" or "refined" or "disturbed"
            ? name
            : throw new ArgumentException($"There is no library called '{name}'.");

    private static int ParseEffort(string text) => text switch
    {
        "quick" => QuickRounds,
        "standard" => StandardRounds,
        "thorough" => ThoroughRounds,
        _ => throw new ArgumentException($"'{text}' is not an effort. Choose quick, standard or thorough."),
    };

    private static double ParsePositive(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
        && value is > 0 and < 1e9
            ? value
            : throw new ArgumentException($"'{text}' is not a positive number.");
}
