using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CoolPropSharp;

namespace FluidFiles;

/// <summary>
/// Completes the data file of a fluid. The published coefficients are in the file already. What follows from them is calculated: the
/// listed states, missing ancillary equations, a missing acentric factor and the superancillary equations.
/// </summary>
internal sealed class FluidFile
{
    private static readonly JsonSerializerOptions s_format = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly JsonObject _root;
    private readonly JsonObject _equation;
    private readonly HelmholtzEquation _helmholtz;
    private readonly SaturationSolver _solver;
    private readonly double _tripleTemperature;

    private FluidFile(JsonObject root)
    {
        _root = root;
        _equation = root["EOS"]![0]!.AsObject();
        _tripleTemperature = (double)_equation["Ttriple"]!;
        _helmholtz = new HelmholtzEquation(_equation);
        _solver = new SaturationSolver(_helmholtz, _tripleTemperature);
    }

    private string Name => (string)_root["INFO"]!["NAME"]!;

    /// <summary>Completes a file and writes it back.</summary>
    public static void Complete(string path)
    {
        Console.WriteLine(Path.GetFileName(path));
        var file = new FluidFile(JsonNode.Parse(File.ReadAllText(path))!.AsObject());
        file.Complete();
        File.WriteAllText(path, OnOneLine(file._root.ToJsonString(s_format)) + "\n");
    }

    /// <summary>Joins the lines of lists that contain only numbers.</summary>
    private static string OnOneLine(string json) => Regex.Replace(
        json, @"\[[\s\d.,eE+-]+\]", list => Regex.Replace(list.Value, @"\s+", " ").Replace("[ ", "[").Replace(" ]", "]"));

    private void Complete()
    {
        PrintCriticalPoint();
        var curves = new AncillaryCurves(
            _solver, _root["STATES"]!["critical"]!, _helmholtz.ReducingDensity, _tripleTemperature);
        curves.Complete(_root["ANCILLARIES"]!.AsObject());
        CompleteAcentricFactor();
        _equation["SUPERANCILLARY"] =
            new SuperancillaryBuilder(_solver, _helmholtz.ReducingDensity, _tripleTemperature).Build();
        CompleteStates();
    }

    private void PrintCriticalPoint()
    {
        Equilibrium critical = _solver.Critical;
        Console.WriteLine(FormattableString.Invariant(
            $"  critical point of the equation: {critical.Temperature.High:R} K, {_solver.PressureOf(critical):R} Pa, ")
            + FormattableString.Invariant($"{critical.Liquid.High * _helmholtz.ReducingDensity:R} mol/m³"));
    }

    private void CompleteAcentricFactor()
    {
        double pressure = _solver.PressureOf(_solver.At(0.7 * _solver.Critical.Temperature.High));
        double factor = -1 - Math.Log10(pressure / _solver.PressureOf(_solver.Critical));
        Console.WriteLine(FormattableString.Invariant($"  acentric factor {factor:F4}, in the file {_equation["acentric"]}"));
        _equation["acentric"] ??= Math.Round(factor, 4);
        _equation["acentric_units"] = "-";
    }

    /// <summary>The library itself calculates enthalpy and entropy, so the file is loaded before they are known.</summary>
    private void CompleteStates()
    {
        Equilibrium triple = _solver.At(_tripleTemperature);
        double pressure = _solver.PressureOf(triple);
        double reducingTemperature = _helmholtz.ReducingTemperature;
        double reducingDensity = _helmholtz.ReducingDensity;
        JsonObject liquid = State(_tripleTemperature, pressure, triple.Liquid.High * reducingDensity);
        JsonObject vapour = State(_tripleTemperature, pressure, triple.Vapour.High * reducingDensity);

        // The original keeps the zero of the ancillary enthalpy at this point.
        double anchorTemperature = 1.1 * reducingTemperature;
        double anchorPressure = (double)_helmholtz.At(anchorTemperature).PressureAt(0.9);
        JsonObject states = _equation["STATES"]!.AsObject();
        states["hs_anchor"] = State(anchorTemperature, anchorPressure, 0.9 * reducingDensity);
        states["sat_min_liquid"] = liquid;
        states["sat_min_vapor"] = vapour;
        _root["STATES"]!["triple_liquid"] = liquid.DeepClone();
        _root["STATES"]!["triple_vapor"] = vapour.DeepClone();

        CoolProp.AddFluids(_root.ToJsonString(), replaceExisting: true);
        foreach (JsonObject state in new[] { states, _root["STATES"]!.AsObject() }.SelectMany(block => block)
            .Select(member => member.Value!.AsObject()))
        {
            AddCaloricProperties(state);
        }
    }

    private static JsonObject State(double temperature, double pressure, double density) => new()
    {
        ["T"] = temperature,
        ["T_units"] = "K",
        ["p"] = pressure,
        ["p_units"] = "Pa",
        ["rhomolar"] = density,
        ["rhomolar_units"] = "mol/m^3",
    };

    private void AddCaloricProperties(JsonObject state)
    {
        double Value(string output) => CoolProp.PropsSI(
            output, "T", (double)state["T"]!, "Dmolar", (double)state["rhomolar"]!, Name);
        state["hmolar"] = Value("Hmolar");
        state["hmolar_units"] = "J/mol";
        state["smolar"] = Value("Smolar");
        state["smolar_units"] = "J/mol/K";
    }
}
