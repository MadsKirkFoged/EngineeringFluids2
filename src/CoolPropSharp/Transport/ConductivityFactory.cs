using CoolPropSharp.Data;
using CoolPropSharp.Transport.CorrespondingStates;
using CoolPropSharp.Transport.Fluids;
using CoolPropSharp.Transport.Formulas;

namespace CoolPropSharp.Transport;

/// <summary>Turns the conductivity data of a fluid into a model.</summary>
/// <param name="fluid">The fluid.</param>
/// <param name="molecule">Its molecule, unless the data of the conductivity have parameters of their own.</param>
/// <param name="viscosity">Its viscosity model. Some correlations need the part of the dilute gas.</param>
/// <param name="findFluid">Finds the reference fluid for the method of corresponding states.</param>
/// <param name="estimate">When to use a simple rule for dilute gases.</param>
internal sealed class ConductivityFactory(
    TransportFluid fluid,
    Molecule molecule,
    Lazy<TransportModel> viscosity,
    ReferenceFluidFinder findFluid,
    DiluteGasEstimate estimate)
{
    public TransportModel Create(ConductivityData data) => data switch
    {
        StagedConductivityData staged => new SumOfContributions(
            CreateDilute(staged.Dilute),
            initialDensity: null,
            CreateResidual(staged.Residual),
            CreateCritical(staged.Critical)),
        CorrespondingStatesConductivityData correspondingStates =>
            new UndividedModel(CreateCorrespondingStates(correspondingStates).At),
        BuiltInConductivityData builtIn => new UndividedModel(FindWhole(builtIn.ModelName)),
        _ => throw new ArgumentException($"There is no model for {data.GetType().Name}.", nameof(data)),
    };

    private CorrespondingStatesConductivity CreateCorrespondingStates(CorrespondingStatesConductivityData data)
    {
        TransportEquations reference = findFluid(data.ReferenceFluid, data.ReferenceModels);

        // The data are looked at first. Two fluids that name each other would otherwise create models without end.
        SumOfContributions referenceConductivity = (reference.ConductivityData is CorrespondingStatesConductivityData
            ? null
            : reference.Conductivity as SumOfContributions)
            ?? throw new InvalidFluidDataException(
                $"{reference.Fluid.Name} cannot be the reference fluid for the conductivity of {fluid.Name}, because "
                + $"its own conductivity is not a sum of contributions.");
        ReferenceFluidModel background = data.BlendsGasRule
            ? new BlendedReferenceFluidModel(reference, referenceConductivity, data.ShapeFactor, packingOf: null)
            : new OriginalReferenceFluidModel(reference, referenceConductivity, data.ShapeFactor, estimate);
        Molecule ownMolecule = data.LennardJones is { } fitted ? Molecule.Create(fitted, fluid.Equation) : molecule;
        return new CorrespondingStatesConductivity(data, ownMolecule, background, CreateCritical(data.Critical));
    }

    private TransportCorrelation CreateDilute(DiluteConductivityData data) => data switch
    {
        FormulaDiluteConductivityData text => CreateFormula(text.Formula),
        PolynomialRatioDiluteConductivityData ratio => state => ConductivityTerms.Dilute(ratio, state),
        ViscosityAndPowersDiluteConductivityData powers =>
            state => ConductivityTerms.Dilute(powers, DiluteViscosityAt(state), state),
        BuiltInDiluteConductivityData builtIn => builtIn.ModelName switch
        {
            "Ethane" => state => EthaneTransport.DiluteConductivity(DiluteViscosityAt(state), state),
            "CarbonDioxideHuberJPCRD2016" => CarbonDioxideTransport.DiluteConductivity,
            "CO2" => CarbonDioxideTransport.DiluteConductivity1990,
            "none" => _ => 0,
            _ => throw UnknownName(builtIn.ModelName, "dilute conductivity"),
        },
        _ => throw new ArgumentException($"There is no term for {data.GetType().Name}.", nameof(data)),
    };

    private TransportCorrelation CreateResidual(ResidualConductivityData data) => data switch
    {
        FormulaResidualConductivityData text => CreateFormula(text.Formula),
        PolynomialResidualConductivityData polynomial => state => ConductivityTerms.Residual(polynomial, state),
        DampedPolynomialResidualConductivityData polynomial =>
            state => ConductivityTerms.Residual(polynomial, state),
        _ => throw new ArgumentException($"There is no term for {data.GetType().Name}.", nameof(data)),
    };

    private TransportCorrelation? CreateCritical(CriticalConductivityData data) => data switch
    {
        OlchowySengersData parameters =>
            state => CriticalEnhancement.Conductivity(parameters, state),
        BuiltInCriticalConductivityData builtIn => builtIn.ModelName switch
        {
            "R123" => CriticalConductivity.R123,
            "Ammonia" => CriticalConductivity.Ammonia,
            "CarbonDioxideScalabrinJPCRD2006" => CarbonDioxideTransport.CriticalConductivity2006,
            "None" => null,
            _ => throw UnknownName(builtIn.ModelName, "critical conductivity"),
        },
        _ => throw new ArgumentException($"There is no term for {data.GetType().Name}.", nameof(data)),
    };

    private TransportCorrelation FindWhole(string name) => name switch
    {
        "Water" => state => WaterTransport.Conductivity(state.Viscosity, state),
        "HeavyWater" => HeavyWaterTransport2007.Conductivity,
        "HeavyWater-IAPWS-2021" => state => HeavyWaterTransport.Conductivity(state.Viscosity, state),
        "Methane" => MethaneConductivity.At,
        "R23" => R23Transport.Conductivity,
        "Helium" => state => HeliumTransport.Conductivity(state.Viscosity, state),
        _ => throw UnknownName(name, "conductivity"),
    };

    private double DiluteViscosityAt(TransportState state) => viscosity.Value is SumOfContributions sum
        ? sum.DiluteAt(state)
        : throw new InvalidFluidDataException(
            $"The conductivity of {fluid.Name} needs the viscosity of the dilute gas, but its viscosity model does not "
            + $"give it separately.");

    private TransportCorrelation CreateFormula(FormulaData formula) =>
        StateVariable.CreateCorrelation(formula, fluid.Name);

    private InvalidFluidDataException UnknownName(string name, string property) =>
        new($"The data of {fluid.Name} ask for the {property} correlation '{name}', which does not exist.");
}
