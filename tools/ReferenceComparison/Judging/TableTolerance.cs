namespace ReferenceComparison.Judging;

/// <summary>How far two interpolated values may be apart.</summary>
internal static class TableTolerance
{
    /// <summary>
    /// The values at the points of a grid agree to ten digits, and nothing is iterated. So much is left of them.
    /// </summary>
    private const double Interpolation = 1e-8;

    /// <summary>Derivatives are differences between points that are close to each other, which costs two more digits.</summary>
    private const double Derivative = 1e-6;

    /// <summary>
    /// Everything about a cold liquid is less exact, but the error of the interpolation itself is still much larger. This
    /// fraction of the difference between the tables of the original and the equations is allowed.
    /// </summary>
    private const double ShareOfGridError = 5e-3;

    /// <summary>A larger error of a grid shows that it was not used correctly.</summary>
    private const double LargestGridError = 0.01;

    /// <summary>Where rounding can cost more than this, a judge has to look at the values.</summary>
    public const double LargestRounding = 1e-2;

    /// <summary>
    /// Surfaces are not stored at common points, so each library has errors of its own. If ours is not larger than that of the
    /// original, both together are at most twice that one.
    /// </summary>
    private const double ShareOfSurfaceError = 2;

    /// <summary>Small tables have at least this error nearly everywhere.</summary>
    private const double UsualSurfaceError = 5e-6;

    /// <summary>
    /// The same for viscosity and conductivity. Their equations are not as smooth, so the errors of both libraries are larger and
    /// change their sign everywhere, for R11 for example.
    /// </summary>
    private const double UsualSurfaceErrorOfTransport = 2e-4;

    /// <summary>A larger error of the original is a defect, which needs an explanation.</summary>
    private const double LargestSurfaceError = 1e-3;

    /// <summary>
    /// Next to the critical point the states come from the equations. The small differences between those of the original and
    /// ours are the subject of other suites.
    /// </summary>
    private const double LargestDifferenceOfEquations = 1e-6;

    public static Tolerance For(TableEvidence evidence)
    {
        string output = evidence.Question.Output;
        if (output is "Phase")
        {
            return Tolerance.Exact;
        }

        double naturalSize = NaturalSizeOf(output, evidence);
        if (evidence.Inputs == Inputs.None || evidence.Question.Output == "Q")
        {
            return new Tolerance(Interpolation, naturalSize);
        }

        return new Tolerance(evidence.Table.IsGrid ? OfGrid(evidence) : OfSurface(evidence), naturalSize);
    }

    private static double OfGrid(TableEvidence evidence) => Math.Max(
        IsStored(evidence.Question.Output)
            ? Interpolation
            : Math.Max(Derivative, Math.Min(LargestRounding, RoundingOfPressureDerivative(evidence))),
        ShareOfGridError * Math.Min(LargestGridError, ErrorOfOriginal(evidence)));

    /// <summary>
    /// The density of a cold liquid changes so little between two low pressures of the grid that only the last digits differ.
    /// Returns the possible relative error of a property that depends on this change, or 0 if it does not.
    /// </summary>
    /// <param name="evidence">The question.</param>
    /// <param name="errorOfDensity">The relative error of the densities in the grid.</param>
    public static double RoundingOfPressureDerivative(TableEvidence evidence, double errorOfDensity = 1e-10)
    {
        if (evidence.Question.Output is not ("d(Dmolar)/d(P)|Hmolar" or "isothermal_compressibility"
                or "isentropic_expansion_coefficient" or "speed_of_sound" or "Cvmolar" or "Cvmass")
            || evidence.Right("isothermal_compressibility") is not { } compressibility
            || evidence.Right("P") is not { } pressure)
        {
            return 0;
        }

        return errorOfDensity / Math.Abs(compressibility * pressure);
    }

    /// <summary>The error changes its sign many times along a surface, so it is also looked at beside the state.</summary>
    private static double OfSurface(TableEvidence evidence)
    {
        double[] steps = [-0.01, -0.005, -0.002, 0, 0.002, 0.005, 0.01];
        double error = steps.Max(step => Math.Max(
            ErrorOfOriginal(evidence.Beside(1, step)), ErrorOfOriginal(evidence.Beside(2, step))));
        double equations = evidence.Difference(
            evidence.Question.Output,
            evidence.Right(evidence.Question.Output),
            evidence.OurLibrary.Ask(evidence.Question with { Fluid = evidence.Table.WithoutTables }).ValueOrNull);
        double usual = evidence.Question.Output is "viscosity" or "conductivity" or "Prandtl"
            ? UsualSurfaceErrorOfTransport
            : UsualSurfaceError;
        return Math.Max(usual, ShareOfSurfaceError * Math.Min(LargestSurfaceError, error))
            + (equations <= LargestDifferenceOfEquations ? equations : 0);
    }

    /// <summary>Returns 0 if there is nothing to compare.</summary>
    private static double ErrorOfOriginal(TableEvidence evidence)
    {
        string output = evidence.Question.Output;
        double error = evidence.Difference(output, evidence.Right(output), evidence.Original(output));
        return double.IsNaN(error) ? 0 : error;
    }

    /// <summary>
    /// The size of a quantity whose zero is only a convention. It is 0 for all others.
    /// </summary>
    public static double NaturalSizeOf(string output, TableEvidence evidence)
    {
        double Constant(string name) => evidence.At(Inputs.None).Right(name) ?? 0;
        return output switch
        {
            "Hmolar" or "Umolar" => Constant("gas_constant") * Constant("T_critical"),
            "Hmass" or "Umass" => Constant("gas_constant") * Constant("T_critical") / Constant("molar_mass"),
            "Smolar" => Constant("gas_constant"),
            "Smass" => Constant("gas_constant") / Constant("molar_mass"),
            "Q" => 1,
            _ => 0,
        };
    }

    /// <summary>Whether the tables of a grid contain a property itself. Everything else follows from derivatives.</summary>
    public static bool IsStored(string output) => output is "T" or "P" or "Dmolar" or "Dmass" or "Hmolar" or "Hmass"
        or "Smolar" or "Smass" or "Umolar" or "Umass" or "viscosity" or "conductivity";
}
