namespace CoolPropSharp.Mixtures.Equilibrium.Diagram;

/// <summary>
/// Two phases of a binary mixture in equilibrium, or a guess of them. In a diagram of temperature or pressure against composition,
/// they are the two ends of a horizontal line: one point of the bubble curve and one of the dew curve.
/// </summary>
/// <remarks>
/// <para>
/// The seven variables are ln x_1, ln x_2, ln y_1, ln y_2, ln T, ln rho_x and ln rho_y. Logarithms keep a fraction of 1e-20 as exact as
/// a large one. x is the phase that is the liquid where the curve begins, and y the vapour. They keep these places along the whole
/// curve, also where both become liquids.
/// </para>
/// <para>
/// <see cref="Coordinates"/> are other numbers for the same thing. They measure how far two points of a curve are apart.
/// </para>
/// </remarks>
internal sealed class TieLine
{
    /// <summary>The number of ln T.</summary>
    private const int LogTemperature = 4;

    /// <summary>The number of ln rho_x.</summary>
    private const int LogDensityX = 5;

    /// <summary>The number of ln rho_y.</summary>
    private const int LogDensityY = 6;

    /// <summary>The numbers of the variables that belong to each phase, in the order of <see cref="TieLinePhase"/>.</summary>
    private static readonly int[] s_ofX = [0, 1, LogTemperature, LogDensityX];
    private static readonly int[] s_ofY = [2, 3, LogTemperature, LogDensityY];

    private readonly IMixtureEquation _equation;
    private readonly KnownCondition _known;

    /// <param name="equation">The equation of the two components.</param>
    /// <param name="known">The temperature or the pressure of the diagram.</param>
    /// <param name="variables">All variables.</param>
    public TieLine(IMixtureEquation equation, KnownCondition known, double[] variables)
    {
        _equation = equation;
        _known = known;
        Variables = variables;
        X = new TieLinePhase(equation, (variables[0], variables[1]), variables[LogTemperature], variables[LogDensityX]);
        Y = new TieLinePhase(equation, (variables[2], variables[3]), variables[LogTemperature], variables[LogDensityY]);
        Coordinates =
        [
            variables[2] - variables[0],
            variables[3] - variables[1],
            variables[LogDensityY] - variables[LogDensityX],
            variables[LogDensityX],
            variables[LogTemperature],
            Math.Log(Pressure),
            X.Amounts[0],
            Y.Amounts[0],
        ];
    }

    /// <summary>The number of the variables.</summary>
    public const int VariableCount = 7;

    /// <summary>The number of the first coordinates, which tell both phases apart. All of them are zero at a critical point.</summary>
    public const int DifferenceCount = 3;

    /// <summary>The number of the coordinate ln p.</summary>
    public const int LogPressureCoordinate = 5;

    /// <summary>The number of the coordinate x_1.</summary>
    public const int FractionOfX = 6;

    /// <summary>The number of the coordinate y_1.</summary>
    public const int FractionOfY = 7;

    /// <summary>The number of all coordinates.</summary>
    public const int CoordinateCount = 8;

    /// <summary>See <see cref="LongestStepOf"/>.</summary>
    private static readonly double[] s_longestSteps = [0.4, 0.4, 0.4, 0.4, 0.03, 0.4, 0.05, 0.05];

    /// <summary>All variables in the order of their numbers.</summary>
    public double[] Variables { get; }

    /// <summary>
    /// ln(y_1 / x_1), ln(y_2 / x_2), ln(rho_y / rho_x), ln rho_x, ln T, ln p, x_1 and y_1.
    /// </summary>
    public double[] Coordinates { get; }

    /// <summary>The phase that is the liquid where the curve begins.</summary>
    public TieLinePhase X { get; }

    /// <summary>The phase that is the vapour where the curve begins.</summary>
    public TieLinePhase Y { get; }

    /// <summary>In K.</summary>
    public double Temperature => Math.Exp(Variables[LogTemperature]);

    /// <summary>
    /// In Pa. The equation gives the pressure of a cold liquid as a small difference between large numbers, so that of the
    /// phase with the lower density is used.
    /// </summary>
    public double Pressure => Thinner.Pressure;

    /// <summary>How different both phases are: the largest one of the first coordinates.</summary>
    public double Difference => Coordinates.Take(DifferenceCount).Max(Math.Abs);

    /// <summary>
    /// The longest step along a coordinate for which the tangent is still a good guess. The last two also make the points dense enough
    /// for a drawing. The K of a component that hardly dissolves in the other phase changes by many powers of ten in the cold, but evenly.
    /// </summary>
    /// <param name="coordinate">The number of the coordinate.</param>
    public double LongestStepOf(int coordinate)
    {
        const double ShareOfLogRatio = 0.1;
        double usual = s_longestSteps[coordinate];
        return coordinate < 2 ? Math.Max(usual, ShareOfLogRatio * Math.Abs(Coordinates[coordinate])) : usual;
    }

    private TieLinePhase Thinner => X.Density < Y.Density ? X : Y;

    /// <summary>Creates the point at which only a trace of one component is dissolved in the other one.</summary>
    /// <param name="equation">The equation of the two components.</param>
    /// <param name="known">The temperature or the pressure of the diagram.</param>
    /// <param name="boiling">The pure component where it boils at this condition.</param>
    /// <param name="trace">The index of the other component.</param>
    /// <param name="amount">Its mole fraction in the phase that has more of it.</param>
    /// <returns>
    /// A guess, which is almost exact if the amount is small, or null if the equation has no fugacity of the other component there.
    /// </returns>
    public static TieLine? WithTrace(
        IMixtureEquation equation, KnownCondition known, PhasePair boiling, int trace, double amount)
    {
        Composition pure = Composition.OfOne(1 - trace, 2);
        double LogCoefficient(double density) =>
            new PartialProperties(equation.At(pure), boiling.Temperature, density).LogCoefficient(trace);

        double logRatio = LogCoefficient(boiling.Liquid.Density) - LogCoefficient(boiling.Vapour.Density);
        if (!double.IsFinite(logRatio))
        {
            return null;
        }

        double logX = Math.Log(amount) - Math.Max(0, logRatio);
        double logY = logX + logRatio;
        (double X, double Y) other = (-Math.Exp(logX), -Math.Exp(logY)); // ln(1 - x) of a tiny x
        double[] fractions = trace == 0 ? [logX, other.X, logY, other.Y] : [other.X, logX, other.Y, logY];
        return new TieLine(
            equation,
            known,
            [
                .. fractions,
                Math.Log(boiling.Temperature),
                Math.Log(boiling.Liquid.Density),
                Math.Log(boiling.Vapour.Density),
            ]);
    }

    /// <summary>Creates the point from two phases that another solver has found.</summary>
    public static TieLine From(IMixtureEquation equation, KnownCondition known, PhasePair pair) => new(
        equation,
        known,
        [
            Math.Log(pair.Liquid.Composition[0]),
            Math.Log(pair.Liquid.Composition[1]),
            Math.Log(pair.Vapour.Composition[0]),
            Math.Log(pair.Vapour.Composition[1]),
            Math.Log(pair.Temperature),
            Math.Log(pair.Liquid.Density),
            Math.Log(pair.Vapour.Density),
        ]);

    /// <summary>The same two phases in each other's place.</summary>
    public TieLine Exchanged() => new(
        _equation,
        _known,
        [
            Variables[2], Variables[3], Variables[0], Variables[1],
            Variables[LogTemperature], Variables[LogDensityY], Variables[LogDensityX],
        ]);

    /// <summary>
    /// The form that the checks of the library take. The phase with the higher density in kg/m³ is the liquid.
    /// </summary>
    public PhasePair ToPhasePair()
    {
        const double Half = 0.5; // Any amounts are possible. The checks look at the phases only.
        double temperature = Temperature;
        double pressure = Pressure;
        return new PhasePair(
            [Coordinates[0], Coordinates[1]],
            Half,
            new UniformPhase(X.Mixture, temperature, pressure, X.Density),
            new UniformPhase(Y.Mixture, temperature, pressure, Y.Density)).WithDenserLiquid();
    }

    /// <summary>
    /// The errors of the six equations: each component has the same fugacity in both phases, both have the same pressure, the
    /// fractions of each add up to 1, and the temperature or the pressure is that of the diagram.
    /// </summary>
    public double[] Errors()
    {
        double known = Math.Log(_known.Value);
        return
        [
            X.LogFugacity(0) - Y.LogFugacity(0),
            X.LogFugacity(1) - Y.LogFugacity(1),
            (X.Pressure - Y.Pressure) / Math.Max(X.Stiffness, Y.Stiffness),
            X.Amounts.Sum() - 1,
            Y.Amounts.Sum() - 1,
            (_known.IsTemperature ? Variables[LogTemperature] : Coordinates[LogPressureCoordinate]) - known,
        ];
    }

    /// <summary>
    /// The derivatives of <see cref="Errors"/> by all variables, and in the last row those of one coordinate.
    /// </summary>
    /// <param name="coordinate">The number of the coordinate.</param>
    public double[,] Slopes(int coordinate)
    {
        const int LastRow = VariableCount - 1;
        double stiffness = Math.Max(X.Stiffness, Y.Stiffness);
        var slopes = new double[VariableCount, VariableCount];
        for (int k = 0; k < s_ofX.Length; k++)
        {
            for (int i = 0; i < 2; i++)
            {
                slopes[i, s_ofX[k]] += X.LogFugacitySlopes[i, k];
                slopes[i, s_ofY[k]] -= Y.LogFugacitySlopes[i, k];
            }

            slopes[2, s_ofX[k]] += X.PressureSlopes[k] / stiffness;
            slopes[2, s_ofY[k]] -= Y.PressureSlopes[k] / stiffness;
        }

        for (int i = 0; i < 2; i++)
        {
            slopes[3, i] = X.Amounts[i];
            slopes[4, 2 + i] = Y.Amounts[i];
        }

        double[] ofKnown = SlopesOf(_known.IsTemperature ? LogTemperature : LogPressureCoordinate);
        double[] ofCoordinate = SlopesOf(coordinate);
        for (int column = 0; column < VariableCount; column++)
        {
            slopes[LastRow - 1, column] = ofKnown[column];
            slopes[LastRow, column] = ofCoordinate[column];
        }

        return slopes;
    }

    /// <summary>The derivatives of one coordinate by all variables.</summary>
    /// <param name="coordinate">Its number. That of ln T is the same among the variables and the coordinates.</param>
    public double[] SlopesOf(int coordinate)
    {
        var slopes = new double[VariableCount];
        switch (coordinate)
        {
            case 0 or 1:
                (slopes[coordinate], slopes[2 + coordinate]) = (-1, 1);
                break;
            case 2:
                (slopes[LogDensityX], slopes[LogDensityY]) = (-1, 1);
                break;
            case 3:
                slopes[LogDensityX] = 1;
                break;
            case LogTemperature:
                slopes[LogTemperature] = 1;
                break;
            case LogPressureCoordinate:
                int[] numbers = Thinner == X ? s_ofX : s_ofY;
                for (int k = 0; k < numbers.Length; k++)
                {
                    slopes[numbers[k]] = Thinner.PressureSlopes[k] / Pressure;
                }

                break;
            case FractionOfX:
                slopes[0] = X.Amounts[0];
                break;
            case FractionOfY:
                slopes[2] = Y.Amounts[0];
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(coordinate), coordinate, "There is no such coordinate.");
        }

        return slopes;
    }
}
