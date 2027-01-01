using ReferenceComparison;
using ReferenceComparison.Libraries;
using ReferenceComparison.Reporting;

// Compares CoolPropSharp with the original CoolProp 8.1.0. "--help" explains the options and the exit codes.

// The original needs far more than the usual megabyte of stack when it calculates tables.
const int StackSize = 256 << 20;

try
{
    LibraryWithOriginalNumbers.Load();
}
catch (InvalidDataException error)
{
    Console.Error.WriteLine(error.Message);
    return ExitCode.WrongData;
}

int exitCode = ExitCode.Success;
var thread = new Thread(() => exitCode = Run(args), StackSize);
thread.Start();
thread.Join();
return exitCode;

static int Run(string[] args)
{
    Options options;
    Comparison comparison;
    try
    {
        options = Options.Parse(args);
        if (options.ShowHelp)
        {
            Console.WriteLine(Options.Help);
            return ExitCode.Success;
        }

        comparison = new Comparison(options);
    }
    catch (ArgumentException error)
    {
        Console.Error.WriteLine($"{error.Message} Try --help.");
        return ExitCode.WrongUsage;
    }

    if (options.SelfTest)
    {
        return SelfTest.Run(Console.Out) ? ExitCode.Success : ExitCode.DifferencesFound;
    }

    Tally tally = comparison.Run();

    Summary.Write(Console.Out, options, comparison, tally);
    if (options.ReportFile is { } file)
    {
        DetailReport.Write(file, options, comparison, tally);
        Console.WriteLine($"All worst cases with their inputs: {Path.GetFullPath(file)}");
    }

    return ExitCode.For(tally, comparison, options);
}
