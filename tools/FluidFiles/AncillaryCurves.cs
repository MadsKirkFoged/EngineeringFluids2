using System.Text.Json.Nodes;

namespace FluidFiles;

/// <summary>
/// The approximate equations "pS", "rhoL" and "rhoV" of a fluid file. A published equation is kept. A missing one is fitted. The largest
/// error of either is written to the file.
/// </summary>
internal sealed class AncillaryCurves
{
    private const string LargestErrorKey = "max_abserror_percentage";

    private static readonly double[] s_pressureExponents = [2, 2.5, 3, 3.5, 4, 4.5, 5, 6, 7, 8, 10, 12, 14, 17, 20, 25];

    private static readonly double[] s_liquidExponents =
        [0.5, 0.65, 0.8, 1, 1.2, 1.4, 1.6, 1.8, 2, 2.4, 2.8, 3.2, 3.6, 4, 5, 6, 8, 10];

    private static readonly double[] s_vapourExponents =
        [0.7, 0.85, 1, 1.25, 1.5, 1.75, 2, 2.5, 3, 3.5, 4, 5, 6, 7, 8, 10, 12, 15, 18, 22, 26];

    private readonly SaturationPoint[] _points;
    private readonly double _temperature;
    private readonly double _pressure;
    private readonly double _density;
    private readonly double _lowestTemperature;

    /// <param name="solver">The exact curve.</param>
    /// <param name="critical">The published critical point, the block "critical" of the file.</param>
    /// <param name="reducingDensity">In mol/m³.</param>
    /// <param name="lowestTemperature">In K.</param>
    public AncillaryCurves(SaturationSolver solver, JsonNode critical, double reducingDensity, double lowestTemperature)
    {
        _temperature = (double)critical["T"]!;
        _pressure = (double)critical["p"]!;
        _density = (double)critical["rhomolar"]!;
        _lowestTemperature = lowestTemperature;
        _points = [.. Temperatures(lowestTemperature, Math.Min(_temperature, solver.Critical.Temperature.High)).Select(t =>
        {
            Equilibrium state = solver.At(t);
            return new SaturationPoint(
                t, solver.PressureOf(state), state.Liquid.High * reducingDensity, state.Vapour.High * reducingDensity);
        })];
    }

    /// <summary>Completes the block "ANCILLARIES".</summary>
    public void Complete(JsonObject ancillaries)
    {
        Complete(ancillaries, "pS", _pressure, overTemperature: true, point => point.Pressure, [1, 1.5], s_pressureExponents);
        Complete(ancillaries, "rhoL", _density, overTemperature: false, point => point.Liquid, [0.35], s_liquidExponents);
        Complete(ancillaries, "rhoV", _density, overTemperature: false, point => point.Vapour, [0.35], s_vapourExponents);
    }

    /// <summary>Half of the points are close to the critical temperature, where the densities change most.</summary>
    private static IEnumerable<double> Temperatures(double lowest, double critical)
    {
        const int Count = 100;
        double width = critical - lowest;
        return Enumerable.Range(0, Count).Select(i => lowest + width * i / Count)
            .Concat(Enumerable.Range(1, Count).Select(i => critical - width * Math.Pow(10, -4.0 * i / Count)));
    }

    private void Complete(
        JsonObject ancillaries,
        string name,
        double reducingValue,
        bool overTemperature,
        Func<SaturationPoint, double> select,
        double[] firstExponents,
        double[] exponents)
    {
        bool isPublished = ancillaries[name] is not null;
        ancillaries[name] ??= Fit(name, reducingValue, overTemperature, select, firstExponents, exponents);
        JsonObject curve = ancillaries[name]!.AsObject();
        curve["T_r"] = _temperature;
        curve["reducing_value"] = reducingValue;
        curve["Tmin"] = _lowestTemperature;
        curve["Tmax"] = _temperature;
        double[] errors = [.. _points.Select(point => Math.Abs(Evaluate(curve, point.Temperature) / select(point) - 1))];
        curve[LargestErrorKey] = Math.Round(100 * errors.Max(), 6);
        double worst = _points[Array.IndexOf(errors, errors.Max())].Temperature;
        Console.WriteLine(FormattableString.Invariant(
            $"  {name}: {(isPublished ? "from the file" : "fitted")}, largest error {100 * errors.Max():G3} % at {worst:F2} K"));
    }

    private JsonObject Fit(
        string name,
        double reducingValue,
        bool overTemperature,
        Func<SaturationPoint, double> select,
        double[] firstExponents,
        double[] exponents)
    {
        bool isLinear = name == "rhoL";
        (double Theta, double Value)[] points = [.. _points.Select(point =>
        {
            double ratio = select(point) / reducingValue;
            double value = isLinear ? ratio - 1 : Math.Log(ratio) * (overTemperature ? point.Temperature / _temperature : 1);
            return (1 - point.Temperature / _temperature, value);
        })];
        double[] weights = [.. _points.Select(point => isLinear ? reducingValue / select(point)
            : overTemperature ? _temperature / point.Temperature : 1)];
        PowerSum sum = AncillaryFit.Fit(points, weights, firstExponents, exponents);
        return new JsonObject
        {
            ["type"] = isLinear ? "rhoLnoexp" : name,
            ["using_tau_r"] = overTemperature,
            ["n"] = new JsonArray([.. sum.Factors.Select(n => (JsonNode)n)]),
            ["t"] = new JsonArray([.. sum.Exponents.Select(t => (JsonNode)t)]),
        };
    }

    private double Evaluate(JsonObject curve, double temperature)
    {
        double[] Numbers(string name) => [.. curve[name]!.AsArray().Select(number => (double)number!)];
        double sum = new PowerSum(Numbers("n"), Numbers("t")).At(1 - temperature / _temperature);
        double reducingValue = (double)curve["reducing_value"]!;
        return (string)curve["type"]! == "rhoLnoexp"
            ? reducingValue * (1 + sum)
            : reducingValue * Math.Exp((bool)curve["using_tau_r"]! ? sum * _temperature / temperature : sum);
    }

    /// <summary>Temperature in K, pressure in Pa and densities in mol/m³.</summary>
    private readonly record struct SaturationPoint(double Temperature, double Pressure, double Liquid, double Vapour);
}
