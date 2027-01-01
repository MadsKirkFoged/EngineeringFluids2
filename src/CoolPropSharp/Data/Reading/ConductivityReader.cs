using System.Collections.Immutable;

namespace CoolPropSharp.Data.Reading;

/// <summary>Reads a thermal conductivity model.</summary>
internal static class ConductivityReader
{
    public static ConductivityData Read(DataNode model)
    {
        string reference = model.Text("BibTeX");
        if (model.OptionalText("type") is { } type)
        {
            return type == "ECS"
                ? ReadCorrespondingStates(model, reference)
                : throw model.Error($"\"{type}\" is not a known type of conductivity model");
        }

        if (model.OptionalText("hardcoded") is { } name)
        {
            return new BuiltInConductivityData(reference, name);
        }

        return new StagedConductivityData(
            reference,
            ReadDilute(model.Child("dilute")),
            ReadResidual(model.Child("residual")),
            ReadCritical(model.Child("critical")));
    }

    private static CorrespondingStatesConductivityData ReadCorrespondingStates(DataNode model, string reference)
    {
        DataNode internalPart = model.Child("f_int");
        return new CorrespondingStatesConductivityData(
            reference,
            model.Text("reference_fluid"),
            TransportReader.ReadShapeFactor(model.Child("psi")),
            internalPart.Powers("a", "t"),
            internalPart.Number("T_reducing"),
            model.OptionalChild("critical") is { } critical ? ReadCritical(critical) : OlchowySengersData.Default,
            UnusedCutoffWaveNumber: model.OptionalNumber("q_D"),
            TransportReader.ReadLennardJones(model));
    }

    private static DiluteConductivityData ReadDilute(DataNode stage)
    {
        if (stage.OptionalText("hardcoded") is { } name)
        {
            return new BuiltInDiluteConductivityData(name);
        }

        return stage.Text("type") switch
        {
            "expression" => new FormulaDiluteConductivityData(TransportReader.ReadFormula(stage)),
            "ratio_of_polynomials" => new PolynomialRatioDiluteConductivityData(
                ReadPolynomial(stage, "A", "n"), ReadPolynomial(stage, "B", "m"), stage.Number("T_reducing")),
            "eta0_and_poly" => ReadViscosityAndPowers(stage),
            var unknown => throw stage.Error($"\"{unknown}\" is not a known type of dilute conductivity"),
        };
    }

    /// <summary>
    /// Reads factors and exponents. The files of R407C, R410A and R507A list one exponent too many; it is ignored, as
    /// in the original.
    /// </summary>
    private static ImmutableArray<PowerCoefficients> ReadPolynomial(DataNode stage, string factors, string exponents)
    {
        ImmutableArray<double> factorList = stage.Numbers(factors);
        ImmutableArray<double> exponentList = stage.Numbers(exponents);
        return exponentList.Length >= factorList.Length
            ? [.. factorList.Zip(exponentList, (factor, exponent) => new PowerCoefficients(factor, exponent))]
            : throw stage.Error($"\"{exponents}\" has fewer numbers than \"{factors}\"");
    }

    /// <summary>The first row of this form is special: its factor multiplies the dilute viscosity.</summary>
    private static ViscosityAndPowersDiluteConductivityData ReadViscosityAndPowers(DataNode stage) =>
        stage.Powers("A", "t") is [PowerCoefficients viscosityPart, .. var powers]
            ? new ViscosityAndPowersDiluteConductivityData(viscosityPart.Factor, powers)
            : throw stage.Error("\"A\" is an empty list");

    private static ResidualConductivityData ReadResidual(DataNode stage) => stage.Text("type") switch
    {
        "expression" => new FormulaResidualConductivityData(TransportReader.ReadFormula(stage)),
        "polynomial" => new PolynomialResidualConductivityData(
            TransportReader.ReadPolynomial(stage, "B", "d", "t"),
            stage.Number("T_reducing"),
            stage.Number("rhomass_reducing")),
        "polynomial_and_exponential" => new DampedPolynomialResidualConductivityData(
            TransportReader.ReadDampedPolynomial(stage, "A", "d", "t")),
        var unknown => throw stage.Error($"\"{unknown}\" is not a known type of residual conductivity"),
    };

    /// <summary>
    /// The files of CoolProp have the wave number qD. The added files have its inverse, a length in m, as it is printed in the
    /// publications.
    /// </summary>
    private static CriticalConductivityData ReadCritical(DataNode stage)
    {
        if (stage.OptionalText("hardcoded") is { } name)
        {
            return new BuiltInCriticalConductivityData(name);
        }

        OlchowySengersData standard = OlchowySengersData.Default;
        return stage.Text("type") == "simplified_Olchowy_Sengers"
            ? new OlchowySengersData(
                stage.OptionalNumber("qD") ?? 1 / stage.OptionalNumber("qD_inverse") ?? standard.CutoffWaveNumber,
                stage.OptionalNumber("zeta0") ?? standard.CorrelationLength,
                stage.OptionalNumber("GAMMA") ?? standard.CompressibilityAmplitude,
                stage.OptionalNumber("gamma") ?? standard.CompressibilityExponent,
                stage.OptionalNumber("R0") ?? standard.Amplitude,
                stage.OptionalNumber("T_ref") ?? standard.ReferenceTemperature)
            : throw stage.Error($"\"{stage.Text("type")}\" is not a known type of critical enhancement");
    }
}
