using FluidFiles;

if (args.Length == 0)
{
    Console.WriteLine(
        """
        Completes data files of fluids from their published coefficients: listed states, missing ancillary equations and
        superancillary equations.

        Usage: dotnet run -c Release --project tools/FluidFiles -- <file.json> ...

        A new file needs INFO, STATES/critical, ANCILLARIES (can be empty) and one entry of EOS with alpha0, alphar, STATES/reducing,
        Ttriple, T_max, p_max, molar_mass and gas_constant. Everything else is calculated, also when the file has it already. An
        ancillary equation or an acentric factor in the file is kept.
        """);
    return 1;
}

foreach (string path in args)
{
    FluidFile.Complete(path);
}

return 0;
