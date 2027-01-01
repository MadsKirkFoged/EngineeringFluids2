using CoolPropSharp.Mixtures.Equilibrium;
using CoolPropSharp.PureFluids;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Cubics;

/// <summary>
/// Liquid and vapour that the DLL of CoolProp 8.1.0 found in equilibrium must also be in equilibrium here: with equal
/// pressures, and with an equal fugacity of each component. This checks the derivatives by mole fractions.
/// </summary>
[TestClass]
public sealed class CubicEquilibriumTests
{
    /// <summary>
    /// The original stops its iteration at an error of this size: its own fugacities, which agree with those of this library
    /// to 13 digits, differ by up to 1.5e-8 between the recorded phases.
    /// </summary>
    private const double Tolerance = 3e-8;

    private static readonly Equilibrium[] s_recorded =
    [
        new(CubicEquation.SoaveRedlichKwong, "Methane&Ethane", 0, 200, 2684416.2227042615,
            new(17280.379565640727, 0.5, 0.5),
            new(2116.546107729143, 0.9164674236886325, 0.0835325763113675)),
        new(CubicEquation.SoaveRedlichKwong, "Methane&Ethane", 0, 200, 436359.8617409057,
            new(16827.459881055976, 0.04506614546039667, 0.9549338545396033),
            new(279.7305045252604, 0.5, 0.5)),
        new(CubicEquation.SoaveRedlichKwong, "Methane&n-Propane&n-Butane", 0, 300, 4092684.4905572273,
            new(10286.553327198315, 0.2, 0.5, 0.3),
            new(1982.402090940359, 0.7540604857660902, 0.19972880113328847, 0.0462107131006213)),
        new(CubicEquation.SoaveRedlichKwong, "CarbonDioxide&n-Propane", 0.13, 280, 2449520.258671775,
            new(12304.209560191432, 0.4, 0.6),
            new(1354.351516602464, 0.7754775831006545, 0.2245224168993455)),
        new(CubicEquation.PengRobinson, "Methane&Ethane", 0, 200, 2640433.3235877715,
            new(19555.662850499426, 0.5, 0.5),
            new(2127.2161004672294, 0.9145299155445455, 0.08547008445545447)),
        new(CubicEquation.PengRobinson, "Methane&Ethane", 0, 200, 439979.3936086692,
            new(19042.856975364335, 0.047143400723892254, 0.9528565992761077),
            new(283.4700423728858, 0.5, 0.5)),
        new(CubicEquation.PengRobinson, "Methane&n-Propane&n-Butane", 0, 300, 4047308.1023739357,
            new(11617.814307668297, 0.2, 0.5, 0.3),
            new(2019.6361763953014, 0.7498606960278583, 0.2025886493886352, 0.04755065458350649)),
        new(CubicEquation.PengRobinson, "CarbonDioxide&n-Propane", 0.13, 280, 2487739.450431244,
            new(13879.82860354659, 0.4, 0.6),
            new(1409.71224490772, 0.7755691027638241, 0.22443089723617593)),
    ];

    public static IEnumerable<object[]> Recorded => s_recorded.Select((_, index) => new object[] { index });

    [TestMethod]
    [DynamicData(nameof(Recorded))]
    public void Liquid_and_vapour_have_the_same_pressure_and_fugacities(int index)
    {
        Equilibrium recorded = s_recorded[index];
        CubicState liquid = recorded.StateOf(recorded.Liquid);
        CubicState vapour = recorded.StateOf(recorded.Vapour);

        Close.AssertAreClose(recorded.Pressure, liquid.Pressure, Tolerance);
        Close.AssertAreClose(recorded.Pressure, vapour.Pressure, Tolerance);
        for (int i = 0; i < liquid.Model.Components.Count; i++)
        {
            Close.AssertAreClose(vapour.FugacityOf(i), liquid.FugacityOf(i), Tolerance);
            Close.AssertAreClose(vapour.ChemicalPotentialOf(i), liquid.ChemicalPotentialOf(i), Tolerance);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Recorded))]
    public void The_densities_are_solutions_for_temperature_and_pressure(int index)
    {
        Equilibrium recorded = s_recorded[index];

        double liquid = recorded.ModelOf(recorded.Liquid).AtComposition.DensitiesAt(recorded.Temperature, recorded.Pressure)[^1];
        double vapour = recorded.ModelOf(recorded.Vapour).AtComposition.DensitiesAt(recorded.Temperature, recorded.Pressure)[0];

        Close.AssertAreClose(recorded.Liquid.Density, liquid, Tolerance);
        Close.AssertAreClose(recorded.Vapour.Density, vapour, Tolerance);
    }

    [TestMethod]
    [DynamicData(nameof(Recorded))]
    public void The_chemical_potentials_add_up_to_the_Gibbs_energy(int index)
    {
        Equilibrium recorded = s_recorded[index];
        CubicState liquid = recorded.StateOf(recorded.Liquid);

        double sum = liquid.Model.Composition.Average(liquid.ChemicalPotentialOf);

        Close.AssertAreClose(liquid[Property.MolarGibbsEnergy], sum, 1e-12);
    }

    private sealed record Phases(double Density, params double[] Fractions);

    private sealed record Equilibrium(
        CubicEquation Equation, string Fluids, double Interaction, double Temperature, double Pressure, Phases Liquid,
        Phases Vapour)
    {
        public CubicModel ModelOf(Phases phase)
        {
            CubicModel model = CubicModel.Create(
                Equation, [.. Fluids.Split('&').Select(CubicFluid.Find)], new Composition(phase.Fractions));
            return Interaction == 0 ? model : model.WithInteraction(0, 1, Interaction);
        }

        public CubicState StateOf(Phases phase)
        {
            CubicModel model = ModelOf(phase);
            double pressure = model.AtComposition.Equation.PressureAt(Temperature, phase.Density).Pressure;
            return new CubicState(
                model, new MixtureFlashResult(new PhasePoint(Temperature, pressure, phase.Density), Phase.Gas));
        }
    }
}
