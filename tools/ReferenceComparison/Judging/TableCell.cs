using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// The four points of a grid around a state. They are calculated here once more from the description of the tables in section 4
/// of docs/behaviour/09-cubics-pcsaft-tables.md, independently of both libraries.
/// </summary>
/// <param name="evidence">A question with pressure and temperature or enthalpy.</param>
internal sealed class TableCell(TableEvidence evidence)
{
    private const int UsualCount = 200;
    private const double TemperatureFactor = 1.499;
    private const double NearlyCritical = 0.9999;

    /// <summary>
    /// Whether the points do not all have the same phase, or some of them have none at all. A formula that joins the values at
    /// such points means nothing, so another cell has to be used.
    /// </summary>
    public bool IsMixed()
    {
        bool byTemperature = evidence.Inputs.Has("T");
        double pressure = evidence.Inputs.ValueOf("P");
        (Inputs[] corners, double lowest, double step, double column, double row) = Corners();
        HashSet<Side> sides = [.. corners.Select(SideOf)];
        HashSet<bool> isDense =
            [.. corners.Select(corner => evidence.At(corner).Right("Dmolar") > Constant("rhomolar_critical"))];
        bool isAcrossCriticalPressure = sides.Contains(Side.Supercritical) && sides.Count > 1;
        return sides.Contains(Side.None)
            || (sides.Contains(Side.Liquid) && sides.Contains(Side.Gas))
            || (byTemperature && isAcrossCriticalPressure && isDense.Count > 1)
            || (byTemperature && BoilsBetween(lowest + step * Math.Floor(column), step, pressure))
            || (byTemperature && IsLeftForNoReason(lowest + step * Math.Round(column), step, pressure))
            || (byTemperature && IsLastPointAvoided(column, row, pressure));
    }

    /// <summary>The four points.</summary>
    public Inputs[] Points => Corners().Points;

    /// <summary>The distance of two columns of a table of temperature, relative to the critical temperature.</summary>
    public double RelativeStepOfTemperature =>
        (HighestTemperature - LowestTemperature) / (Size().Columns - 1) / Constant("T_critical");

    /// <summary>
    /// Returns the inputs for a place beside the state, in the same row or in the same column.
    /// </summary>
    /// <param name="isInSameRow">Whether the pressure stays the same, and not the temperature or enthalpy.</param>
    /// <param name="steps">The distance in steps of the grid.</param>
    public Inputs Beside(bool isInSameRow, double steps)
    {
        (Inputs[] points, _, double width, _, _) = Corners();
        double height = Math.Log(points[1].ValueOf("P") / points[0].ValueOf("P"));
        return isInSameRow
            ? evidence.Inputs with { Value1 = evidence.Inputs.Value1 + steps * width }
            : evidence.Inputs with { Value2 = evidence.Inputs.ValueOf("P") * Math.Exp(steps * height) };
    }

    /// <summary>
    /// The errors that the original makes when it calculates the points of a table of enthalpy: it does not solve all of them
    /// exactly. The exact enthalpy follows from temperature and density without a search. Both are 0 if our points are not
    /// clearly better.
    /// </summary>
    /// <returns>
    /// The largest error of the enthalpy, relative to R·Tc, and of the density, relative to it.
    /// </returns>
    public (double OfEnthalpy, double OfDensity) ErrorOfPoints()
    {
        const double ClearlySmaller = 0.1;
        if (evidence.Inputs.Has("T"))
        {
            return (0, 0);
        }

        double ofEnthalpy = 0;
        double ofDensity = 0;
        foreach (Inputs corner in Corners().Points)
        {
            double error = ErrorOfEnthalpy(corner, evidence.OriginalLibrary);
            if (ErrorOfEnthalpy(corner, evidence.OurLibrary) <= ClearlySmaller * error)
            {
                double difference = evidence.Difference(
                    "Dmolar", Ask(evidence.OurLibrary, "Dmolar", corner), Ask(evidence.OriginalLibrary, "Dmolar", corner));
                (ofEnthalpy, ofDensity) = (Math.Max(ofEnthalpy, error), Math.Max(ofDensity, difference));
            }
        }

        return (ofEnthalpy, ofDensity);
    }

    /// <summary>How far the state that a library finds is from the wanted enthalpy, relative to R·Tc.</summary>
    private double ErrorOfEnthalpy(Inputs corner, ILibrary library)
    {
        var found = new Inputs("T", Ask(library, "T", corner), "Dmolar", Ask(library, "Dmolar", corner));
        return Math.Abs(At("Hmolar", found) - corner.ValueOf("Hmolar"))
            / (Constant("gas_constant") * Constant("T_critical"));
    }

    private double Ask(ILibrary library, string output, Inputs inputs) =>
        library.Ask(new Question(evidence.Table.WithoutTables, output, inputs)).ValueOrNull ?? double.NaN;

    /// <summary>Returns the four points, and where the state is between the columns and rows.</summary>
    private (Inputs[] Points, double Lowest, double Step, double Column, double Row) Corners()
    {
        bool byTemperature = evidence.Inputs.Has("T");
        double x = byTemperature ? evidence.Inputs.ValueOf("T") : Enthalpy();
        (int columns, int rows) = Size();
        (double lowest, double highest) = byTemperature ? (LowestTemperature, HighestTemperature) : EnthalpyRange();
        double lowestPressure = At("P", new Inputs("T", LowestTemperature, "Q", 0));
        double ratio = Constant("P_max") / lowestPressure;

        double step = (highest - lowest) / (columns - 1);
        double column = (x - lowest) / step;
        double row = Math.Log(evidence.Inputs.ValueOf("P") / lowestPressure) / Math.Log(ratio) * (rows - 1);
        Inputs[] points =
        [
            .. from i in new[] { Math.Floor(column), Math.Floor(column) + 1 }
               from j in new[] { Math.Floor(row), Math.Floor(row) + 1 }
               select new Inputs(
                   byTemperature ? "T" : "Hmolar", lowest + step * i,
                   "P", lowestPressure * Math.Pow(ratio, j / (rows - 1))),
        ];
        return (points, lowest, step, column, row);
    }

    /// <summary>Close to the critical point the curve can pass through a cell and miss all its points.</summary>
    private bool BoilsBetween(double left, double width, double pressure) =>
        evidence.At(new Inputs("P", Math.Min(pressure, NearlyCritical * Constant("p_critical")), "Q", 0)).Right("T")
            is { } boiling
        && boiling >= left && boiling <= left + width;

    /// <summary>
    /// If the fluid boils between the point next to a state and the following one, the original moves on by one point. For a cell
    /// that is meant to help, but a Taylor series needs only the first point and gets less exact.
    /// </summary>
    private bool IsLeftForNoReason(double nearest, double step, double pressure) =>
        evidence.Table.Method == TableFluid.TaylorSeries && BoilsBetween(nearest, step, pressure);

    /// <summary>
    /// Below the critical pressure the original never uses the last row and column for a Taylor series, although it has them. The
    /// highest pressure of R161 is so low.
    /// </summary>
    private bool IsLastPointAvoided(double column, double row, double pressure)
    {
        (int columns, int rows) = Size();
        return evidence.Table.Method == TableFluid.TaylorSeries
            && pressure < Constant("p_critical")
            && (Math.Round(row) == rows - 1 || Math.Round(column) == columns - 1);
    }

    private enum Side
    {
        /// <summary>There is no state with a single phase.</summary>
        None,
        Liquid,
        Gas,

        /// <summary>Above the critical pressure, where a liquid turns into a gas without a jump.</summary>
        Supercritical,
    }

    private double LowestTemperature => Math.Max(
        evidence.At(Inputs.None).Right("T_triple") ?? 0, evidence.At(Inputs.None).Right("T_min") ?? 0);

    private double HighestTemperature => TemperatureFactor * Constant("T_max");

    private Side SideOf(Inputs corner)
    {
        TableEvidence at = evidence.At(corner);
        if (at.Right("Dmolar") is not { } density || at.Right("Q") is >= 0 and <= 1)
        {
            return Side.None;
        }

        return corner.ValueOf("P") >= Constant("p_critical") ? Side.Supercritical
            : density > Constant("rhomolar_critical") ? Side.Liquid
            : Side.Gas;
    }

    private double Enthalpy() => evidence.Inputs.Has("Hmolar")
        ? evidence.Inputs.ValueOf("Hmolar")
        : evidence.Inputs.ValueOf("Hmass") * Constant("molar_mass");

    private (double Lowest, double Highest) EnthalpyRange()
    {
        const double NearlyZeroDensity = 1e-10;
        double thin = At("Hmolar", new Inputs("T", HighestTemperature, "Dmolar", NearlyZeroDensity));
        double dense = At("Hmolar", new Inputs("T", HighestTemperature, "P", Constant("P_max")));
        return (At("Hmolar", new Inputs("T", LowestTemperature, "Q", 0)), Math.Max(thin, dense));
    }

    /// <summary>The number of columns and rows that the options of the table name.</summary>
    public (int Columns, int Rows) Size()
    {
        string[] parts = evidence.Table.Options.Split('"', ':', ',', '}');
        int NumberAfter(string name) =>
            Array.IndexOf(parts, name) is >= 0 and var index ? int.Parse(parts[index + 2]) : UsualCount;
        return (NumberAfter("Nx"), NumberAfter("Ny"));
    }

    private double Constant(string name) => evidence.At(Inputs.None).Right(name) ?? double.NaN;

    private double At(string output, Inputs inputs) => evidence.At(inputs).Right(output) ?? double.NaN;
}
