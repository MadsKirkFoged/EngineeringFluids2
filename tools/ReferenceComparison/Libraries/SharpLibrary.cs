using CoolPropSharp;

namespace ReferenceComparison.Libraries;

/// <summary>Our own library, called through the functions that its users call.</summary>
internal sealed class SharpLibrary : ILibrary
{
    private readonly Dictionary<string, PureFluidModel> _models = [];

    /// <summary>
    /// Models with tables of the fluid that was asked about last. They need much memory, so they are not kept for ever.
    /// </summary>
    private readonly Dictionary<string, FluidModel> _tables = [];

    private string _fluidOfTables = "";

    public Answer Ask(Question question)
    {
        try
        {
            return Answer.Of(LowLevelOutputs.Contain(question.Output) ? AskState(question) : AskPropsSI(question));
        }
        catch (Exception refusal) when (refusal is FluidPropertyException or NotSupportedException)
        {
            return Answer.Refused(refusal.Message);
        }
        catch (Exception crash)
        {
            // PropsSI documents the two kinds of exception above. Anything else is a programming error.
            return Answer.Broken($"threw {crash.GetType().Name}: {crash.Message}");
        }
    }

    private double AskPropsSI(Question question)
    {
        Inputs inputs = question.Inputs;
        if (inputs.AirPressure is { } airPressure)
        {
            return CoolProp.HAPropsSI(
                question.Output, inputs.Name1, inputs.Value1, inputs.Name2, inputs.Value2, "P", airPressure);
        }

        return TableFluid.IsTable(question.Fluid)
            ? CoolProp.PropsSI(
                question.Output, inputs.Name1WithPhase, inputs.Value1, inputs.Name2, inputs.Value2,
                TablesOf(question.Fluid))
            : CoolProp.PropsSI(
                question.Output, inputs.Name1WithPhase, inputs.Value1, inputs.Name2, inputs.Value2, question.Fluid);
    }

    private FluidModel TablesOf(string fluid)
    {
        string name = TableFluid.Parse(fluid).Name;
        if (name != _fluidOfTables)
        {
            _tables.Clear();
            _fluidOfTables = name;
        }

        if (!_tables.TryGetValue(fluid, out FluidModel? model))
        {
            _tables[fluid] = model = CoolProp.LoadModel(fluid);
        }

        return model;
    }

    private double AskState(Question question)
    {
        Inputs inputs = question.Inputs;
        if (LowLevelOutputs.IsAncillary(question.Output))
        {
            string given = inputs.Name1 == "Q" ? inputs.Name2 : inputs.Name1;
            return CoolProp.SaturationAncillary(
                question.Fluid, LowLevelOutputs.PropertyOfAncillary(question.Output),
                inputs.ValueOf("Q"), given, inputs.ValueOf(given));
        }

        if (!_models.TryGetValue(question.Fluid, out PureFluidModel? model))
        {
            _models[question.Fluid] = model = Fluid.LoadPure(question.Fluid);
        }

        PureFluidState state = model.StateAt(
            PropertyOf(inputs.Name1), inputs.Value1, PropertyOf(inputs.Name2), inputs.Value2,
            PhaseOf(inputs.ImposedPhase));
        return question.Output switch
        {
            LowLevelOutputs.Fugacity => state.Fugacity,
            LowLevelOutputs.FugacityCoefficient => state.FugacityCoefficient,
            LowLevelOutputs.ChemicalPotential => state.ChemicalPotential,
            LowLevelOutputs.TwoPhaseDensityPerEnthalpy =>
                state.TwoPhaseDerivative(Property.MolarDensity, Property.MolarEnthalpy, Property.Pressure),
            LowLevelOutputs.TwoPhaseDensityPerPressure =>
                state.TwoPhaseDerivative(Property.MolarDensity, Property.Pressure, Property.MolarEnthalpy),
            LowLevelOutputs.TwoPhaseSecondDerivative => state.SecondTwoPhaseDerivative(),
            LowLevelOutputs.SplinedDensity => Splined().MolarDensity,
            LowLevelOutputs.SplinedDensityPerEnthalpy => Splined().MolarDensityPerEnthalpy,
            LowLevelOutputs.SplinedDensityPerPressure => Splined().MolarDensityPerPressure,
            _ => throw new ArgumentException($"There is no output '{question.Output}'.", nameof(question)),
        };

        SplinedDensity Splined() => state.SplinedDensity(LowLevelOutputs.EndOfSpline);
    }

    private static Phase? PhaseOf(string? name) => name switch
    {
        null => null,
        "liquid" => Phase.Liquid,
        "gas" => Phase.Gas,
        _ => throw new ArgumentException($"The phase '{name}' is not used for state objects here.", nameof(name)),
    };

    private static Property PropertyOf(string name) => name switch
    {
        "T" => Property.Temperature,
        "P" => Property.Pressure,
        "Q" => Property.MolarQuality,
        "Dmolar" => Property.MolarDensity,
        "Hmolar" => Property.MolarEnthalpy,
        _ => throw new ArgumentException($"'{name}' is not used for state objects here.", nameof(name)),
    };
}
