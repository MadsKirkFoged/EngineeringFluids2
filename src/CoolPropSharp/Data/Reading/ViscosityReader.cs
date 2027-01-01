using System.Collections.Immutable;

namespace CoolPropSharp.Data.Reading;

/// <summary>Reads a viscosity model.</summary>
internal static class ViscosityReader
{
    public static ViscosityData Read(DataNode model)
    {
        string reference = model.Text("BibTeX");
        if (model.OptionalText("type") is { } type)
        {
            return ReadNamedModel(model, type, reference);
        }

        if (model.OptionalText("hardcoded") is { } name)
        {
            return new BuiltInViscosityData(reference, name);
        }

        return new StagedViscosityData(
            reference,
            ReadDilute(model.Child("dilute")),
            model.OptionalChild("initial_density") is { } initialDensity ? ReadInitialDensity(initialDensity) : null,
            ReadHigherOrder(model.Child("higher_order")));
    }

    private static ViscosityData ReadNamedModel(DataNode model, string type, string reference) => type switch
    {
        "ECS" => new CorrespondingStatesViscosityData(
            reference, model.Text("reference_fluid"), TransportReader.ReadShapeFactor(model.Child("psi"))),

        "rhosr-CS" => new ResidualEntropyViscosityData(
            reference,
            model.Number("C"),
            ReadCubic(model, "c_liq"),
            ReadCubic(model, "c_vap"),
            model.Number("rhosr_critical"),
            ReadCrossover(model)),

        "Chung" => new ChungViscosityData(
            reference,
            model.Number("rhomolar_critical"),
            model.Number("T_critical"),
            model.Number("molar_mass"),
            model.Number("dipole_moment_D"),
            model.Number("acentric")),

        _ => throw model.Error($"\"{type}\" is not a known type of viscosity model"),
    };

    private static ImmutableArray<double> ReadCubic(DataNode model, string name) =>
        model.Numbers(name) is { Length: 4 } coefficients
            ? coefficients
            : throw model.Error($"\"{name}\" must have four numbers");

    private static double ReadCrossover(DataNode model) =>
        model.Number("x_crossover") is > 0 and var crossover
            ? crossover
            : throw model.Error("\"x_crossover\" must be positive");

    private static DiluteViscosityData ReadDilute(DataNode stage)
    {
        if (stage.OptionalText("hardcoded") is { } name)
        {
            return new BuiltInDiluteViscosityData(name);
        }

        return stage.Text("type") switch
        {
            "expression" => new FormulaDiluteViscosityData(TransportReader.ReadFormula(stage)),
            "kinetic_theory" => new KineticTheoryDiluteViscosityData(),
            "collision_integral" => new CollisionIntegralDiluteViscosityData(
                stage.Powers("a", "t"), stage.Number("molar_mass"), stage.Number("C")),
            "collision_integral_powers_of_Tstar" => new CollisionIntegralPowersDiluteViscosityData(
                stage.Powers("a", "t"), stage.Number("T_reducing"), stage.Number("C")),
            "powers_of_T" => new PowersDiluteViscosityData(stage.Powers("a", "t"), ReducingTemperature: 1),
            "powers_of_Tr" => new PowersDiluteViscosityData(stage.Powers("a", "t"), stage.Number("T_reducing")),
            var unknown => throw stage.Error($"\"{unknown}\" is not a known type of dilute viscosity"),
        };
    }

    private static InitialDensityViscosityData ReadInitialDensity(DataNode stage) => stage.Text("type") switch
    {
        "expression" => new FormulaInitialDensityViscosityData(TransportReader.ReadFormula(stage)),
        "Rainwater-Friend" => new RainwaterFriendViscosityData(stage.Powers("b", "t")),
        "empirical" => new EmpiricalInitialDensityViscosityData(
            TransportReader.ReadPolynomial(stage, "n", "d", "t"),
            stage.Number("T_reducing"),
            stage.Number("rhomolar_reducing")),
        var unknown => throw stage.Error($"\"{unknown}\" is not a known type of initial-density viscosity"),
    };

    private static HigherOrderViscosityData ReadHigherOrder(DataNode stage)
    {
        if (stage.OptionalText("hardcoded") is { } name)
        {
            return new BuiltInHigherOrderViscosityData(name);
        }

        return stage.Text("type") switch
        {
            "expression" => new FormulaHigherOrderViscosityData(TransportReader.ReadFormula(stage)),
            "modified_Batschinski_Hildebrand" => new BatschinskiHildebrandViscosityData(
                stage.Number("T_reduce"),
                stage.Number("rhomolar_reduce"),
                TransportReader.ReadDampedPolynomial(stage, "a", "d1", "t1"),
                TransportReader.ReadPolynomial(stage, "f", "d2", "t2"),
                stage.Powers("g", "h"),
                stage.Powers("p", "q")),
            "friction_theory" => ReadFrictionTheory(stage),
            var unknown => throw stage.Error($"\"{unknown}\" is not a known type of higher-order viscosity"),
        };
    }

    private static FrictionTheoryViscosityData ReadFrictionTheory(DataNode stage)
    {
        if (stage.Has("Arr") == stage.Has("Adrdr"))
        {
            throw stage.Error("exactly one of \"Arr\" and \"Adrdr\" must be given");
        }

        return new FrictionTheoryViscosityData(
            stage.Number("T_reduce"),
            stage.Number("c1"),
            stage.Number("c2"),
            Ideal: ReadFriction(stage, "Ai", exponent: 1),
            Attractive: ReadFriction(stage, "Aa", stage.Number("Na")),
            Repulsive: ReadFriction(stage, "Ar", stage.Number("Nr")),
            AttractiveSquared: ReadFriction(stage, "Aaa", stage.Number("Naa")),
            RepulsiveSquared: ReadOptionalFriction(stage, "Arr", "Nrr"),
            DifferenceSquared: ReadOptionalFriction(stage, "Adrdr", "Nrr"),
            IdealSquared: ReadOptionalFriction(stage, "Aii", "Nii"),
            RepulsiveCubed: ReadOptionalFriction(stage, "Arrr", "Nrrr"),
            AttractiveCubed: ReadOptionalFriction(stage, "Aaaa", "Naaa"));
    }

    private static FrictionCoefficient? ReadOptionalFriction(DataNode stage, string factors, string exponent) =>
        stage.Has(factors) ? ReadFriction(stage, factors, stage.Number(exponent)) : null;

    private static FrictionCoefficient ReadFriction(DataNode stage, string factors, double exponent) =>
        stage.Numbers(factors) is [double a0, double a1, double a2]
            ? new FrictionCoefficient(a0, a1, a2, exponent)
            : throw stage.Error($"\"{factors}\" must have three numbers");
}
