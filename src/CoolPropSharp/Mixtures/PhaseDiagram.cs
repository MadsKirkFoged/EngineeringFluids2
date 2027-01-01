namespace CoolPropSharp;

/// <summary>
/// The bubble curve and the dew curve of a mixture of two components over all compositions, at one pressure or at one temperature.
/// Drawn over the mole fraction, they are the well-known T-x and p-x diagrams.
/// </summary>
/// <remarks>
/// <para>
/// Each point holds a boiling liquid and the vapour above it, so one list of points gives both curves:
/// <code>
/// PhaseDiagram diagram = mixture.CalculatePhaseDiagram(Property.Pressure, 101_325);
/// foreach (PhaseDiagramPoint point in diagram.Curves.SelectMany(curve => curve.Points))
/// {
///     Draw(point.Liquid[0], point.Temperature);   // bubble curve
///     Draw(point.Vapour[0], point.Temperature);   // dew curve
/// }
/// </code>
/// </para>
/// <para>
/// Every point is an exact equilibrium that has passed the same checks as a state with a vapour quality, also that no third phase is
/// more stable. Only critical points are extrapolated, from the last two points before them. Where a check fails, the curve ends, and
/// <see cref="PhaseDiagramCurve.Start"/> and <see cref="PhaseDiagramCurve.End"/> say why. Such a gap is not filled. A region with two phases that is connected with neither of the pure components is only looked for
/// if there is nothing else, or a gap. In particular, two liquids that separate below the bubble curve without touching it are missing. If
/// three phases meet, the two liquids are a curve of the diagram like the others, and the lighter liquid takes the place of the vapour.
/// </para>
/// </remarks>
public sealed class PhaseDiagram
{
    /// <param name="fixedProperty">Temperature or pressure.</param>
    /// <param name="fixedValue">Its value in K or Pa.</param>
    /// <param name="curves">At least one curve.</param>
    internal PhaseDiagram(Property fixedProperty, double fixedValue, IReadOnlyList<PhaseDiagramCurve> curves)
    {
        FixedProperty = fixedProperty;
        FixedValue = fixedValue;
        Curves = curves;
    }

    /// <summary>The property that is the same in the whole diagram: temperature or pressure.</summary>
    public Property FixedProperty { get; }

    /// <summary>Its value in K or Pa.</summary>
    public double FixedValue { get; }

    /// <summary>
    /// The connected parts of the diagram. Usually there is one. There are two if both components boil but some of their mixtures do not,
    /// or if there is a range with three phases or a gap.
    /// </summary>
    public IReadOnlyList<PhaseDiagramCurve> Curves { get; }

    /// <summary>
    /// Whether every curve ends at a pure component or at a critical point. Otherwise a part of the diagram is missing. This says nothing
    /// about regions that no curve is connected with, for example those of two liquids.
    /// </summary>
    public bool IsComplete => Curves.All(curve => curve.IsComplete);

    /// <summary>The points at which liquid and vapour have the same composition. They are also among the other points.</summary>
    public IReadOnlyList<PhaseDiagramPoint> Azeotropes => [.. Curves.SelectMany(curve => curve.Azeotropes)];

    /// <summary>The points at which liquid and vapour become identical. They are also among the other points.</summary>
    public IReadOnlyList<PhaseDiagramPoint> CriticalPoints =>
    [
        .. Curves.Where(curve => curve.Start == PhaseDiagramEnd.CriticalPoint).Select(curve => curve.Points[0]),
        .. Curves.Where(curve => curve.End == PhaseDiagramEnd.CriticalPoint).Select(curve => curve.Points[^1]),
    ];

    /// <summary>
    /// Calculates all points with a given temperature in a diagram of one pressure, or with a given pressure in a diagram of one
    /// temperature. They are exact and not interpolated, and they pass the same checks as the others.
    /// </summary>
    /// <param name="property">Temperature in K or pressure in Pa: the one that is not fixed.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The points in the order of the curves. The list is empty if no curve reaches the value.</returns>
    /// <exception cref="ArgumentException">The property is another one.</exception>
    /// <exception cref="SolutionNotFoundException">
    /// A point is too close to the end of a curve to be calculated, or it does not pass the checks.
    /// </exception>
    public IReadOnlyList<PhaseDiagramPoint> FindPoints(Property property, double value) =>
        property is Property.Temperature or Property.Pressure && property != FixedProperty
            ? Find(property == Property.Temperature ? PhaseDiagramAxis.Temperature : PhaseDiagramAxis.Pressure, value)
            : throw new ArgumentException(
                $"This diagram has one {FixedProperty}. It can be searched for the other one of temperature and pressure, not for "
                + $"{property}.");

    /// <summary>
    /// Calculates all points at which the liquid has a given composition: where a liquid begins to boil, or to form a second liquid. There
    /// can be several.
    /// </summary>
    /// <param name="firstFraction">Mole fraction of the first component of the mixture in the liquid.</param>
    /// <inheritdoc cref="FindPoints" path="/returns"/>
    /// <inheritdoc cref="FindPoints" path="/exception[@cref='SolutionNotFoundException']"/>
    public IReadOnlyList<PhaseDiagramPoint> FindBubblePoints(double firstFraction) =>
        Find(PhaseDiagramAxis.LiquidFraction, firstFraction);

    /// <summary>
    /// Calculates all points at which the vapour has a given composition: where a vapour begins to condense. There can be several.
    /// </summary>
    /// <param name="firstFraction">Mole fraction of the first component of the mixture in the vapour.</param>
    /// <inheritdoc cref="FindPoints" path="/returns"/>
    /// <inheritdoc cref="FindPoints" path="/exception[@cref='SolutionNotFoundException']"/>
    public IReadOnlyList<PhaseDiagramPoint> FindDewPoints(double firstFraction) =>
        Find(PhaseDiagramAxis.VapourFraction, firstFraction);

    private List<PhaseDiagramPoint> Find(PhaseDiagramAxis axis, double value) =>
        [.. Curves.SelectMany(curve => curve.Find(axis, value))];
}

/// <summary>A connected part of a <see cref="PhaseDiagram"/>.</summary>
public sealed class PhaseDiagramCurve
{
    private readonly Refinement _refine;

    /// <param name="points">At least one point.</param>
    /// <param name="start">Why the curve begins at the first one.</param>
    /// <param name="end">Why it ends at the last one.</param>
    /// <param name="refine">Calculates points between those of the list.</param>
    internal PhaseDiagramCurve(
        IReadOnlyList<PhaseDiagramPoint> points, PhaseDiagramEnd start, PhaseDiagramEnd end, Refinement refine)
    {
        Points = points;
        Start = start;
        End = end;
        _refine = refine;
    }

    /// <summary>Calculates the point between two neighbours of the list that has a given value on an axis.</summary>
    /// <param name="index">The number of the first neighbour.</param>
    /// <param name="axis">What is given.</param>
    /// <param name="value">Its value. It lies between those of the two neighbours.</param>
    internal delegate PhaseDiagramPoint Refinement(int index, PhaseDiagramAxis axis, double value);

    /// <summary>
    /// The points in the order of the curve. The fraction of the first component rises on the whole, but not always: just below a
    /// critical point, one of both phases can turn back.
    /// </summary>
    public IReadOnlyList<PhaseDiagramPoint> Points { get; }

    /// <summary>Why the curve begins at the first point.</summary>
    public PhaseDiagramEnd Start { get; }

    /// <summary>Why the curve ends at the last point.</summary>
    public PhaseDiagramEnd End { get; }

    /// <summary>Whether the curve leads from a pure component or a critical point to another one.</summary>
    internal bool IsComplete => IsNatural(Start) && IsNatural(End);

    /// <summary>Whether a composition lies within the range of the liquids and vapours of this curve.</summary>
    /// <param name="firstFraction">Mole fraction of the first component.</param>
    internal bool Covers(double firstFraction) =>
        Points.Min(point => Math.Min(point.Liquid[0], point.Vapour[0])) <= firstFraction
        && Points.Max(point => Math.Max(point.Liquid[0], point.Vapour[0])) >= firstFraction;

    private static bool IsNatural(PhaseDiagramEnd end) => end is PhaseDiagramEnd.PureComponent or PhaseDiagramEnd.CriticalPoint;

    /// <summary>The points at which liquid and vapour have the same composition but different densities.</summary>
    internal IEnumerable<PhaseDiagramPoint> Azeotropes => Points.Where(point => point.IsAzeotrope);

    /// <summary>All points of the curve with a given value on an axis.</summary>
    internal IEnumerable<PhaseDiagramPoint> Find(PhaseDiagramAxis axis, double value)
    {
        for (int i = 0; i < Points.Count; i++)
        {
            double here = Points[i].On(axis);
            if (here == value)
            {
                yield return Points[i];
            }
            else if (i + 1 < Points.Count && (here - value) * (Points[i + 1].On(axis) - value) < 0)
            {
                yield return _refine(i, axis, value);
            }
        }
    }
}

/// <summary>A boiling liquid and the vapour above it.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="Liquid">Composition of the liquid.</param>
/// <param name="Vapour">Composition of the vapour. At high pressure this can be a second liquid.</param>
/// <param name="LiquidMolarDensity">Density of the liquid in mol/m³.</param>
/// <param name="VapourMolarDensity">Density of the vapour in mol/m³.</param>
/// <param name="IsAzeotrope">
/// Whether liquid and vapour have the same composition although they are not identical. Such a mixture boils like a pure fluid.
/// </param>
public sealed record PhaseDiagramPoint(
    double Temperature,
    double Pressure,
    Composition Liquid,
    Composition Vapour,
    double LiquidMolarDensity,
    double VapourMolarDensity,
    bool IsAzeotrope = false)
{
    internal double On(PhaseDiagramAxis axis) => axis switch
    {
        PhaseDiagramAxis.Temperature => Temperature,
        PhaseDiagramAxis.Pressure => Pressure,
        PhaseDiagramAxis.LiquidFraction => Liquid[0],
        _ => Vapour[0],
    };
}

/// <summary>Why a curve of a <see cref="PhaseDiagram"/> ends.</summary>
public enum PhaseDiagramEnd
{
    /// <summary>One of the components is pure there, and the point is its boiling point.</summary>
    PureComponent,

    /// <summary>Liquid and vapour become identical. Mixtures with more of the lighter component do not boil at this condition.</summary>
    CriticalPoint,

    /// <summary>
    /// Behind this point, a third phase would be more stable than liquid and vapour. Mostly this is a second liquid, and all three phases
    /// are in equilibrium there.
    /// </summary>
    ThirdPhase,

    /// <summary>
    /// The next point would be above the highest pressure or beyond the lowest or highest temperature of the equations. The curve goes on.
    /// </summary>
    LimitOfEquations,

    /// <summary>The curve goes on, but the search failed, or the next points do not pass the checks.</summary>
    NotCalculated,
}

/// <summary>What can be given to find a point of a <see cref="PhaseDiagram"/>.</summary>
internal enum PhaseDiagramAxis
{
    /// <summary>In K.</summary>
    Temperature,

    /// <summary>In Pa.</summary>
    Pressure,

    /// <summary>Mole fraction of the first component in the liquid.</summary>
    LiquidFraction,

    /// <summary>Mole fraction of the first component in the vapour.</summary>
    VapourFraction,
}
