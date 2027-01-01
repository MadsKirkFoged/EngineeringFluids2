using CoolPropSharp.Data;
using CoolPropSharp.Transport.CorrespondingStates;
using CoolPropSharp.Transport.Fluids;
using CoolPropSharp.Transport.Formulas;

namespace CoolPropSharp.Transport;

/// <summary>Turns the viscosity data of a fluid into a model.</summary>
/// <param name="fluid">The fluid.</param>
/// <param name="molecule">Its molecule.</param>
/// <param name="findFluid">Finds the reference fluid for the method of corresponding states.</param>
/// <param name="estimate">When to use a simple rule for dilute gases.</param>
internal sealed class ViscosityFactory(
    TransportFluid fluid, Molecule molecule, ReferenceFluidFinder findFluid, DiluteGasEstimate estimate)
{
    public TransportModel Create(ViscosityData data) => data switch
    {
        StagedViscosityData staged => CreateSum(staged),
        CorrespondingStatesViscosityData correspondingStates =>
            new UndividedModel(CreateCorrespondingStates(correspondingStates)),
        ResidualEntropyViscosityData residualEntropy =>
            new UndividedModel(state => ResidualEntropyViscosity.At(residualEntropy, molecule, state)),
        ChungViscosityData chung => new UndividedModel(new ChungViscosity(chung).At),
        BuiltInViscosityData builtIn => new UndividedModel(FindWhole(builtIn.ModelName)),
        _ => throw new ArgumentException($"There is no model for {data.GetType().Name}.", nameof(data)),
    };

    private TransportCorrelation CreateCorrespondingStates(CorrespondingStatesViscosityData data)
    {
        TransportEquations reference = findFluid(data.ReferenceFluid, data.ReferenceModels);

        // The data are looked at first. Two fluids that name each other would otherwise create models without end.
        SumOfContributions referenceViscosity = (reference.ViscosityData is CorrespondingStatesViscosityData
            ? null
            : reference.Viscosity as SumOfContributions)
            ?? throw new InvalidFluidDataException(
                $"{reference.Fluid.Name} cannot be the reference fluid for the viscosity of {fluid.Name}, because its "
                + $"own viscosity is not a sum of contributions.");
        ReferenceFluidModel background = data.BlendsGasRule
            ? new BlendedReferenceFluidModel(
                reference, referenceViscosity, data.ShapeFactor, ViscosityTerms.FindPacking(reference.ViscosityData))
            : new OriginalReferenceFluidModel(reference, referenceViscosity, data.ShapeFactor, estimate);
        double massFactor = Math.Sqrt(fluid.MolarMass / reference.Fluid.MolarMass);
        return state => molecule.DiluteViscosity(state.Temperature, fluid.MolarMass)
            + background.BackgroundAt(state) * massFactor;
    }

    private SumOfContributions CreateSum(StagedViscosityData data)
    {
        TransportCorrelation dilute = CreateDilute(data.Dilute);
        return new SumOfContributions(
            dilute,
            data.InitialDensity is null ? null : CreateInitialDensity(data.InitialDensity, dilute),
            CreateHigherOrder(data.HigherOrder),
            critical: null);
    }

    private TransportCorrelation CreateDilute(DiluteViscosityData data) => data switch
    {
        FormulaDiluteViscosityData text => CreateFormula(text.Formula),
        KineticTheoryDiluteViscosityData =>
            state => molecule.DiluteViscosity(state.Temperature, fluid.MolarMass),
        CollisionIntegralDiluteViscosityData integral => state => ViscosityTerms.Dilute(integral, molecule, state),
        CollisionIntegralPowersDiluteViscosityData integral => state => ViscosityTerms.Dilute(integral, state),
        PowersDiluteViscosityData powers => state => ViscosityTerms.Dilute(powers, state),
        BuiltInDiluteViscosityData builtIn => builtIn.ModelName switch
        {
            "Ethane" => EthaneTransport.DiluteViscosity,
            "Cyclohexane" => HydrocarbonViscosity.DiluteCyclohexane,
            "CarbonDioxideLaeseckeJPCRD2017" => CarbonDioxideTransport.DiluteViscosity,
            _ => throw UnknownName(builtIn.ModelName, "dilute viscosity"),
        },
        _ => throw new ArgumentException($"There is no term for {data.GetType().Name}.", nameof(data)),
    };

    private TransportCorrelation CreateInitialDensity(
        InitialDensityViscosityData data, TransportCorrelation dilute) => data switch
        {
            FormulaInitialDensityViscosityData text => CreateFormula(text.Formula),
            RainwaterFriendViscosityData theory =>
                state => ViscosityTerms.InitialDensity(theory, molecule, dilute(state), state),
            EmpiricalInitialDensityViscosityData powers => state => ViscosityTerms.InitialDensity(powers, state),
            _ => throw new ArgumentException($"There is no term for {data.GetType().Name}.", nameof(data)),
        };

    private TransportCorrelation CreateHigherOrder(HigherOrderViscosityData data) => data switch
    {
        FormulaHigherOrderViscosityData text => CreateFormula(text.Formula),
        BatschinskiHildebrandViscosityData freeVolume => state => ViscosityTerms.HigherOrder(freeVolume, state),
        FrictionTheoryViscosityData friction => state => ViscosityTerms.HigherOrder(friction, state),
        BuiltInHigherOrderViscosityData builtIn => builtIn.ModelName switch
        {
            "Hydrogen" => HydrocarbonViscosity.Hydrogen,
            "n-Hexane" => HydrocarbonViscosity.Hexane,
            "n-Heptane" => HydrocarbonViscosity.Heptane,
            "Toluene" => HydrocarbonViscosity.Toluene,
            "Benzene" => HydrocarbonViscosity.Benzene,
            "Ethane" => EthaneTransport.ResidualViscosity,
            "CarbonDioxideLaeseckeJPCRD2017" => CarbonDioxideTransport.ResidualViscosity,
            _ => throw UnknownName(builtIn.ModelName, "higher-order viscosity"),
        },
        _ => throw new ArgumentException($"There is no term for {data.GetType().Name}.", nameof(data)),
    };

    private TransportCorrelation FindWhole(string name) => name switch
    {
        "Water" => WaterTransport.Viscosity,
        "HeavyWater" => HeavyWaterTransport2007.Viscosity,
        "HeavyWater-IAPWS-2020" => HeavyWaterTransport.Viscosity,
        "Helium" => HeliumTransport.Viscosity,
        "R23" => R23Transport.Viscosity,
        "Methanol" => MethanolViscosity.At,
        "o-Xylene" => XyleneViscosity.Ortho,
        "m-Xylene" => XyleneViscosity.Meta,
        "p-Xylene" => XyleneViscosity.ParaXylene,
        _ => throw UnknownName(name, "viscosity"),
    };

    private TransportCorrelation CreateFormula(FormulaData formula) =>
        StateVariable.CreateCorrelation(formula, fluid.Name);

    private InvalidFluidDataException UnknownName(string name, string property) =>
        new($"The data of {fluid.Name} ask for the {property} correlation '{name}', which does not exist.");
}
