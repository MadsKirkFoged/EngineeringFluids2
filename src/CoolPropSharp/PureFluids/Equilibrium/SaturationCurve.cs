using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PureFluids.Equilibrium;

/// <summary>Finds liquid and vapour in equilibrium.</summary>
/// <remarks>
/// There are three ways to do this: with accurate fitted functions, by solving the equations for phase equilibrium, and
/// for blends such as air with fitted bubble and dew pressures. The flash calculations do not need to know which one
/// is in use.
/// </remarks>
internal abstract class SaturationCurve(EquationOfState equation, FluidLimits limits)
{
    /// <summary>Number of intervals in which <see cref="FindZeros"/> looks for solutions.</summary>
    private const int SearchIntervals = 200;

    /// <summary>
    /// Largest error of a state that <see cref="Find"/> returns, as a fraction of the typical size of the property.
    /// </summary>
    private const double LargestError = 1e-6;

    /// <summary>
    /// How far, in K, a curve is continued below its lowest temperature, which is only a rounded number.
    /// </summary>
    protected const double AllowedExtrapolation = 0.1;

    protected EquationOfState Equation { get; } = equation;

    protected FluidLimits Limits { get; } = limits;

    /// <summary>
    /// Whether liquid and vapour can be calculated at a temperature in K. Below the triple point this depends on how
    /// far the curve can be continued.
    /// </summary>
    public virtual bool Covers(double temperature) =>
        temperature >= Limits.TripleTemperature - AllowedExtrapolation
        && temperature <= Limits.HighestSaturationTemperature;

    /// <summary>Whether a temperature in K counts as the critical one, at which liquid and vapour are the same.</summary>
    public virtual bool IsCritical(double temperature) => temperature == Limits.CriticalTemperature;

    /// <summary>Returns liquid and vapour in equilibrium at a pressure in Pa.</summary>
    /// <exception cref="OutOfRangeException">There is no equilibrium at this pressure.</exception>
    public abstract SaturatedPhases AtPressure(double pressure);

    /// <summary>
    /// Returns the boiling liquid at a pressure in Pa and the vapour in equilibrium with it. In a pure fluid this is
    /// the same as <see cref="AtPressure"/>.
    /// </summary>
    public virtual SaturatedPhases AtBubblePressure(double pressure) => AtPressure(pressure);

    /// <summary>
    /// Returns saturated liquid and saturated vapour at a temperature in K. In a blend their pressures differ, so they
    /// are not in equilibrium with each other.
    /// </summary>
    /// <exception cref="OutOfRangeException">There is no equilibrium at this temperature.</exception>
    public abstract SaturatedPhases AtTemperature(double temperature);

    /// <summary>
    /// Returns the pressures in Pa of <see cref="AtTemperature"/>, which are equal in a pure fluid. This is faster where the
    /// densities do not have to be calculated for it.
    /// </summary>
    /// <inheritdoc cref="AtTemperature" path="/exception"/>
    public virtual (double Bubble, double Dew) PressuresAt(double temperature)
    {
        SaturatedPhases phases = AtTemperature(temperature);
        return (phases.Liquid.Pressure, phases.Vapour.Pressure);
    }

    /// <summary>
    /// Returns liquid and vapour in equilibrium, given the temperature in K of the liquid. In a pure fluid this is the
    /// same as <see cref="AtTemperature"/>.
    /// </summary>
    public virtual SaturatedPhases AtBubbleTemperature(double temperature) => AtTemperature(temperature);

    /// <summary>Returns liquid and vapour in equilibrium, given the temperature in K of the vapour.</summary>
    public virtual SaturatedPhases AtDewTemperature(double temperature) => AtTemperature(temperature);

    /// <summary>
    /// Finds the boiling state with a given temperature and one more property.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="qualityIn">
    /// Returns the quality that gives the second property its value when the phases are known.
    /// </param>
    /// <returns>The state, or null if a fluid with these properties does not boil. That is only possible for a blend.</returns>
    public virtual FlashResult? TwoPhaseAtTemperature(double temperature, Func<SaturatedPhases, double> qualityIn)
    {
        SaturatedPhases phases = AtTemperature(temperature);
        return FlashResult.TwoPhase(Equation, phases, qualityIn(phases));
    }

    /// <summary>Returns dp/dT in Pa/K of a boiling fluid whose vapour quality stays the same.</summary>
    /// <exception cref="PropertyNotAvailableException">Liquid and vapour are the same.</exception>
    public virtual double PressureSlopeOf(TwoPhaseProperties boiling) => 1 / boiling.SlopeOfTemperature;

    /// <summary>Returns the heat in J/mol that evaporates the fluid at the pressure of a boiling state.</summary>
    /// <exception cref="PropertyNotAvailableException">There is no vapour of this pressure.</exception>
    public virtual double HeatOfVaporisationAtPressure(TwoPhaseProperties boiling) => boiling.HeatOfVaporisation;

    /// <summary>
    /// Returns the enthalpy difference in J/mol between saturated vapour and saturated liquid at the temperature of a boiling state.
    /// </summary>
    public virtual double HeatOfVaporisationAtTemperature(TwoPhaseProperties boiling) => boiling.HeatOfVaporisation;

    /// <summary>Liquid and vapour where the saturation curve ends and both are the same.</summary>
    /// <param name="temperature">In K. The critical temperature, or one that counts as critical.</param>
    protected SaturatedPhases CriticalPointAt(double temperature) => SaturatedPhases.At(
        temperature,
        Equation.PressureAt(temperature, Limits.CriticalDensity).Pressure,
        Limits.CriticalDensity,
        Limits.CriticalDensity);

    /// <summary>
    /// Finds the states of the boiling fluid that have a given property. There can be several: water has its largest
    /// liquid density near 277 K, and the enthalpy of a saturated vapour has a maximum.
    /// </summary>
    /// <param name="property">Molar density, enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    public virtual IReadOnlyList<SaturatedPhases> Find(Property property, double value, double quality)
    {
        double Difference(SaturatedPhases phases) =>
            new TwoPhaseProperties(Equation, phases, quality)[property] - value;

        // The densities of a blend jump where its curves meet. The difference changes its sign there, but no state has
        // the wanted value.
        double largestError = LargestError * SizeOf(property);
        const int Crowding = 2;
        return [.. FindZeros(PathFor(quality), Crowding, Difference)
            .Where(phases => Math.Abs(Difference(phases)) <= largestError)];
    }

    /// <summary>Finds liquid and vapour that can form a mixture with some wanted property.</summary>
    /// <param name="difference">The difference from the wanted value; it is zero for a solution.</param>
    /// <returns>The phases next to which the difference changes its sign, which includes jumps.</returns>
    public IReadOnlyList<SaturatedPhases> FindMixtures(Func<SaturatedPhases, double> difference)
    {
        const double AnyMixture = 0.5;
        // Next to the critical point of a blend, several solutions may lie close together.
        const int Crowding = 3;
        // At the end liquid and vapour are the same, so no quality could be calculated.
        const double JustBelowEnd = 1 - 1e-9;
        SearchPath path = PathFor(AnyMixture);
        return FindZeros(path with { End = JustBelowEnd * path.End }, Crowding, difference);
    }

    /// <summary>
    /// Follows the saturation curve and returns where a function changes its sign. Next to the critical point of a blend the
    /// function is not a number everywhere. A search that ends there is left out, because the solution may be elsewhere.
    /// </summary>
    private static List<SaturatedPhases> FindZeros(
        SearchPath path, int crowding, Func<SaturatedPhases, double> function)
    {
        double ValueAt(double position) => function(path.StateAt(position));

        CurvePoint[] points = [.. Enumerable.Range(0, SearchIntervals + 1)
            .Select(i => SearchPosition(path, crowding, i))
            .Select(x => new CurvePoint(x, ValueAt(x)))];
        points = [.. points.Concat(TurningPoints(points, ValueAt)).OrderBy(point => point.X)];

        var positions = new List<double>();
        for (int i = 1; i < points.Length; i++)
        {
            (CurvePoint left, CurvePoint right) = (points[i - 1], points[i]);
            if (left.Y == 0 || left.Y * right.Y < 0)
            {
                RootResult root = BracketedRoot.Toms748(ValueAt, left.X, right.X);
                if (root.Found)
                {
                    positions.Add(root.Root);
                }
            }
        }

        if (points[^1].Y == 0)
        {
            positions.Add(points[^1].X);
        }

        return [.. positions.Select(path.StateAt)];
    }

    /// <summary>A typical size of a property. The value of an energy depends on the choice of its zero.</summary>
    private double SizeOf(Property property) => property switch
    {
        Property.MolarDensity => Limits.CriticalDensity,
        Property.MolarEntropy => Equation.GasConstant,
        _ => Equation.GasConstant * Limits.CriticalTemperature,
    };

    /// <summary>
    /// A curve that comes close to zero and turns back may cross it twice between two points. The point where it turns
    /// separates the two solutions.
    /// </summary>
    private static IEnumerable<CurvePoint> TurningPoints(CurvePoint[] points, Func<double, double> function)
    {
        // An end of the curve has one neighbour only, and the curve may turn between the two.
        int last = points.Length - 1;
        for (int i = 0; i <= last; i++)
        {
            CurvePoint middle = points[i];
            CurvePoint left = points[Math.Max(i - 1, 0)];
            CurvePoint right = points[Math.Min(i + 1, last)];
            bool turnsBack = Math.Abs(middle.Y) <= Math.Abs(left.Y) && Math.Abs(middle.Y) <= Math.Abs(right.Y);
            if (turnsBack && left.Y * right.Y > 0 && left.Y * middle.Y > 0)
            {
                // The distance to zero may become negative between the two solutions.
                double sign = Math.Sign(middle.Y);
                double position = Minimum.Golden(x => sign * function(x), left.X, right.X);
                yield return new CurvePoint(position, function(position));
            }
        }
    }

    /// <summary>
    /// The points at which <see cref="FindZeros"/> looks for a solution. The curves end in the critical point with
    /// infinite slope, and points that crowd there find solutions close to it.
    /// </summary>
    private static double SearchPosition(SearchPath path, int crowding, int i)
    {
        double distance = Math.Pow(1 - (double)i / SearchIntervals, crowding);
        return i == SearchIntervals ? path.End : path.Start + (path.End - path.Start) * (1 - distance);
    }

    /// <summary>
    /// Returns the way along the curve on which a state with the given vapour quality is searched. For a pure fluid a
    /// position is a temperature in K.
    /// </summary>
    protected virtual SearchPath PathFor(double quality) =>
        new(Limits.LowestBoilingTemperature, Limits.HighestSaturationTemperature, AtTemperature);

    /// <summary>A way along the saturation curve.</summary>
    /// <param name="Start">Where it starts.</param>
    /// <param name="End">Where it ends.</param>
    /// <param name="StateAt">Returns liquid and vapour in equilibrium at a position in between.</param>
    protected sealed record SearchPath(double Start, double End, Func<double, SaturatedPhases> StateAt);
}
