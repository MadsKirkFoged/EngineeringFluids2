using System.Collections.Frozen;
using System.Collections.Immutable;

namespace CoolPropSharp.Data.Reading;

/// <summary>Reads the block "TRANSPORT" and what viscosity and conductivity have in common.</summary>
internal static class TransportReader
{
    public static TransportData? Read(DataNode? block)
    {
        if (block is not { } transport)
        {
            return null;
        }

        DataNode? viscosity = transport.FirstChild("viscosity");
        DataNode? conductivity = transport.FirstChild("conductivity");
        return new TransportData(
            viscosity is { } viscosityModel ? ViscosityReader.Read(viscosityModel) : null,
            conductivity is { } conductivityModel ? ConductivityReader.Read(conductivityModel) : null,
            viscosity is { } model ? ReadLennardJones(model) : null);
    }

    public static FormulaData ReadFormula(DataNode block) => new(
        block.Text("formula"),
        block.Has("state_variables") ? block.Texts("state_variables") : [],
        block.Has("constants") ? block.NamedNumbers("constants") : FrozenDictionary<string, double>.Empty,
        block.Has("arrays") ? block.NamedLists("arrays") : FrozenDictionary<string, ImmutableArray<double>>.Empty);

    public static ShapeFactorData ReadShapeFactor(DataNode psi) =>
        new(psi.Powers("a", "t"), psi.Number("rhomolar_reducing"));

    public static ImmutableArray<DampedPolynomialCoefficients> ReadDampedPolynomial(
        DataNode block, string factor, string densityExponent, string temperatureExponent) =>
        block.Rows(
            row => new DampedPolynomialCoefficients(
                row[factor], row[densityExponent], row[temperatureExponent], row["gamma"], row["l"]),
            factor, densityExponent, temperatureExponent, "gamma", "l");

    public static ImmutableArray<DensityTemperatureCoefficients> ReadPolynomial(
        DataNode block, string factor, string densityExponent, string temperatureExponent) =>
        block.Rows(
            row => new DensityTemperatureCoefficients(row[factor], row[densityExponent], row[temperatureExponent]),
            factor, densityExponent, temperatureExponent);

    /// <summary>Reads the parameters from a model. They count only when both are given.</summary>
    public static LennardJonesData? ReadLennardJones(DataNode model) =>
        model.OptionalNumber("sigma_eta") is { } diameter
        && model.OptionalNumber("epsilon_over_k") is { } wellDepth
            ? new LennardJonesData(diameter, wellDepth)
            : null;
}
