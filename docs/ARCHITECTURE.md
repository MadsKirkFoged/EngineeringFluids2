# Architecture

CoolPropSharp calculates thermophysical properties of fluids. Its goal is the feature set of CoolProp 8.1.0 with the same
numbers, but the code is organised from scratch. `docs/behaviour` describes *what* is calculated. This document describes
*how the C# code is organised*. [README.md](README.md) tells which document answers which question. If you only want to use the library,
read the [user guide](USER-GUIDE.md) instead.

## Where to start as a developer

    dotnet build CoolPropSharp.slnx -c Release
    dotnet test tests/CoolPropSharp.Tests -c Release

| Folder | Contents |
|---|---|
| `src/CoolPropSharp` | The library. It needs nothing but .NET |
| `data` | Coefficients. The build packs them into the library. `data/NOTICE.md` names the origin of every file |
| `tests/CoolPropSharp.Tests` | Unit tests. They need neither the original nor any other program |
| `tools/ReferenceComparison` | Compares the library with the original on random states, see "Same numbers as the original" |
| `tools/Run-LongTest.ps1` | Runs the unit tests once and then `ReferenceComparison` for hours in several processes. The results are in `test-runs`. The beginning of the file explains them |
| `tools/Benchmark` | Measures the time to find a state from each pair of inputs. `--help` describes it |
| `tools/FluidFiles` | Completes the data file of a new fluid, see "Fluids and lines that CoolProp does not have" |
| `reference/native` | `CoolProp.dll`, the original library, version 8.1.0 for Windows with 64 bits. Only `ReferenceComparison` uses it. The library neither needs nor contains it, and it must not be delivered with it. Without this file only that tool cannot be built |

After a change of a calculation: run the unit tests, then the suites of `ReferenceComparison` that concern it, for example

    dotnet run -c Release --project tools/ReferenceComparison -- --suite states,pairs --fluid Water,R134a --seed mine

The line that begins with `RESULT` says whether there is an unexplained difference.

## The idea in one example

```csharp
FluidModel water = Fluid.Load("Water");
FluidState state = water.StateAt(Property.Pressure, 101_325, Property.Temperature, 300);

double density  = state.MassDensity;              // kg/m3
double enthalpy = state[Property.MassEnthalpy];   // J/kg

// The familiar one-line form is a thin layer on top:
double same = CoolProp.PropsSI("D", "P", 101_325, "T", 300, "Water");

// Text in front of the name selects another kind of equations:
double brine = CoolProp.PropsSI("D", "P", 101_325, "T", 300, "INCOMP::MEG[0.3]");
```

Two kinds of objects matter:

| Object | Meaning | Lifetime |
|---|---|---|
| `FluidModel` | A fluid together with the equations that describe it. | Create once, reuse, share between threads. |
| `FluidState` | The fluid at one condition. | Created by a model, never changes. |

**Nothing changes after construction.** The original updates one object again and again and must remember which cached
values are still valid. Here a new condition is a new object, so nothing can go stale. An object may calculate a value later
and remember it, but the value depends on nothing that could change, so nobody can see a difference.

**Threads can share models and states.** Whoever changes the library must keep three rules for that:

* Some classes, such as `EquationAtTemperature`, `PreparedEnergy`, `TransportFluid`, `TwoPhaseProperties`, `CubicResidual` and
  `ClassicalMixing`, remember what they calculated last. They read the reference once, compare its density or temperature, use only
  what they have read, and replace the reference in one step. Threads that share them can only lose time.
* `SummandTable` collects the values for its fits in concurrent dictionaries, which all compositions of a mixture share. The
  intervals of the fits limit their number.
* Objects of one calculation, such as `PhaseEquilibrium`, `QualityCandidates` and `StabilitySearch`, are not safe to share. Every
  calculation creates its own.

### Where is it calculated?

Two examples show the usual way through the code. The folders are those in `src/CoolPropSharp`.

**The dew point of a blend**, `Fluid.Load("R454C.mix").StateAt(Property.Pressure, 5e5, Property.MolarQuality, 1)`:

1. `Api/ModelFactory` creates a `MultiFluidModel` (`Mixtures/MultiFluid`).
2. Its `StateAt` asks `Mixtures/Equilibrium/MixtureSolver`. The method `Solve` there has one line for each pair of inputs.
3. That line calls `Mixtures/Equilibrium/QualityFlash`, which finds the liquid and the vapour in equilibrium.
4. The result becomes a `HelmholtzMixtureState`. It calculates the properties when they are asked for.

`"R410A"` without `.mix` is one fluid with an equation of its own, so it goes the way of the pure fluids: `PureFluidModel`, then
`PureFluids/Flashes/QualityFlash`, then `PureFluids/Equilibrium/BlendSaturation`. Note that classes with the same task can have the same name
in different folders.

**The viscosity of ammonia**, `state.Viscosity`:

1. `PureFluidState` asks `Transport/TransportEquations`, method `ViscosityOf`.
2. `Transport/ViscosityFactory` has made the model from the data of the fluid, here from the block `TRANSPORT` in `data/fluids/Ammonia.json`.
   `Data/ModelChoice` decides which data are used if there are several.
3. For ammonia the file contains the formulas as text, which `Transport/Formulas` evaluates. Other files contain only coefficients, for
   the equations in `Transport/ViscosityTerms`. For some fluids, such as water, the file only has the name of an equation in
   `Transport/Fluids`.

| Quantity | Class |
|---|---|
| Density, enthalpy, heat capacity, speed of sound and derivatives of one phase | `Helmholtz/HomogeneousState`, for pure fluids and mixtures |
| Vapour pressure of a pure fluid | `PureFluids/Equilibrium/SaturationCurve` |
| Thermal conductivity of a pure fluid | As the viscosity, with `Transport/ConductivityFactory` |
| Viscosity and conductivity of a mixture | `Mixtures/MixtureTransport`, or `Mixtures/Transport/EntropyScaling` for the newer method |
| Humid air | `HumidAir/MoistAir`, and `HumidAir/StateFinder` for the search |

## Layers

A layer may use the layers below it, never those above. The one exception is the public vocabulary in the root folder: every layer
uses its exceptions and enumerations.

| Folder in `src/CoolPropSharp` | Responsibility |
|---|---|
| `Api` | `CoolProp.PropsSI` and friends: names, fluid strings, derivative strings, configuration. `Fluid`, which loads models |
| *(root)* | The public vocabulary: `FluidModel`, `FluidState`, `Property`, `Phase`, exceptions |
| `Processes` | Calculations with several states of any model: `DeadState` for exergy, `CriticalFlow` for nozzles. They only use the public members of `FluidModel` and `FluidState` |
| `HumidAir` | Humid air: `HAPropsSI`, `HumidAirState`, `IceState` |
| `Tables` | Interpolation in tables: grids (BICUBIC, TTSE) and surfaces (SVDSBTL) |
| `PcSaft` | PC-SAFT, for pure fluids and mixtures |
| `Cubics` | Cubic equations, for pure fluids and mixtures |
| `Mixtures` | Mixtures: multi-fluid equations, GERG, ammonia with water, and the solvers for phase equilibria that cubic equations use as well |
| `PureFluids` | Model, state and flash calculations for pure and pseudo-pure fluids |
| `IdealCurves` | Curves on which a fluid behaves like an ideal gas, for pure fluids and all mixtures except those of PC-SAFT |
| `Incompressible`, `Water97`, `HighPressureWater` | Models with equations of their own, independent of `PureFluids` |
| `Transport` | Viscosity, thermal conductivity, surface tension |
| `Combustion` | Reaction balance and enthalpy of combustion, for `GasQuality` |
| `Dielectric` | Static dielectric constant of pure fluids: one class for the non-polar fluids and one for water. `DielectricEquations` finds the equation of a fluid by its CAS number |
| `Saturation` | Superancillary curves, ancillary curves, melting lines, sublimation lines |
| `Helmholtz` | Terms of the Helmholtz energy and the properties derived from it |
| `Data` | Reading the JSON files into plain records |
| `Numerics` | Root finders, polynomials, Chebyshev series and their integrals, linear algebra, columns of numbers for vector calculations. Knows nothing of fluids |

### Pure fluids

`PureFluidModel` holds the equations of one fluid in `PureFluidEquations`. It passes each pair of inputs to one class in
`PureFluids/Flashes`, for example `PressureDensityFlash`. They all use the same three helpers:

* `DensitySolver` finds the density for a temperature and pressure, and tells gas from liquid.
* `SaturationCurve` in `PureFluids/Equilibrium` finds liquid and vapour in equilibrium. It has one implementation for
  superancillary functions, one that iterates, and one for blends.
* `FluidLimits` knows where the equations end and how far a search may go. All searches share its limits.

The result, `FlashResult`, is enough for `PureFluidState` to calculate every property without another search.

`EquationReplacement` exchanges the equation of a fluid, or of one component of a mixture, for a simple one that needs only
the critical point and the acentric factor. The result is an ordinary `PureFluidModel` or `MultiFluidModel` with other data:

```csharp
PureFluidModel simple = Fluid.LoadPure("Propane").WithEquation(GeneralisedEquation.PengRobinson);
```

`FluidModel.CalculateIdealCurve` follows the inversion curve of the Joule-Thomson effect and three similar curves.
`IdealCurveTracer` only needs an `EquationOfState`, so it serves pure fluids and mixtures alike. `IdealCurveRange` tells it where
to stop. Whether a point is stable, it asks a function of the model.

### Properties derived from others

| Class | What it calculates |
|---|---|
| `CombinedProperties` | Products and quotients of other properties, for models without a Helmholtz energy (IF97, tables) |
| `SaturationCurveProperties` | Slope of the vapour pressure, heat of vaporisation and heat capacity along the curve, for pure fluids. `SaturationCurve` has the equation of Clapeyron, `BlendSaturation` overrides it with the derivatives of its fitted curves |
| `Mixtures/HeatOfVaporisation` | The same difference for mixtures, between the dew point and the bubble point |
| `Helmholtz/AcousticVirialCoefficients` | From the usual virial coefficients and their temperature derivatives |

**A new output** needs these places. `Property` gets the member (state properties stand before `MolarMass`, because the constants of a fluid
begin there). `MolarBasis` converts the form per kilogram, `PropertyCatalogue` gives it a name. `HomogeneousState` calculates it, in
`HomogeneousState.Derived.cs` if it combines other properties. If it makes no sense for liquid and vapour together, add it to
`TwoPhaseProperties.NeedsSinglePhase`: both kinds of states ask this method, and what is missing there would be calculated from the density
of the whole fluid, which is wrong. If it needs the heat capacity of the ideal gas, add it to `CaloricProperties`, for cubic equations without
one.

### Fluids and lines that CoolProp does not have

`data/fluids` holds the files of CoolProp only. Fluids from other publications are in `data/added-fluids`, in the same format, with a
block `SOURCE` that the library does not read. Each folder has its own `index.tsv`. `FluidIndex.Read` joins them, so everything that
lists fluids has both.

**Adding a fluid.** Write a JSON file with the published coefficients and run

    dotnet run -c Release --project tools/FluidFiles -- data/added-fluids/<name>.json

It calculates what follows from them: the superancillary equations, the listed states, and ancillary equations and the acentric factor
if they are missing. It works with 31 digits, because the difference between liquid and vapour vanishes at the critical point. It also
prints the critical point that the equation really has. Compare that with the published one: a wrong digit in a coefficient shows there
at once. Then add a line to `index.tsv` and the check values to `PureFluids/AddedFluids.txt`. The names must not contain a comma, because
`FluidsList` is separated by commas. A name with a comma can be an alias.

**Lines of the solid.** `data/solids/melting-and-sublimation.json` is read by `SolidLinesFile` when the first question about a solid is
asked. `SolidLimits` joins these lines with the melting line in the file of the fluid. Only the latter is a limit for states. Water has its
sublimation line in this file only; `IceState` takes it from there. `SublimationLine` consists of parts, as `MeltingLine` does. Where two
parts do not quite meet, a pressure in between has the temperature of the joint.

**Equations with a short range of density.** The equation of nitrogen trifluoride returns falling and negative pressures where others still
describe a dense liquid. `DensitySolver` therefore ends its searches with a narrower one, and `PressureDensityFlash` looks for a colder
fluid when the pressure of a hot one falls with temperature. Fluids for which the first searches succeed are not affected.

### Transport properties

[Where is it calculated?](#where-is-it-calculated) follows the viscosity of ammonia through the code.

**Added models.** `data/transport/nistir-8209.json` and `newer-models.json` contain viscosity, conductivity and surface tension for
fluids of the library, in the format of the fluid files. The second file is preferred. `FluidData.Added` finds the entry by the
canonical name of the fluid; a fluid that the user adds has none. `ModelChoice` is the only place that decides between the fluid's
own model and an added one. The files are read when a model is looked for, so nothing else waits for them. To add a fluid, write an
entry, with the CAS number, and its check values into `AddedViscosities.txt` or `AddedConductivities.txt`; the sweep test finds it
by itself.

**Corresponding states.** `ReferenceFluidModel` scales the contribution of the density. It has two derived classes, which differ in
how they find the state of the reference fluid. `OriginalReferenceFluidModel` does it as CoolProp and is used for the coefficients
in its files. `BlendedReferenceFluidModel` is used for the added models. It is smooth over all densities, looks for a stable state in
cold liquids, and refuses what the method cannot give. `TransportEquations.ViscosityOf` and `ConductivityOf` refuse a value of an added
model that is not positive. The member `reference_models` of a file holds the models of a reference fluid that the
coefficients were fitted with, where they are not those of the fluid itself.

**Surfaces.** `TransportCoverage` tries some states to find out whether an added viscosity is known in the whole range of a table.
If not, the surface has no table for it, because it could not tell where the value is missing.

### Speed

A property takes about as long as an equation of state with some dozen terms, so what counts is how often and how completely
it is evaluated. Seven ideas make the difference. They change how a result is found, never what is accepted as a result:

* **What depends on temperature alone is calculated once.** `EquationOfState.AtTemperature` gives an `EquationAtTemperature`. All
  searches for a density work on this object. Do not call `EquationOfState.PressureAt` in a loop over densities.
* **Terms are summed together.** `SummandTable` holds the terms of an equation of state, or of all components of a mixture. Those
  with the same function of the density are added up once for each temperature. A search for a density then only calculates
  the different functions, four at once. The ideal-gas terms and the ancillary equations are calculated in the same way: `Column`
  arranges their coefficients for it.
* **Components share their sums.** The derivatives of a mixture by mole fractions need the energy of every component and of every
  departure function by itself. `EnergyAtTemperature.PartsAt` calculates each function of the density once and adds it up for all
  of them. `ResidualByAmounts` uses closed formulas for the sums over all mole fractions, so its loops run over the components
  that are asked for and not over all variables of the chain rule.
* **The curves of a mixture are fitted almost without evaluating the equation.** `Isotherm` represents the pressure by Chebyshev series. A
  series is linear in the function that it represents, so `SummandTable.SeriesForFit` keeps the series of each function of the
  density for each interval, and a fit only adds them up with the amplitudes of the temperature. The intervals are the same for
  all temperatures and compositions. Only the singular terms of water and carbon dioxide are evaluated at the points of an interval,
  and `NonAnalyticTerm.SlopesAt` keeps their powers of the density. `ChebyshevSeries.Roots` then finds all maxima and minima. It
  halves an interval until the coefficients decide the question, and divides it at all extrema if they do not.
* **Fast searches are checked, and slow ones wait behind them.** `JointSearch` finds temperature and density at the same time,
  starting from a saturated state, or above the critical pressure from a dense or a thin fluid. A liquid close below the critical
  pressure is found from a colder one, because next to the saturated state its properties change too fast.
  `BoilingEstimate` searches the temperature of a boiling pure fluid with the superancillary functions alone, and the search with
  the equation of state then starts next to the solution.
  For enthalpy and entropy, `SaturationSearch` follows the saturation curve of a pure fluid, and `UniformSearch` finds a single
  phase. Every fast search asks `ResultCheck` whether its result has the wanted properties, is stable and does not boil. If not,
  the thorough search decides, as if the fast one did not exist. The results of thorough searches are checked by the same class,
  and after the last search the inputs are refused. `DirectFlash` does the same for mixtures: it solves the equations of a uniform
  mixture, or those of two phases with both wanted properties, all at once, and `MixtureSolver.SearchThoroughly` waits behind it.
* **A cubic equation is a formula, not a table of terms.** Volumes such as the covolume depend on the composition alone. So
  `MixtureVolume` holds plain numbers and their derivatives, and gives the logarithms with it in closed form. Only the attraction
  needs the general rules of `PowerSeries` and `CompositionSeries`. The boiling temperature of a pure fluid follows from the table
  of the vapour pressure and its slope in a few steps.
* **States are not calculated twice.** A `FlashResult` hands the state that the search ended with to `PureFluidState`. Derivatives
  beyond the usual ones (see `HelmholtzDerivatives`), the two phases of a boiling fluid and the viscosity are calculated when
  they are asked for. A mixture of liquid and vapour needs only enthalpy, entropy and density of its phases, so
  `EquationAtTemperature.EnergiesAt` leaves out all other derivatives. A `PhasePoint` of a blend keeps the `EquationAtTemperature`
  with which its density was found.

The first call of a program takes some tenths of a second. Three quarters of it is the .NET runtime compiling the methods that are
used, the rest is reading data. So `FluidLibraries` reads a list of fluids when the first fluid of its kind is asked for, and code that
every program runs once avoids generic collections of value types and frozen dictionaries, which are compiled anew for each type.

One pair of inputs is not always fast: enthalpy with entropy. Most states take some microseconds, also those of a blend that does
not boil. These need a thorough search:

* **Some boiling blends.** The bubble and dew curves of a blend are functions of pressure, and at one pressure they have different
  temperatures. So `SaturationSearch` cannot follow them. `BlendMixtureSearch` finds most mixtures by their pressure in about 0.1 ms.
  Close to the critical point, with only a trace of one phase, or where two mixtures have the same enthalpy and entropy, it leaves
  the decision to `EnthalpyEntropyFlash`, which calculates 200 points of the curves in 1 to 10 ms.
* **A few dense single phases of a cubic equation**, one to four of 100, are too far from every start of `UniformSearch`. They
  take up to 20 ms.
* **Next to the critical point** nearly every state takes some milliseconds with a cubic equation. Within 1e-7 of the critical
  temperature a few take up to 1 s.

`tools/Benchmark` measures how long it takes to find a state from every pair of inputs and to read its enthalpy. Compare its
numbers before and after a change on the same idle computer.

### From a fluid string to a model

`FluidStringParser` splits a text such as `INCOMP::MEG[0.3]` into the kind of model, the names and the fractions.
`ModelFactory` creates the model from the settings, the fluids and the liquids, and `ModelCache` keeps it. The factory never
changes: a new setting or an added fluid leads to a new factory and an empty cache. `Fluid.Load` without settings has a cache of
its own, `ModelCache.Default`, which no global setting changes. Models with tables are not kept, because they are large, except
those that `PropsSI` uses when `AllowSurfacesInPropsSI` is set. Every kind of model is a `FluidModel`, so `PropsSI` does not know
which one it asks. A state refuses the properties that its model does not have.

`FluidLibraries` holds all fluids that a factory can use, each file read on first use. Predefined mixtures such as
`R410A.mix` are only names for components and fractions. A component with a fraction of 0 is left out.

| Fluid string | Model | Folder |
|---|---|---|
| `Water`, `HEOS::Water` | `PureFluidModel` | `PureFluids` |
| `Propane-SRK`, `Propane-PengRobinson` | `PureFluidModel` with the residual part of a cubic equation (`CubicVariant`). A blend keeps its bubble and dew line. `XiangDeitersVariant` has no such name | `Cubics` |
| `Methane[0.9]&Ethane[0.1]`, `R410A.mix` | `MultiFluidModel` | `Mixtures` |
| `Ammonia[0.3]&Water[0.7]` without other components | `AmmoniaWaterModel` | `Mixtures/AmmoniaWater` |
| `GERG2008::Methane[0.9]&Ethane[0.1]`, `GERG2004::Methane`, `EOSLNG::...` | `GergModel`, `PureGergModel` | `Mixtures/Gerg` |
| `AGA8DETAIL::Methane[0.9]&Ethane[0.1]`, `AGA8GROSS::...` | `Aga8DetailModel`, `Aga8GrossModel`. Gases only | `Mixtures/Aga8` |
| `SRK::Propane`, `PR::Methane[0.9]&Ethane[0.1]` | `CubicModel` | `Cubics` |
| `VTPR::Acetone[0.3]&n-Pentane[0.7]` | `CubicModel`. `Configuration.UnifacFolder` names the folder with its data | `Cubics/Unifac` |
| `PCSAFT::METHANE[0.9]&N-BUTANE[0.1]` | `PcSaftModel` | `PcSaft` |
| `INCOMP::MEG[0.3]`, `INCOMP::MEG-30%`, `INCOMP::DowJ` | `IncompressibleModel` | `Incompressible` |
| `IF97::Water` | `Water97Model` | `Water97` |
| `BOLLENGIER::Water` | `HighPressureWaterModel` | `HighPressureWater` |
| `BICUBIC&HEOS::Water`, `TTSE&SRK::Propane` | `GridTableModel` | `Tables`, its parts in `Tables/Grids` |
| `SVDSBTL&HEOS::CarbonDioxide`, `SVDSBTL&IF97::Water` | `SurfaceModel` | `Tables`, its parts in `Tables/Surfaces` |

### Incompressible liquids

`IncompressibleLiquid` is an entry in the list of 127 liquids. With a concentration it creates an `IncompressibleModel`.
`LiquidEquations` holds the fits at this concentration as functions of temperature alone, and `CaloricCurves` derives
enthalpy and entropy from density and heat capacity. `TemperatureSearch` finds the temperature for the other pairs of
inputs. If the property only rises or only falls in the range of the liquid, Newton's method finds the one solution. Otherwise
it goes the way of the original (`BracketedRoot.BrentOfOriginal`), so that both choose the same of several solutions. Only if
that finds nothing, it searches every part of a curve that bends back.

### Water with IAPWS-IF97

`IndustrialFormulation` selects the region for a pressure and temperature. Regions 1, 2 and 5 are a `GibbsEquation`, region
3 a `NearCriticalEquation`, and region 4 is the `SaturationLine`. Pressure with enthalpy or entropy, and enthalpy with
entropy, start with the published equations for the opposite direction (`BackwardEquation`). All coefficients are read from
`data/water97`. One evaluation of a region takes a few tenths of a microsecond, so `PressureCaloricFlash` calculates the limits of
the range and the second state only where they can make a difference.

### Humid air

Three classes follow each other, and each knows more than the one before:

* `Conditions` is everything that depends on temperature and pressure only: virial coefficients and saturated air.
* `MoistAir` adds the amount of water and calculates all properties, without checks of the range.
* `HumidAirState` is the public state with these checks. `CoolProp.HAPropsSI` is the same with names as text.

`StateFinder` searches the temperature or the humidity ratio for other pairs of inputs: first in the order of the original,
to return the same of several solutions, and then everywhere in the range. Dry air and steam come from the pure
fluids Air and Water. The vapour pressure and the density of liquid water come from `Water97`, and ice from `IceState`.

A single `Conditions` takes several microseconds, so the common searches start close to the solution. `ApproximateAir`, an ideal gas
with constant heat capacities, gives the starting point and the slope, and `EstimatedRoot` then needs about three
evaluations. `DewPoint`, `WetBulb` and, for enthalpy and wet-bulb temperature, `QuickStateFinder` work this way. They only
return a result that is certain to be the only solution. For supersaturated air, next to boiling, and where ice and liquid water
both give a wet-bulb temperature around 0 °C, they return nothing, and the searches of the original decide.

### Mixtures

Behaviour: documents 08, 09 and 10 in `docs/behaviour`.

**For users** a mixture is a `FluidModel` like any other, with a few abilities more:

```csharp
MixtureModel gas = Fluid.LoadMixture(["Methane", "Ethane"], new Composition(0.9, 0.1));   // or
FluidModel same  = Fluid.Load("Methane[0.9]&Ethane[0.1]");

MixtureState state = gas.StateAt(Property.Pressure, 2e6, Property.Temperature, 180);
double? quality  = state.VapourQuality;
Composition? x   = state.Liquid?.Model.Composition;      // liquid and vapour are states of their own
double fugacity  = state.FugacityOf(0);                  // Pa, of methane
double heat      = state.CalculateExcessProperties().MolarEnthalpy;   // J/mol, heat of mixing

PhaseEnvelope envelope = gas.CalculatePhaseEnvelope();
IReadOnlyList<CriticalPoint> critical = gas.FindCriticalPoints();

// Nothing is changed in place. Another composition or parameter is another model:
MixtureModel leaner = gas.WithComposition(new Composition(0.95, 0.05));
MultiFluidModel multiFluid = (MultiFluidModel)gas;
BinaryInteraction pair = multiFluid.InteractionBetween(0, 1);
MultiFluidModel changed = multiFluid.WithInteraction(0, 1, pair with { TemperatureGamma = 1.01 });
```

**For the solvers** a mixture is an `IMixtureEquation`. They know nothing else about the equation, so that one set of solvers
serves all models except PC-SAFT.

* `IMixtureEquation.At(composition)` gives an `IMixtureAtComposition`. What a search needs and depends on the composition alone
  is already calculated there. The ideal-gas part waits until a caloric property is asked for.
* Its `Equation` is an ordinary `EquationOfState` of the layer `Helmholtz`, as if the mixture were one fluid. All properties
  that need no composition derivative come from the same code as for pure fluids. Only fugacity and chemical potential do not:
  those of `HomogeneousState` are for pure fluids.
* `ReducingStateWith` and `ResidualAt` add the derivatives with respect to mole fractions.
* `SolveForDensities` returns all densities at once for equations that can be solved directly, as cubics can.

**One convention for composition derivatives:** all N mole fractions are varied independently. It treats the components
alike, it is the simplest to derive, and the other forms follow from it by a subtraction. `IMixtureEquation` explains it.

**Rules for the solvers:** a result has both properties that were asked for, its phases have equal pressures and fugacities,
and their amounts add up to the mixture. This is checked at the end of every flash. A state that fails is refused with an
exception. Limits of the equations are checked for the result only, never on the way to it. Absent components are left out
before a solver starts.

| Folder | Contents |
|---|---|
| `Mixtures` | Public types, contracts, and the state of a mixture |
| `Mixtures/MultiFluid` | The multi-fluid equation, its data and `MultiFluidModel` |
| `Mixtures/Equilibrium` | `MixtureSolver`: density, stability, phase split, bubble and dew points, all pairs of inputs, envelope, critical points |
| `Mixtures/Equilibrium/Diagram` | Phase diagram of two components at one temperature or pressure |
| `Mixtures/Gerg` | GERG-2004 and GERG-2008: coefficients, `GergModel`. Pure components use `PureFluidModel` where possible |
| `Mixtures/Aga8` | The DETAIL and GROSS equations for natural gas: `Aga8DetailModel`, `Aga8GrossModel` |
| `Mixtures/AmmoniaWater` | `AmmoniaWaterModel`: the equation of IAPWS for ammonia and water |
| `Mixtures/Interactions` | Parameters of the pairs, estimates for unknown pairs, predefined mixtures |
| `Mixtures/Transport` | Viscosity and thermal conductivity of mixtures from the residual entropy |
| `Mixtures/SurfaceTension` | Surface tension of liquid and vapour from the parachors of the components, which are calculated on first use |
| `Mixtures/Dielectric` | Static dielectric constant of mixtures of non-polar fluids from those of the components |
| `Cubics` | SRK, PR and VTPR: `CubicModel`, alpha functions, saturation of pure fluids |
| `PcSaft` | PC-SAFT: `PcSaftModel` with a density search and flash of its own. It shares the public types only |

The models derive from `MixtureModel`, except `Aga8GrossModel`, which has no energies and is a `FluidModel` of its own. All except
`PcSaftModel` keep a `HelmholtzMixture`, which is their equation with a composition and one `MixtureSolver`, instead of sharing it
through deeper inheritance.
`VanDerWaalsMixture` in the unit tests is a small complete example of the contract, with results that can be checked on paper.

`MixtureSolver` passes each pair of inputs to one class in `Mixtures/Equilibrium`:

* `DirectFlash` comes first for pairs of density, energies and pressure, and for temperature with density. `JointUniformSearch`
  finds temperature and density of a uniform mixture together. If this state is not stable, `JointSplit` starts from the phases into which it
  splits, and finds both phases, temperature and pressure together. The result only counts if it is stable. This is enough,
  because no two stable states share these properties (`DirectFlash.IsUnambiguous`). The second law says so, except for pressure with
  internal energy and density with enthalpy, for which no exception was found. Only a pressure and a density can belong to two
  temperatures, so a state that contracts when it is heated does not count there. A temperature with an energy can belong to
  several states, and is left to `PropertyFlash`. Without a certain result, the classes below decide. That happens for about 2 of
  100 boiling mixtures at usual conditions (5 with pressure and density), for a sixth to a half in extreme cold, and for most liquids
  from entropy and internal energy.
* `PhaseEquilibrium` starts from temperature and pressure. `StabilityTest` looks for a phase that would be more stable, and
  `PhaseSplit` finds the two phases from it. The test is thorough, because the original overlooks phases (M1). It takes much
  of the time.
* `StabilitySearch` holds the searches of one test. Most of them end at a phase that is no better than the mixture, so they stop at the trail
  of an earlier search or at a phase that is there already. `FindBetterPhases` follows all others to the end. `FindAnyBetterPhase` and
  `IsStable(PhasePair)` only answer whether there is a better phase. They end at the first one, and they also stop where
  `TrialPoint.StaysAboveZero`, unless a component is so cold that its own liquid may be missing among the starting points. A component of
  which there is only a trace has a tiny slope in the units of `Scale`, but a long way to go, so do not judge by that slope: it was
  tried, and third phases were missed. `StabilityTestTests` compares both kinds of search with each other and with a scan over
  all compositions.
* For temperature and pressure, `PhaseEquilibrium` splits the mixture from the first better phase it meets, not from the best one. The
  two phases found are tested again, and if that fails, `SplitThoroughly` starts from the best phases.
* Fugacities come from the first derivatives by composition, and Newton's method also needs the second ones. They cost little more once
  the equation is evaluated, so multi-fluid equations always return them, and `PartialProperties.WithSecondOrder` uses them.
* `QualityFlash` finds bubble points, dew points and the states between them. `QualityCandidates` solves the equations from
  several starts, and `QualityFlash` chooses the solution that is stable. `PropertyFlash` and `TwoPropertyFlash` search the
  temperature or the pressure for the other pairs. If they find no start, `StableStateSearch` examines the stable states along
  the whole line. `ThreePhaseLine` tells it where three phases exist, so that it does not close in on a jump without end.
* `EquilibriumSolver` solves the equations of equilibrium. A `KnownCondition` tells it whether the temperature or the
  pressure is given, so that both cases share their code. `Continuation` follows two phases to other conditions in small steps.
* `Isotherm` finds the densities for a pressure and tells a real gas or liquid from an artefact of the equation.
* `EnvelopeBuilder`, `CriticalPointSearch` and `Spinodal` follow curves through the phase diagram.
* `PhaseDiagramBuilder` begins at a boiling pure component with a trace of the other one. `TieLineTracer` follows the curve of all pairs of
  phases (`TieLine`), with the coordinate held that changes most (`TieLineCurve`). It knows nothing about stability, because the curve can
  lead through unstable states to further stable ones. `TieLineChecks` cuts out the parts that pass `QualityFlash.IsRealState` and adds
  azeotropes, turning points and critical points.
* The two phases have no names while a curve is followed: at high pressure the vapour can become the denser phase.
* `QualityFlash` first searches as usual. Only if that finds nothing, `FindNearCriticalPoint` follows a state from the other border
  or from further away. Searches that ask for many states use `TryFind`, which gives up before that.
* `SaturatedStateFlash` finds all states with a quality and a density or energy. `QualityLine` follows the line of constant quality
  for it, and `RootSearch.AllAmong` finds the roots between its points. For a mass quality, both change the molar quality until the
  phases have the wanted mass quality. `EnthalpyInternalEnergyFlash` does the same for H+U along the line of constant p/rho.
* `UniformFlash.WithEntropyAndInternalEnergy` follows the line of constant internal energy. It is slow but missed no state in the tests, so S+U
  uses it for an imposed phase and as the last resort. The usual way varies the temperature at constant entropy. It is fast, but the
  internal energy of a liquid hardly changes on this line, so its tolerance must be very small.
* `UniformFlash` can return all solutions of a temperature and an energy. The caller decides which of them exist.
* `DensityApproach` finds a density from one end of the pressure curve with a few points. Only a result that `IsCertain` may replace
  the full examination by `Isotherm` for the mixture itself. Trial phases may use the others too. `DensityApproachTests` compares
  both. Do not conclude from a few slopes that a curve rises steadily: multi-fluid equations have strong ripples between gas and
  liquid. That was tried and gave wrong trial phases.

Reference states of mixtures: `ComponentReference` turns the change of the mixture into one of each component, by its molar mass. Each
model then builds its components with this `CaloricShift`, so everything that is calculated from the ideal parts follows by itself.
`FluidLibraries.MixtureReferences` keeps those of `CoolProp.SetReferenceState`, by backend and by the sorted names
and mole fractions of the components.

**Parameters of pairs.** `BinaryPairLibrary.Shipped` consists of `mixture_binary_pairs.json` of CoolProp and `added_binary_pairs.json`.
`InteractionLibrary.Newer` also replaces the pairs in `newer_binary_pairs.json`; `MixtureOptions.UseNewerInteractions` selects it.
`EstimatedInteraction` selects a rule for unknown pairs, and its result carries `BinaryInteraction.Estimate`. `PredefinedMixtures` reads
`predefined_mixtures.json` of CoolProp and `added_predefined_mixtures.json`.

`ReferenceComparison` reads `added_binary_pairs.json` too, so a new pair is not reported as a difference. Entries with `tier` are
less exact than the others.

**Transport properties of mixtures.** `HelmholtzMixture` gets an `IMixtureTransport`, or null if the model has no transport properties. There are three: `MixtureTransport` is the
estimate of CoolProp, `EntropyScaling` is the published method, and `AmmoniaWaterTransport` combines the latter with a correlation for the
liquid. They see a state as `MixtureTransportState`, which is always one phase.

* `EntropyScaling` adds a dilute gas (`DiluteGasMixture`), a residual part (`EntropyPolynomial`) and `MixtureCriticalEnhancement`. The last one
  uses the equations of `Transport/CriticalEnhancement`, with averages of the parameters.
* `EntropyScalingFluid` is a component. It looks up its parameters only when they are needed, so an absent component may have none.
* `EntropyCurve.HighestEntropy` says up to where a curve is known. `EntropyScaling` refuses a state when the sum of the doubts is above 20 %.
  The enhancement of the conductivity needs a viscosity too, but only a rough one, so it uses `EntropyCurve.StraightAt` and is never refused.

Data: `transport/entropy-scaling-viscosity.json`, `transport/entropy-scaling-conductivity.json` and
`transport/ammonia-water-conductivity.json`. To add a fluid, add an entry with its REFPROP name to the first two. `highest_entropy` is not
from the publications; the notes in the files say how it was calculated.

`BoilingLine` gives the derivatives along a bubble or dew line, for example `d(P)/d(T)|sigma`.

**Ammonia and water have an equation of their own**, which the original lacks. `MostAccurateMixture` chooses it if there are no
other components and nobody replaced the equation of one of them. It needs an `IMixtureEquation` of its own, because its
composition dependence is another one, and it contains an older equation of ammonia that must not be exchanged.
[DIFFERENCES.md](DIFFERENCES.md) says in section 6 how good it is and where it ends.

**Natural gas:**

* `Mixtures/Aga8`: `DetailEquation` is an `IMixtureEquation` like that of GERG, so states, input pairs and derivatives come from
  `HelmholtzMixture`. The equation is written in density and temperature instead of reduced variables, therefore the reducing density
  and temperature are only scales. `GrossGas` and `GrossIsotherm` are apart: that equation has no enthalpy.
* `Aga8GasTest` asks GERG-2008 whether there is a gas. It is created only for calls without an imposed phase. Its limits come from the
  critical points of all pairs. Check them again if the parameters of GERG-2008 change.
* `IsothermalExpansion` tells liquid from gas in a dense mixture without its critical point. `Supercompressibility` and `Aga8GasTest`
  use it.
* `GergTables`: an edition can start from another one and replace some pairs. EOS-LNG does it with `data/gerg/eos_lng.json`.
* `Combustion` is above `Data` and `Helmholtz` and below `GasQuality`. It uses ideal-gas heat capacities of the general library,
  whatever the model of the mixture is. So all models have the same heating value, also fluids with a replaced equation ("Methane-SRK").
* `Api/FuelGasOutputs` has outputs that are not in `PropertyCatalogue`. `RequestedOutput.IsConstantOfFluid` tells which outputs need no
  state.

**PC-SAFT has solvers of its own.** Its equation is a function of the number of molecules in a volume and of the space that they
fill, not of tau and delta, and it has no reducing state that could depend on the composition. It would be no natural
`IMixtureEquation`. Its solutions of salts also need what no other mixture does: ions that never evaporate. So classes with the
same task, such as `StabilityTest`, exist in `Mixtures/Equilibrium` and in `PcSaft/Equilibrium`. They have the same name on
purpose, and no file uses both.

The equation is split in two for speed. `SegmentChains` holds everything that depends on temperature and composition, and
`SegmentMixture` adds the density. An `Isotherm` keeps one `SegmentChains` for all its densities. It leaves out the points of a gas
that is nearly ideal, and an `IsothermBranch` searches its turning points only when they are needed. `PureSaturation` starts from
the points of the isotherm and changes both densities at once. `PureBoilingPoint` follows the slope of the vapour pressure to the
boiling temperature. Both give up rather than return a doubtful result, and then `PureSaturation` and `PureFlash` search between
limits.

### Tables

Behaviour: sections 4 (grids) and 5 (surfaces) of document 09 in `docs/behaviour`. Document 05 has the names of the options.

A table is a `FluidModel` made from another one. It is not as exact as the equations. Only surfaces are clearly faster: for water,
R134a and n-propane they take about 1 µs for one phase and 0.3 µs for a boiling fluid, where the equations take 0.6 to 7 µs. With
temperature and density of one phase the equations are as fast or faster. Grids are mostly slower than the equations of a pure fluid,
see [GRID-SEARCH.md](GRID-SEARCH.md). They are here because the original has them.

```csharp
FluidModel water = Fluid.Load("BICUBIC&HEOS::Water");
FluidModel fine  = Fluid.Load("""TTSE&HEOS::Water?{"grid":{"Nx":400,"Ny":300}}""");   // or, without text:
FluidModel same  = GridTableModel.Create(
    Fluid.Load("Water"), TableInterpolation.TaylorSeries, new GridTableOptions { ColumnCount = 400, RowCount = 300 });
FluidModel co2   = SurfaceModel.Create(Fluid.Load("CarbonDioxide"));
```

Each table is calculated when a state needs it for the first time (`Lazy`), which takes from a second to a minute. So keep the
model. Many threads work on it, but every point is calculated independently of the others, so the result does not depend on
their number. After that nothing changes any more, and all threads can share the model.

| | Grids: `GridTableModel` | Surfaces: `SurfaceModel` |
|---|---|---|
| Fluid string | `BICUBIC&...`, `TTSE&...` | `SVDSBTL&...` |
| What is stored | Values and derivatives at points of enthalpy or temperature, and pressure (`UniformTable`), and the saturation curve (`SaturationTable`) | Values in regions between exact borders such as the saturation curve, decomposed into products of curves (`DecomposedTable`) |
| Finding a state | `GridStateFinder` decides whether the fluid boils, `PositionChoice` and `GridSearch` find the cell, and `SaturationCheck` examines the result | `SurfaceStateFinder` asks for the saturated state, then `Surface` finds the region |
| Next to the critical point | Large errors, or a refusal | `CriticalPatch` uses the equations |
| Derivatives, heat capacities | Yes | No, except in the critical patch |

* Points on different sides of the saturation curve must never be mixed. The search in a grid therefore knows on which
  `FluidSide` a state is, and uses the nearest cell of that side if that of the state itself is cut by the curve.
  [GRID-SEARCH.md](GRID-SEARCH.md) lists its steps, its checks, and where its numbers come from.
* Both models have `Source`, `Options` and `Prepare()`, which calculates all tables at once. Only grids accept an imposed phase:
  surfaces end at the saturation curve and contain no superheated liquid or supercooled gas.
* `IGridInterpolation` is what distinguishes BICUBIC from TTSE. Everything else is the same code.
* Tables stay in memory. They are only written to files if the user names a folder: `Configuration.TableFolder`, or an
  argument of `Create`. `TableFile` is the format of both. A file contains what it was
  calculated from and a checksum. If anything does not fit, the tables are calculated again. A folder that cannot be used is refused at once, with an
  `InvalidTableOptionsException`. If a file cannot be written later, the finished table is used all the same.
* `PropsSI` refuses fluid strings with tables, as the original does, because it is not made for speed. The setting
  `AllowSurfacesInPropsSI` permits them for surfaces.
* `IsolineEstimate` estimates a pressure or density from the neighbouring columns of a grid. `GridSearch` uses it to choose between
  solutions next to the critical point.
* `TableFile` repeats the replacement of a file for 0.6 s, because another program, such as a virus scanner, can have it open for a
  moment.

## Rules for readable code

1. **Names say what a thing is.** `reducedDensity`, not `del`. Inside a formula the symbol of the publication is fine
   (`tau`, `delta`) when the summary of the class introduces it.
2. **One idea per class, one step per method.** A method that needs a comment for each block should be several methods.
   Aim for methods below about 40 lines and files below about 400.
3. **Comments explain why**: the publication an equation comes from, the reason for a tolerance, a trap. They do not
   repeat the code. Every correlation names its source.
4. **Units are part of the documentation.** Everything is SI. Internally amounts are molar. A mass-based name starts
   with `Mass`, a molar one with `Molar`.
5. **Numbers with a meaning have a name.** Tolerances and iteration limits are named constants beside their use. A
   tolerance that comes from the 16 digits of a `double` is written as a multiple of `DoublePrecision.MachineEpsilon`.
6. **Tables are data.** Long coefficient lists live in JSON under `data`, not in code.
7. **Failures are exceptions with a helpful sentence**: which input, which value, which limit. A calculation never
   returns NaN or infinity to signal failure. Only `CoolProp.TryPropsSI` offers a non-throwing form. The sentence reads the
   same on every computer: the exceptions take an `InvariantText`, which writes 0.5 and never 0,5.
8. **Prefer plain C#**: records, pattern matching, small static functions. No reflection, no service locators and
   no inheritance deeper than two levels.
9. **Private fields** start with an underscore, private static ones with `s_`. Constants are written like properties,
   also inside a method.
10. **Public types are in the namespace `CoolPropSharp`**, whatever their folder is, so that a program needs one `using`
    directive. Internal types are in the namespace of their folder. The subfolders of `Cubics` share
    `CoolPropSharp.Cubics`.

### What the build checks

The build checks the part of these rules that a tool can check, and a warning stops it. `Directory.Build.props` turns the
analysis on for the library, the tests and the tools. `.editorconfig` lists the rules, and gives the reason for each one
that is turned off. The build refuses:

* names against rule 9, and a namespace with braces;
* `using` directives, private members and assigned values that nothing uses;
* spaces, indentation and line breaks that differ from the rest of the code. `dotnet format CoolPropSharp.slnx whitespace`
  corrects them by itself;
* a mix of `&&` and `||` without brackets;
* a public method of the library that uses an argument without refusing `null`;
* what the quality rules that Microsoft recommends for .NET find, for example a text that is compared or formatted
  differently on a computer with another language.

Everything else in `.editorconfig` is the habit of this code, which an editor offers and the build does not demand: `=>`
for a member with one expression, a written-out type except where the right side names it, and formulas without brackets
that arithmetic does not need.

## Same numbers as the original

`tools/ReferenceComparison` runs both libraries on the same inputs and reports relative differences. Three rules apply:

* A difference is a mistake of ours until proven otherwise.
* We deviate only from a *proven* defect: one shown by a published reference value, a thermodynamic identity or a
  finite-difference check. Each deviation is listed in `docs/DIFFERENCES.md` with its proof and has a test.
* Where the original iterates to a tolerance, we may iterate further. Agreement is then limited by the original.

The tool has seventeen suites. `--help` describes them:

| Suites | What is compared |
|---|---|
| constants, states, pairs, derivatives, transport, interface | The functions that take text, with all pairs of inputs |
| phases | Imposed phases with every pair of inputs |
| settings | The four options of `PureFluidOptions` that the original has too, and reference states |
| low-level | Fugacity, chemical potential, splined density, ancillary equations and others that `PropsSI` does not offer |
| liquids | All 127 incompressible liquids, with both kinds of fits |
| water | `IF97::Water` and `BOLLENGIER::Water` |
| humid-air | `HAPropsSI`: all properties, the state from every pair of inputs, and states without checks of the range |
| mixtures | Mixtures of one phase: 840 pairs, natural gases, all predefined mixtures, GERG-2004 and GERG-2008. Not the pairs that only this library has (`MixtureSuite`), and viscosity and conductivity only for the multi-fluid equations |
| mixture-equilibrium | States of one or two phases, also of SRK and PR, and the slope of bubble and dew lines |
| cubics | Pure fluids with SRK and PR |
| pc-saft | `PCSAFT::`: pure substances, mixtures and solutions of salts |
| tables | BICUBIC, TTSE and SVDSBTL for all pure fluids, with small tables. The usual size for water, R410A, methane and n-propane |

Each suite covers only its own kind of fluid (`Suite.Covers`). For mixtures, the fluid is the first component.

The states are chosen at random, but a `--seed` always leads to the same ones. One run only finds the errors that its
states happen to meet, so nothing counts as finished before several seeds have passed. Every error that is found becomes
a unit test. The work can be divided among processes with `--shard`.

A corrected number in our data would change every property of the fluid, and then nobody could see other errors of ours there. So
before it compares, the tool gives our library the numbers of the original back. `Libraries/CorrectedNumber.cs` lists them, and
`Libraries/LibraryWithOriginalNumbers.cs` puts them into a copy of the library in memory. The files and the library itself stay as they
are. The tests of the library check the corrected numbers. Whoever corrects another number in `data` must add it to this list. The
tool stops with exit code 4 if our data do not have a number that the list expects. The corrected viscosity of helium from 100 to 110 K
is code and not a number, so it has a rule of its own (`Judging/HeliumViscosity.cs`).

`Judging/Judge.cs` explains each difference: by a known defect of the original, by its limited accuracy, or not at all,
which is a failure. A `DefectRule` recognises a known defect. It is only an excuse if our value is confirmed in another
way. Otherwise the case is counted as unchecked at the end of the report, and so is a value where the last digit of an
input decides whether the original gives one at all. IF97, humid air, tables and the models for mixtures have judges of
their own (`Suite.Judge`), because the general one describes states by temperature and density. If a search has several
solutions, the original must be shown to be wrong or undecided before another one is accepted. `TablesJudge` compares tables
with the equations behind them, and it asks the tables of the original for our state in the variables of the table, where
nothing has to be searched for. Our own tables must agree with our answer in the same way, or the state must be exactly that of
the equations. So an error of our search shows even where the original is wrong as well. If only the original has the right state,
nothing excuses us, except beside the critical point, where no small table is right (`GridCriticalStates`). Such values count as
unchecked. The rules of `TablesJudge` are ordered lists of named reasons (`TableExcuse`), each with the largest error of
ours that it accepts. What none of them accepts is a failure, and `--report` tells how often each one was used. A run also fails if
clearly more values than usual are unchecked (`Suite.LargestShareUnchecked`), because an error can hide among them. For two phases,
`MixtureEquilibriumJudge` and `PcSaftJudge` calculate pressures, fugacities and the material balance of our result with the
equation of the original. The verdict "addition" counts questions for which only our library has a model. It
is recognised by the message of the original (`Judging/AddedModels.cs`). For tables, our value must agree with our own equations
within 5 %. Next to the critical point coarse grids are worse. Such values count as unchecked (`AddedModelsInTables`).

`--self-test` checks the judges: it disturbs a library with errors on purpose and counts how many of them are found. For tables this is our own library,
because so many states of the original are wrong beside the saturation curve that nothing would show there. Only states where
the original has our undisturbed answer count, and none of the errors may be taken for agreement.

## Unit tests

`tests/CoolPropSharp.Tests` never uses the original. `RoundTripTests` takes states of all fluids and finds them again from
every pair of their properties, which needs no reference values. The `Corrected...DefectTests` prove the deviations from
the original, and `RecordedStateTests` keeps the states that were wrong once.

Every block of C# in the [README](../README.md) of the project and in the [user guide](USER-GUIDE.md) is a test in the folder `Documentation`.
It compiles the code and compares the results in its comments. To change an example, change the test first and copy its region into the
document. If they differ, a test shows the right text.

## Data

`data` holds the coefficient files of CoolProp 8.1.0 (MIT licence). `data/NOTICE.md` names those with corrected numbers. The build packs the folder
into one compressed resource inside the library, so there are no loose files to deploy.

The folders `transport`, `water97`, `highpressurewater` and `gerg`, and the files `cubics/saturation_of_cubics.json` and
`pcsaft/universal-constants.json` are new: the original has these coefficients in its source code. The original
does not have the coefficients of these files at all:

* `mixtures`: `ammonia_water.json`, `added_binary_pairs.json`, `added_departure_functions.json`, `newer_binary_pairs.json`,
  `added_predefined_mixtures.json`, `dipole-moments.json`, `surface-tension-pairs.json`.
* `transport`: `nistir-8209.json`, `newer-models.json`, `entropy-scaling-viscosity.json`, `entropy-scaling-conductivity.json`,
  `ammonia-water-conductivity.json`.
* The folders `added-fluids`, `solids`, `dielectric`, `aga8` and `combustion`, and `gerg/eos_lng.json`.

Corrections to the data are never made silently in the files. They are listed in `docs/DIFFERENCES.md`.
