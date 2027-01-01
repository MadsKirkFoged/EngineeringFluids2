using System.Text.Json.Nodes;

namespace FluidFiles;

/// <summary>
/// Writes the saturation curve as Chebyshev series in temperature, in the format of the block "SUPERANCILLARY".
/// </summary>
/// <remarks>
/// Method: I. H. Bell and B. K. Alpert, Int. J. Thermophys. 42 (2021) 75. The range is halved until a polynomial of the twelfth degree is
/// enough. The densities have a vertical tangent at the critical point, so the last pieces are very short.
/// </remarks>
internal sealed class SuperancillaryBuilder
{
    private const int Degree = 12;

    /// <summary>Allowed size of the last two coefficients, relative to the smallest value in the piece.</summary>
    private const double Tolerance = 2e-14;

    /// <summary>Length of the last piece, relative to the critical temperature. That of the files of CoolProp is the same.</summary>
    private const double ShortestPiece = 5e-8;

    private readonly SaturationSolver _solver;
    private readonly double _reducingDensity;
    private readonly double _lowest;
    private readonly double _highest;

    public SuperancillaryBuilder(SaturationSolver solver, double reducingDensity, double lowestTemperature)
    {
        _solver = solver;
        _reducingDensity = reducingDensity;
        _lowest = lowestTemperature;
        _highest = solver.Critical.Temperature.High;
    }

    public JsonObject Build()
    {
        var pieces = new List<Piece>();
        AddPieces(pieces, _lowest, _highest);
        JsonArray Series(Func<Piece, double[]> select) =>
            [.. pieces.Select(piece => new JsonObject
            {
                ["xmin"] = piece.Lowest,
                ["xmax"] = piece.Highest,
                ["coef"] = ToArray(select(piece)),
            })];

        return new JsonObject
        {
            ["jexpansions_p"] = Series(piece => piece.Pressure),
            ["jexpansions_rhoL"] = Series(piece => piece.Liquid),
            ["jexpansions_rhoV"] = Series(piece => piece.Vapour),
            ["meta"] = new JsonObject
            {
                ["Tcrittrue / K"] = _highest,
                ["rhocrittrue / mol/m^3"] = _solver.Critical.Liquid.High * _reducingDensity,
            },
            ["check_points"] = new JsonArray([.. new[] { 0.35, 0.6, 0.85 }.Select(part => CreateCheckPoint(pieces, part))]),
        };
    }

    private static JsonArray ToArray(double[] values) => [.. values.Select(value => (JsonNode)value)];

    private void AddPieces(List<Piece> pieces, double lowest, double highest)
    {
        Piece piece = Fit(lowest, highest);
        if (piece.IsAccurate || highest - lowest < ShortestPiece * _highest)
        {
            pieces.Add(piece);
            return;
        }

        double middle = (lowest + highest) / 2;
        AddPieces(pieces, lowest, middle);
        AddPieces(pieces, middle, highest);
    }

    private Piece Fit(double lowest, double highest)
    {
        double[] temperatures = [.. Enumerable.Range(0, Degree + 1).Select(i => i switch
        {
            0 => highest,
            Degree => lowest,
            _ => (lowest + highest) / 2 + (highest - lowest) / 2 * Math.Cos(Math.PI * i / Degree),
        })];
        Equilibrium[] states = [.. temperatures.Select(t => t == _highest ? _solver.Critical : _solver.At(t))];
        double[] pressures = [.. states.Select(_solver.PressureOf)];
        double[] liquids = [.. states.Select(state => state.Liquid.High * _reducingDensity)];
        double[] vapours = [.. states.Select(state => state.Vapour.High * _reducingDensity)];
        double[] pressure = CoefficientsOf(pressures);
        double[] liquid = CoefficientsOf(liquids);
        double[] vapour = CoefficientsOf(vapours);
        return new Piece(lowest, highest, pressure, liquid, vapour)
        {
            IsAccurate = IsAccurate(pressure, pressures, lowest, highest)
                && IsAccurate(liquid, liquids, lowest, highest)
                && IsAccurate(vapour, vapours, lowest, highest),
        };
    }

    /// <summary>
    /// The last two coefficients are the error of the series. It need not be smaller than what the last digit of the temperature changes.
    /// </summary>
    private static bool IsAccurate(double[] coefficients, double[] values, double lowest, double highest)
    {
        const double LastDigit = 2.220446049250313e-16;
        double steepest = coefficients.Select((c, k) => k * k * Math.Abs(c)).Sum() * 2 / (highest - lowest);
        double rounding = LastDigit * (2 * values.Max() + steepest * highest);
        return Math.Abs(coefficients[^1]) + Math.Abs(coefficients[^2]) <= Math.Max(Tolerance * values.Min(), rounding)
            && values.Max() < 100 * values.Min();
    }

    /// <summary>The discrete cosine transform of values at the extrema of the last polynomial.</summary>
    private static double[] CoefficientsOf(double[] values)
    {
        var coefficients = new double[Degree + 1];
        for (int k = 0; k <= Degree; k++)
        {
            DoubleDouble sum = 0;
            for (int i = 0; i <= Degree; i++)
            {
                double weight = i is 0 or Degree ? 0.5 : 1;
                sum += (DoubleDouble)(weight * Math.Cos(Math.PI * (i * k % (2 * Degree)) / Degree)) * values[i];
            }

            coefficients[k] = (double)(sum * (k is 0 or Degree ? 1 : 2) / Degree);
        }

        return coefficients;
    }

    /// <summary>A state with more digits than the series have, and the error of the series there.</summary>
    private JsonNode CreateCheckPoint(List<Piece> pieces, double part)
    {
        double temperature = _lowest + part * (_highest - _lowest);
        Piece piece = pieces.First(piece => piece.Highest >= temperature);
        Equilibrium state = _solver.At(temperature);
        double pressure = _solver.PressureOf(state);
        double liquid = state.Liquid.High * _reducingDensity;
        double vapour = state.Vapour.High * _reducingDensity;
        return new JsonObject
        {
            ["T / K"] = temperature,
            ["p(mp) / Pa"] = pressure,
            ["rho'(mp) / mol/m^3"] = liquid,
            ["rho''(mp) / mol/m^3"] = vapour,
            ["p(SA)/p(mp)"] = piece.Evaluate(piece.Pressure, temperature) / pressure,
            ["rho'(SA)/rho'(mp)"] = piece.Evaluate(piece.Liquid, temperature) / liquid,
            ["rho''(SA)/rho''(mp)"] = piece.Evaluate(piece.Vapour, temperature) / vapour,
        };
    }

    /// <summary>The three curves between two temperatures in K. Pressure in Pa, densities in mol/m³.</summary>
    private sealed record Piece(double Lowest, double Highest, double[] Pressure, double[] Liquid, double[] Vapour)
    {
        public required bool IsAccurate { get; init; }

        /// <summary>The summation of C. W. Clenshaw, Math. Tables Aids Comput. 9 (1955) 118.</summary>
        public double Evaluate(double[] coefficients, double temperature)
        {
            double x = (2 * temperature - (Lowest + Highest)) / (Highest - Lowest);
            double next = 0;
            double afterNext = 0;
            for (int k = Degree; k > 0; k--)
            {
                (next, afterNext) = (coefficients[k] + 2 * x * next - afterNext, next);
            }

            return coefficients[0] + x * next - afterNext;
        }
    }
}
