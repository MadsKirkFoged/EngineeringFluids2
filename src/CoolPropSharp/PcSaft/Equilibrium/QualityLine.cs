namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>
/// The states of a mixture with the same vapour quality. For quality 0 this is the bubble curve, for 1 the dew curve.
/// </summary>
/// <remarks>
/// At low pressure the vapour is almost ideal, and the first state is easily found. From there
/// <see cref="EquilibriumLine"/> goes to the temperature or the pressure that is wanted.
/// </remarks>
internal sealed class QualityLine
{
    /// <summary>
    /// In Pa. A line starts at the first of these pressures, or below it if the wanted state is there. The others are for
    /// mixtures whose liquid would separate in the cold.
    /// </summary>
    private static readonly double[] s_easyPressures = [5e4, 5e5, 2e6, 6e6, 2e7];

    private readonly PcSaftEquation _equation;
    private readonly Volatility _volatility;
    private readonly EquilibriumEquations _equations;
    private readonly EquilibriumLine _line;
    private readonly double[] _feed;
    private readonly double _quality;

    /// <param name="equation">The equation of state.</param>
    /// <param name="volatility">Estimates for its components.</param>
    /// <param name="feed">Mole fractions of both phases together.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    /// <exception cref="OutOfRangeException">So much vapour is impossible, because ions do not evaporate.</exception>
    public QualityLine(PcSaftEquation equation, Volatility volatility, double[] feed, double quality)
    {
        (_equation, _volatility, _feed, _quality) = (equation, volatility, feed, quality);
        _equations = new EquilibriumEquations(equation, feed);
        _line = new EquilibriumLine(_equations, new Specification(_equations.Quality, quality));

        double ions = 0;
        for (int i = 0; i < feed.Length; i++)
        {
            ions += equation.Components[i].IsIon ? feed[i] : 0;
        }

        if (ions > 0 && quality >= 1 - ions)
        {
            throw new OutOfRangeException(
                $"The vapour quality cannot be {quality}, because ions do not evaporate. It must be below {1 - ions:G6}.");
        }
    }

    /// <summary>
    /// Returns the phases at a temperature in K, found from several starts. Several different pairs can be right: at a
    /// higher pressure, two liquids may have the same quality as liquid and vapour.
    /// </summary>
    /// <exception cref="SolutionNotFoundException">
    /// There are none with this quality. It is only thrown after the last start.
    /// </exception>
    public IEnumerable<PhasePair> FindAtTemperature(double temperature) => FindFromAllStarts(
        [.. s_easyPressures.Select(easy => Math.Min(RaoultTemperatureAt(easy), temperature)), temperature],
        new Specification(_equations.LogTemperature, Math.Log(temperature)),
        InvariantText.Of($"{temperature} K"));

    /// <summary>The same for a pressure in Pa.</summary>
    /// <exception cref="SolutionNotFoundException">There are none with this quality.</exception>
    public IEnumerable<PhasePair> FindAtPressure(double pressure) => FindFromAllStarts(
        [RaoultTemperatureAt(Math.Min(s_easyPressures[0], pressure)), .. s_easyPressures.Select(RaoultTemperatureAt)],
        new Specification(_equations.LogPressure, Math.Log(pressure)),
        InvariantText.Of($"{pressure} Pa"));

    private IEnumerable<PhasePair> FindFromAllStarts(double[] temperatures, Specification target, string wanted)
    {
        SolutionNotFoundException? firstFailure = null;
        bool isFound = false;
        foreach (double temperature in temperatures.Distinct())
        {
            PhasePair? pair = null;
            try
            {
                EquilibriumPoint start = StartAt(temperature);
                pair = _line.FindFrom(start, target)
                    ?? throw new SolutionNotFoundException(
                        $"There are no liquid and vapour with the vapour quality {_quality} at {wanted}. States with "
                        + $"this quality were searched from {start.Phases.Temperature:G6} K and "
                        + $"{start.Phases.Pressure:G6} Pa on.");
            }
            catch (SolutionNotFoundException failure)
            {
                firstFailure ??= failure;
            }

            if (pair is not null)
            {
                isFound = true;
                yield return pair;
            }
        }

        if (!isFound)
        {
            throw firstFailure!;
        }
    }

    /// <summary>K_i = y_i/x_i of every component, from the fugacities in both phases.</summary>
    private double[] RatiosFrom(UniformPhase liquid, UniformPhase vapour) => [.. _feed.Select((_, i) =>
        _equation.Components[i].IsIon ? 0 : Math.Exp(liquid.EscapingTendencyOf(i) - vapour.EscapingTendencyOf(i)))];

    private double[] RaoultRatiosAt(double temperature, double pressure) =>
        [.. _feed.Select((_, i) => _volatility.VapourPressureOf(i, temperature) / pressure)];

    /// <summary>The pressure in Pa at which both phases exist by Raoult's law.</summary>
    private double RaoultPressureAt(double temperature) =>
        1 / MaterialBalance.FindScale(_feed, RaoultRatiosAt(temperature, pressure: 1), _quality);

    /// <summary>The opposite of <see cref="RaoultPressureAt"/>, within the range of the equation.</summary>
    private double RaoultTemperatureAt(double pressure)
    {
        // The pressure rises monotonously with temperature, and halving the interval is sufficient for a first guess.
        const double Lowest = 5;
        const double Highest = 3000;
        const int Halvings = 30;
        double lower = Math.Max(Lowest, _equation.TemperatureRange.Lowest);
        double upper = Math.Min(Highest, _equation.TemperatureRange.Highest);
        for (int i = 0; i < Halvings; i++)
        {
            double middle = 0.5 * (lower + upper);
            (lower, upper) = RaoultPressureAt(middle) < pressure ? (middle, upper) : (lower, middle);
        }

        return 0.5 * (lower + upper);
    }

    /// <summary>Finds the first state of the line at a temperature in K where the pressure is low.</summary>
    private EquilibriumPoint StartAt(double temperature)
    {
        const int MostSubstitutions = 200;
        const int SubstitutionsBeforeNewton = 5;

        double pressure = RaoultPressureAt(temperature);
        double[] ratios = RaoultRatiosAt(temperature, pressure);
        for (int i = 1; i <= MostSubstitutions; i++)
        {
            (double[] x, double[] y) = MaterialBalance.Split(_feed, ratios, _quality);
            UniformPhase? liquid = new Isotherm(_equation, temperature, MaterialBalance.Normalise(x)).FindLiquid(pressure);
            UniformPhase? vapour = new Isotherm(_equation, temperature, MaterialBalance.Normalise(y)).FindGas(pressure);
            if (liquid is null || vapour is null)
            {
                break;
            }

            if (i % SubstitutionsBeforeNewton == 0
                && _equations.Solve(
                    _equations.UnknownsOf(ratios, temperature, pressure, _quality),
                    new PhasePair(liquid, vapour, pressure, _quality),
                    _line.Known,
                    new Specification(_equations.LogTemperature, Math.Log(temperature))) is { } point
                && !_line.AreSamePhase(point))
            {
                return point;
            }

            // The ratios that follow from the fugacities are better. They need another pressure to fit to the quality.
            ratios = RatiosFrom(liquid, vapour);
            if (!ratios.All(double.IsFinite) || ratios.All(ratio => ratio == 0))
            {
                break;
            }

            double scale = MaterialBalance.FindScale(_feed, ratios, _quality);
            pressure /= scale;
            ratios = [.. ratios.Select(ratio => ratio * scale)];
        }

        throw new SolutionNotFoundException(
            $"No liquid and vapour with the vapour quality {_quality} were found at {temperature:G6} K.");
    }
}
