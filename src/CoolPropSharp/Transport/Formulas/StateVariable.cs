using System.Collections.Frozen;
using CoolPropSharp.Data;

namespace CoolPropSharp.Transport.Formulas;

/// <summary>
/// The properties of a state that a <see cref="Formula"/> can use, with their names. All are in SI units.
/// </summary>
internal static class StateVariable
{
    private static readonly FrozenDictionary<string, TransportCorrelation> s_byName =
        new Dictionary<string, TransportCorrelation>
        {
            ["T"] = state => state.Temperature,
            ["P"] = state => state.Pressure,
            ["Dmolar"] = state => state.MolarDensity,
            ["Dmass"] = state => state.MassDensity,
            ["molar_mass"] = state => state.Fluid.MolarMass,
            ["Smolar_residual"] = state => state.Uniform[Property.ResidualMolarEntropy],
            ["Bvirial"] = state => state.Uniform[Property.SecondVirialCoefficient],
            ["dBvirial_dT"] = state => state.Uniform[Property.SecondVirialCoefficientTemperatureDerivative],
        }.ToFrozenDictionary();

    public static bool Exists(string name) => s_byName.ContainsKey(name);

    /// <summary>Turns a formula from the data file of a fluid into a correlation.</summary>
    /// <exception cref="InvalidFluidDataException">The formula is not correct.</exception>
    public static TransportCorrelation CreateCorrelation(FormulaData data, string fluidName)
    {
        try
        {
            TransportCorrelation[] variables = [.. data.StateVariables.Select(Find)];
            Formula formula = Formula.Parse(data);
            return state => Evaluate(formula, variables, state);
        }
        catch (FormatException error)
        {
            throw new InvalidFluidDataException(
                $"A transport formula of {fluidName} cannot be used: {error.Message}.", error);
        }
    }

    private static double Evaluate(Formula formula, TransportCorrelation[] variables, TransportState state)
    {
        Span<double> values = stackalloc double[variables.Length]; // a formula declares a handful of them
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = variables[i](state);
        }

        return formula.Evaluate(values);
    }

    private static TransportCorrelation Find(string name) => s_byName.TryGetValue(name, out TransportCorrelation? read)
        ? read
        : throw new FormatException(
            $"there is no state variable '{name}'. Possible are {string.Join(", ", s_byName.Keys.Order())}");
}
