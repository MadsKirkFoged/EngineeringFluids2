# User guide

This guide shows how to calculate properties of fluids with CoolPropSharp. It is sorted by task. You need to know C#, but you do not need to
know CoolProp or the code of this library. The [README](../README.md#use-it-in-your-project) says how to add the library to your project.

Every example works on its own, with the line `using CoolPropSharp;` at the top of the file. A comment behind a line of code is its result.
A test compiles all examples and checks these results.

To write less, add `using P = CoolPropSharp.Property;` and use `P` instead of `Property`.

## Contents

* Basics: [A first state](#a-first-state), [Which model for which task](#which-model-for-which-task),
  [One-line calls: PropsSI](#one-line-calls-propssi), [From CoolProp to this library](#from-coolprop-to-this-library),
  [Units and reference states](#units-and-reference-states), [Which properties there are](#which-properties-there-are)
* States: [Which two properties define a state](#which-two-properties-define-a-state),
  [Liquid, vapour and boiling fluids](#liquid-vapour-and-boiling-fluids), [Imposing a phase](#imposing-a-phase), [Derivatives](#derivatives)
* Mixtures and cycles: [Mixtures and refrigerant blends](#mixtures-and-refrigerant-blends),
  [Example: a heat pump with propane](#example-a-heat-pump-with-propane)
* Other kinds of fluids: [Humid air](#humid-air), [Brines and heat transfer fluids](#brines-and-heat-transfer-fluids),
  [Water and steam with IF97](#water-and-steam-with-if97), [Cubic equations and PC-SAFT](#cubic-equations-and-pc-saft),
  [Natural gas and heating values](#natural-gas-and-heating-values)
* More properties: [Viscosity, conductivity and surface tension](#viscosity-conductivity-and-surface-tension),
  [Exergy and choked flow](#exergy-and-choked-flow),
  [Melting, sublimation and the range of the equations](#melting-sublimation-and-the-range-of-the-equations)
* Working with the library: [Settings](#settings), [Your own fluids](#your-own-fluids), [Errors](#errors),
  [Speed, threads and tables](#speed-threads-and-tables), [How accurate the results are](#how-accurate-the-results-are)

## A first state

There are two kinds of objects:

* A `FluidModel` is a fluid with its equations. Create it once and reuse it.
* A `FluidState` is the fluid at one condition. The model finds it from two known properties, in any order.

<!-- example: FirstState -->
```csharp
FluidModel water = Fluid.Load("Water");
FluidState state = water.StateAt(Property.Temperature, 298.15, Property.Pressure, 101_325);

double density = state.MassDensity; // 997.048 kg/m3
double enthalpy = state.MassEnthalpy; // 104920 J/kg
double viscosity = state.Viscosity; // 8.900e-4 Pa s
double prandtl = state[Property.PrandtlNumber]; // 6.136
Phase phase = state.Phase; // Liquid
```

The common properties are members of the state. All others are read with `state[Property.…]`.

Nothing changes after it was created. For another temperature, ask the model for another state. The old state stays valid.

## Which model for which task

The text for `Fluid.Load` names the fluid. A word in front of it, with two colons, selects another kind of equations. Upper and lower case
matter: `"R134a"`, not `"r134a"`. A fluid name in capitals, such as `"R134A"`, always works.

| Task | Text | Remarks |
|---|---|---|
| Pure fluid, best accuracy | `"R134a"`, `"Propane"`, `"R290"` | Reference equations. Start here |
| Refrigerant blend | `"R454C.mix"`, `"R32[0.7]&R125[0.3]"` | Mole fractions. Knows the compositions of liquid and vapour |
| Air, R404A, R407C, R410A, R507A, SES36 as one fluid | `"Air"`, `"R410A"` | Much faster than the mixture, but only for this composition |
| Any other mixture | `"Methane[0.9]&Ethane[0.1]"` | Mole fractions. Needs parameters for every pair of fluids |
| Ammonia with water | `"Ammonia[0.3]&Water[0.7]"` | Gets an equation of its own |
| Brine, glycol, thermal oil | `"INCOMP::MEG[0.3]"` | Liquid only |
| Humid air | the class `HumidAirState` | See [Humid air](#humid-air) |
| Steam power plant, according to the standard | `"IF97::Water"` | Faster and a little less accurate than `"Water"` |
| Liquid water above 100 MPa | `"BOLLENGIER::Water"` | Up to 2300 MPa, from temperature and pressure only |
| Natural gas, according to a standard | `"GERG2008::…"`, `"AGA8DETAIL::…"`, `"EOSLNG::…"` | See [Natural gas](#natural-gas-and-heating-values) |
| Substance without a reference equation | `"PR::…"`, `"SRK::…"` | Cubic equations. Densities of liquids are poor |
| Phase equilibrium of polar substances, or of salts in water | `"PCSAFT::…"` | No enthalpy and no entropy |
| Many millions of states of one pure fluid | `"SVDSBTL&HEOS::R134a"` | Tables. See [Speed](#speed-threads-and-tables) |

Cubic equations are not faster than the reference equations here. Use them only if there is nothing better, or for a comparison.

If a fluid has two isomers, write which one you mean: `"R1234ze(E)"` or `"R1234ze(Z)"`.

## One-line calls: PropsSI

The class `CoolProp` has the functions that you may know from CoolProp in Python or Excel, with the same names, arguments and results.

<!-- example: OneLineCalls -->
```csharp
double density = CoolProp.PropsSI("D", "T", 298.15, "P", 101_325, "Water"); // 997.048 kg/m3
double boiling = CoolProp.PropsSI("T", "P", 101_325, "Q", 0, "Water"); // 373.124 K
double critical = CoolProp.Props1SI("Water", "Tcrit"); // 647.096 K
string phase = CoolProp.PhaseSI("T", 298.15, "P", 101_325, "Water"); // liquid

// Several properties at several states: one row for each state, one column for each property.
double?[,] table = CoolProp.PropsSImulti(["D", "Cpmass"], "T", [280, 320], "P", [1e5, 1e5], "Water");
double? heatCapacityAt320 = table[1, 1]; // 4180.54 J/(kg K)
```

These functions remember the model of each text, so repeated calls are fast. But every call searches the state again. If you need more than
one property of a state, a `FluidState` is faster.

## From CoolProp to this library

If you know the high-level interface, only a few names change:

| CoolProp in Python | Here |
|---|---|
| `PropsSI("D", "T", 300, "P", 1e5, "Water")` | `CoolProp.PropsSI("D", "T", 300, "P", 1e5, "Water")` |
| `PropsSI("Tcrit", "Water")` | `CoolProp.Props1SI("Water", "Tcrit")` |
| `PropsSI` with lists | `CoolProp.PropsSImulti` |
| `PhaseSI`, `HAPropsSI` | `CoolProp.PhaseSI`, `CoolProp.HAPropsSI` |
| `set_reference_state("R134a", "ASHRAE")` | `CoolProp.SetReferenceState("R134a", "ASHRAE")` |
| `get_global_param_string("FluidsList")` | `Fluid.Names` |
| `get_fluid_param_string("Water", "aliases")` | `Fluid.Load("Water").Description.Aliases` |
| `get_parameter_information(…)` | `CoolProp.DescribeProperty("D")` |
| `set_config_bool(…)` | `CoolProp.Configuration`, see [Settings](#settings) |
| infinity as the result of an error | an exception, see [Errors](#errors) |

The low-level interface, the class AbstractState, is replaced by models and states:

<!-- example: AbstractStateInSharp -->
```csharp
// Python: AS = CoolProp.AbstractState("HEOS", "R134a")
FluidModel r134a = Fluid.Load("R134a");

// Python: AS.update(CoolProp.PT_INPUTS, 1e6, 330)
FluidState hot = r134a.StateAt(Property.Pressure, 1e6, Property.Temperature, 330);

// Python: AS.hmass(), AS.first_partial_deriv(CoolProp.iHmass, CoolProp.iP, CoolProp.iT)
double enthalpy = hot.MassEnthalpy; // 438202 J/kg
double slope = hot.PartialDerivative(Property.MassEnthalpy, Property.Pressure, Property.Temperature); // -0.01869 J/(kg Pa)

// Python would call update again. Here you get a second state, and the first one stays as it is.
FluidState cold = r134a.StateAt(Property.Pressure, 1e6, Property.Temperature, 280);
double released = hot.MassEnthalpy - cold.MassEnthalpy; // 228814 J/kg
```

| CoolProp, low level | Here |
|---|---|
| `AS = AbstractState("HEOS", "Water")` | `Fluid.Load("Water")` |
| `AS = AbstractState("PR", "Propane")` | `Fluid.Load("PR::Propane")` |
| `AS = AbstractState("HEOS", "Methane&Ethane")` and `AS.set_mole_fractions([0.9, 0.1])` | `Fluid.LoadMixture(["Methane", "Ethane"], new Composition(0.9, 0.1))` |
| `AS.update(PQ_INPUTS, p, Q)` | `model.StateAt(Property.Pressure, p, Property.MolarQuality, Q)` |
| `AS.update(DmassT_INPUTS, rho, T)` | `model.StateAt(Property.MassDensity, rho, Property.Temperature, T)` |
| `AS.specify_phase(iphase_liquid)` | the last argument of `StateAt`: `Phase.Liquid` |
| `AS.update_with_guesses(…)` | `PureFluidModel.StateNear` |
| `AS.T()`, `AS.p()`, `AS.rhomass()` | `state.Temperature`, `state.Pressure`, `state.MassDensity` |
| `AS.Q()`, `AS.phase()` | `state.VapourQuality` (null for a single phase), `state.Phase` |
| `AS.keyed_output(iCpmass)` | `state[Property.MassIsobaricHeatCapacity]` |
| `AS.T_critical()`, `AS.Ttriple()` | `model.Constant(Property.CriticalTemperature)`, `model.Constant(Property.TriplePointTemperature)` |
| `AS.first_partial_deriv(iHmass, iT, iP)` | `state.PartialDerivative(Property.MassEnthalpy, Property.Temperature, Property.Pressure)` |
| `AS.first_saturation_deriv(iP, iT)` | `state.SaturationDerivative(Property.Pressure, Property.Temperature)` |
| `AS.first_two_phase_deriv(…)`, `AS.first_two_phase_deriv_splined(…)` | `PureFluidState.TwoPhaseDerivative`, `PureFluidState.SplinedDensity` |
| `AS.mole_fractions_liquid()` | `state.Liquid.Model.Composition`, for a mixture |
| `AS.fugacity(i)`, `AS.fugacity_coefficient(i)` | `MixtureState.FugacityOf`, `MixtureState.FugacityCoefficientOf` |
| `AS.build_phase_envelope("")` | `MixtureModel.CalculatePhaseEnvelope` |
| `AS.all_critical_points()` | `MixtureModel.FindCriticalPoints` |
| `AS.set_binary_interaction_double(…)` | `MultiFluidModel.WithInteraction`, which returns a changed model |
| `apply_simple_mixing_rule(…)` | `MixtureOptions.EstimateForUnknownPairs` |
| `AS.saturation_ancillary(…)`, `AS.melting_line(…)` | `PureFluidModel.SaturationAncillary`, `PureFluidModel.MeltingTemperatureAt` |
| `add_fluids_as_JSON(…)` | `CoolProp.AddFluids` |

Two more things are different:

* CoolProp has one object that you update again and again. Here you get a new object for each state. That costs little time.
* `CoolProp.PropsSI` refuses the text of a table such as `"BICUBIC&HEOS::Water"`, as the original does. Create the model with `Fluid.Load`
  and keep it.

REFPROP cannot be called from this library.

## Units and reference states

All values are in SI units without prefixes: K, Pa, J, kg, mol, m³, s, W. A temperature is never in °C and a pressure never in bar. Names
that begin with `Mass` are per kilogram, names that begin with `Molar` are per mole. A vapour quality, a mole fraction and a relative
humidity are between 0 and 1.

**The zero of enthalpy and entropy is a convention.** Only differences have a meaning. So two programs can give different enthalpies although
both are right. This library has the zeros of CoolProp:

* Nearly all fluids with an R number, and also propane, propylene, butane, isobutane and carbon dioxide: 200 kJ/kg and 1 kJ/(kg·K) for the
  boiling liquid at 0 °C. This is the convention of the International Institute of Refrigeration, IIR.
* Most others, for example methane, ethane, pentane, ethanol, hydrogen and air: zero for the boiling liquid at 101325 Pa.
* Water: zero for the internal energy and the entropy of the liquid at the triple point.
* Ammonia, nitrogen, oxygen, argon and a few others have a zero of their own. Boiling ammonia at 0 °C has about 346 kJ/kg.
* A mixture takes the zeros of its components. So boiling `"R454C.mix"` at 0 °C has 205.9 kJ/kg and not 200.

If you compare with other tables, or with several fluids, set the reference state yourself:

| Reference state | Zero | Name for `CoolProp.SetReferenceState` |
|---|---|---|
| `ReferenceState.Iir` | 200 kJ/kg and 1 kJ/(kg·K) for the boiling liquid at 0 °C | `"IIR"` |
| `ReferenceState.Ashrae` | Boiling liquid at −40 °C | `"ASHRAE"` |
| `ReferenceState.NormalBoilingPoint` | Boiling liquid at 101325 Pa | `"NBP"` |
| `ReferenceState.Custom` | Any state, with values that you choose | |
| `ReferenceState.Default` | As in the list above | `"DEF"` |

<!-- example: ReferenceStates -->
```csharp
PureFluidModel propane = Fluid.LoadPure("Propane");
double usual = propane.StateAt(Property.Temperature, 273.15, Property.MolarQuality, 0).MassEnthalpy; // 200000 J/kg

// One model with another zero:
PureFluidModel ashrae = propane.WithReferenceState(ReferenceState.Ashrae);
double other = ashrae.StateAt(Property.Temperature, 273.15, Property.MolarQuality, 0).MassEnthalpy; // 94877 J/kg

// For all later calls of PropsSI in the whole program:
CoolProp.SetReferenceState("Propane", "ASHRAE");
double same = CoolProp.PropsSI("H", "T", 273.15, "Q", 0, "Propane"); // 94877 J/kg
CoolProp.SetReferenceState("Propane", "DEF");
```

The fluid must have a boiling liquid at the reference state. So `"IIR"` is refused for water, whose triple point is at 273.16 K. Mixtures
have a reference state too: `MixtureModel.WithReferenceState`.

## Which properties there are

The enumeration `Property` has them all, and its comments name the units. This is an overview:

| Topic | Names in `Property` |
|---|---|
| State | `Temperature`, `Pressure`, `MassDensity`, `MolarDensity`, `MolarQuality`, `MassQuality` |
| Energies | `MassEnthalpy`, `MassEntropy`, `MassInternalEnergy`, `MassGibbsEnergy`, `MassHelmholtzEnergy`, and all with `Molar` |
| Heat capacities | `MassIsobaricHeatCapacity` (cp), `MassIsochoricHeatCapacity` (cv), `HeatCapacityRatio` |
| Compression and expansion | `SpeedOfSound`, `CompressibilityFactor` (Z), `IsothermalCompressibility`, `IsobaricExpansionCoefficient`, `IsentropicExpansionCoefficient`, `JouleThomsonCoefficient` |
| Boiling | `MassHeatOfVaporisation`, `SaturationPressureSlope`, `MassSaturationHeatCapacity` |
| Transport | `Viscosity`, `ThermalConductivity`, `PrandtlNumber`, `KinematicViscosity`, `ThermalDiffusivity`, `SurfaceTension` |
| Ideal gas, and the difference from it | names that begin with `IdealGas` and `Residual` |
| Virial coefficients | `SecondVirialCoefficient` and more |
| Electrical | `DielectricConstant`, for water and some non-polar fluids |
| Constants of the fluid | `MolarMass`, `CriticalTemperature`, `CriticalPressure`, `TriplePointTemperature`, `AcentricFactor`, `GlobalWarmingPotential100`, `OzoneDepletionPotential` |

With code you get all of them, and the meaning of the short names of `PropsSI`:

<!-- example: ListOfProperties -->
```csharp
Property[] all = Enum.GetValues<Property>();
int count = all.Length; // 130

// The names for PropsSI, and what one of them means:
IReadOnlyList<string> names = CoolProp.PropertyNames;
PropertyDescription description = CoolProp.DescribeProperty("L");
string meaning = description.Meaning; // Thermal conductivity
string units = description.Units; // W/m/K
Property inStates = description.Property; // ThermalConductivity
```

Constants do not need a state. `FluidModel.Description` has other names, identifiers and the publications behind the equations, as short names
of author, journal and year.

<!-- example: ConstantsOfAFluid -->
```csharp
FluidModel r32 = Fluid.Load("R32");
double criticalPressure = r32.Constant(Property.CriticalPressure); // 5782645 Pa
double warming = r32.Constant(Property.GlobalWarmingPotential100); // 675
double molarMass = r32.MolarMass; // 0.052024 kg/mol
string? cas = r32.Description.CasNumber; // 75-10-5
string? publication = r32.Description.References.EquationOfState; // TillnerRoth-JPCRD-1997

// All fluids that you can load by name:
int count = Fluid.Names.Count; // 148
```

The global warming potentials are from the data of CoolProp and older than the latest report of the IPCC. Check them before you use them in
a document. Not every model has every property. If one is missing, you get a `PropertyNotAvailableException`.

## Which two properties define a state

`FluidModel.StateAt` accepts two different ones of temperature, pressure, density, enthalpy, entropy, internal energy and vapour quality. Not
every model knows every pair:

| Model | Pairs of inputs |
|---|---|
| Pure fluids, and blends as one fluid such as `"R410A"` | All, except internal energy with enthalpy or entropy. Blends: temperature only with the qualities 0 and 1 |
| Mixtures of all kinds, except PC-SAFT | All. Internal energy with enthalpy mostly belongs to several states |
| AGA 8 | DETAIL: as mixtures, but no quality. GROSS: temperature with pressure or density |
| Cubic equations for one fluid | As pure fluids, but not temperature with enthalpy |
| IF97 | Pressure with temperature, enthalpy, entropy or quality; enthalpy with entropy; temperature with quality |
| `"BOLLENGIER::Water"` | Temperature with pressure |
| Incompressible liquids | Pressure with temperature, density, enthalpy or entropy |
| PC-SAFT | Temperature with pressure or density; quality with temperature or pressure |
| Tables `"BICUBIC&…"` and `"TTSE&…"` | Pressure with all others; temperature with density, entropy or quality |
| Tables `"SVDSBTL&…"` | Pressure with temperature, enthalpy, entropy or quality; temperature with density or quality |

Pressure with enthalpy and pressure with entropy are what most cycles need:

<!-- example: OtherInputs -->
```csharp
FluidModel ammonia = Fluid.Load("Ammonia");

FluidState inlet = ammonia.StateAt(Property.Pressure, 2e5, Property.Temperature, 260);

// Compression without losses: the pressure rises and the entropy stays the same.
FluidState outlet = ammonia.StateAt(Property.Pressure, 10e5, Property.MassEntropy, inlet.MassEntropy);
double temperature = outlet.Temperature; // 375.75 K

// A valve: the pressure falls and the enthalpy stays the same.
FluidState throttled = ammonia.StateAt(Property.Pressure, 2e5, Property.MassEnthalpy, outlet.MassEnthalpy);
double colder = throttled.Temperature; // 365.11 K
```

`PropsSI` refuses a density or energy per mole together with one per kilogram. Give both on the same basis.

Sometimes several states have the same two properties. The enthalpy of saturated vapour, for example, has a maximum. For a quality with such
an enthalpy you get an `AmbiguousStateException`, which names the temperature of each state.

## Liquid, vapour and boiling fluids

The vapour quality is 0 for a boiling liquid and 1 for a saturated vapour. `Property.MolarQuality` counts molecules, `Property.MassQuality`
counts mass. For a pure fluid both are the same.

<!-- example: Saturation -->
```csharp
FluidModel r134a = Fluid.Load("R134a");

FluidState liquid = r134a.StateAt(Property.Temperature, 273.15, Property.MolarQuality, 0);
FluidState vapour = r134a.StateAt(Property.Temperature, 273.15, Property.MolarQuality, 1);

double pressure = liquid.Pressure; // 292803 Pa
double evaporation = vapour.MassEnthalpy - liquid.MassEnthalpy; // 198603 J/kg
double same = liquid.MassHeatOfVaporisation; // 198603 J/kg
double tension = liquid[Property.SurfaceTension]; // 0.01143 N/m

// The dew point at a pressure, and a superheated vapour 5 K above it:
double dewPoint = r134a.StateAt(Property.Pressure, 1e6, Property.MolarQuality, 1).Temperature; // 312.54 K
FluidState superheated = r134a.StateAt(Property.Pressure, 1e6, Property.Temperature, dewPoint + 5);
```

**Do not ask for a saturated state with temperature and pressure.** At this point the fluid can be liquid, vapour or both. The question is
refused as ambiguous, or a rounding error decides. Always use the quality.

If the enthalpy lies between those of liquid and vapour, the state has two phases:

<!-- example: BoilingFluid -->
```csharp
FluidModel r134a = Fluid.Load("R134a");
FluidState evaporator = r134a.StateAt(Property.Pressure, 3e5, Property.MassEnthalpy, 250_000);

Phase phase = evaporator.Phase; // TwoPhase
double quality = evaporator.VapourQuality!.Value; // 0.2478 mol/mol
double density = evaporator.MassDensity; // 57.60 kg/m3

// What belongs to one phase comes from the saturated liquid or vapour.
FluidState liquid = r134a.StateAt(Property.Pressure, 3e5, Property.MolarQuality, 0);
double viscosityOfLiquid = liquid.Viscosity; // 2.642e-4 Pa s

// A single phase has no quality.
double? none = r134a.StateAt(Property.Pressure, 3e5, Property.Temperature, 300).VapourQuality;
```

`FluidState.Phase` says which phase there is. A saturated liquid and a saturated vapour also count as `Phase.TwoPhase`. Above the critical
temperature or pressure the names are `SupercriticalGas`, `SupercriticalLiquid` and `Supercritical`. These are only names: nothing jumps
there.

Heat capacities, speed of sound, viscosity and conductivity belong to one phase. For a quality between 0 and 1 they are refused.

## Imposing a phase

Usually the library finds out which phase is stable. You can also say which one you want, with the last argument of `StateAt`. The usual
reason is a metastable state: a superheated liquid or a supercooled vapour.

<!-- example: ImposedPhase -->
```csharp
FluidModel water = Fluid.Load("Water");

// Water at 105 °C and 1 atm is steam. Without bubbles it can stay liquid for some time.
FluidState steam = water.StateAt(Property.Temperature, 378.15, Property.Pressure, 101_325);
FluidState liquid = water.StateAt(
    Property.Temperature, 378.15, Property.Pressure, 101_325, Phase.Liquid);
double densityOfSteam = steam.MassDensity; // 0.5891 kg/m3
double densityOfLiquid = liquid.MassDensity; // 954.695 kg/m3

// The same with a name:
double same = CoolProp.PropsSI("D", "T|liquid", 378.15, "P", 101_325, "Water"); // 954.695 kg/m3
```

For pure fluids this has an effect only if temperature is one of the inputs. If the equation has no such liquid or gas, the state is refused.
A wrong phase can give a wrong result without a warning. An imposed phase does not make a calculation faster, except with the equations of
AGA 8.

## Derivatives

`PartialDerivative(a, b, c)` is the derivative of a with respect to b, while c stays constant. `SaturationDerivative` follows the saturation
curve, and `SecondPartialDerivative` gives a derivative of a derivative.

<!-- example: Derivatives -->
```csharp
FluidModel air = Fluid.Load("Air");
FluidState state = air.StateAt(Property.Temperature, 300, Property.Pressure, 101_325);

// (dh/dT) at constant pressure is the heat capacity cp.
double heatCapacity = state.PartialDerivative(
    Property.MassEnthalpy, Property.Temperature, Property.Pressure); // 1006.37 J/(kg K)
double byName = CoolProp.PropsSI("d(Hmass)/d(T)|P", "T", 300, "P", 101_325, "Air"); // 1006.37 J/(kg K)

// Slope of the vapour pressure of water at 100 °C:
FluidState boiling = Fluid.Load("Water").StateAt(Property.Temperature, 373.15, Property.MolarQuality, 0);
double slope = boiling.SaturationDerivative(Property.Pressure, Property.Temperature); // 3619.3 Pa/K
```

For two phases of a pure fluid there are also `PureFluidState.TwoPhaseDerivative` and, for simulations that must not jump at the boiling
line, `PureFluidState.SplinedDensity`. Load the fluid with `Fluid.LoadPure` to get these states.

## Mixtures and refrigerant blends

A mixture has a composition in mole fractions. Its liquid and its vapour have different compositions, so each of them is a state with a model
of its own.

<!-- example: MixtureOfTwoPhases -->
```csharp
// Mole fractions, in the order of the names. They must add up to 1.
MixtureModel gas = Fluid.LoadMixture(["Methane", "Ethane"], new Composition(0.8, 0.2));
MixtureState state = gas.StateAt(Property.Pressure, 2e6, Property.Temperature, 200);

double quality = state.VapourQuality!.Value; // 0.8354 mol/mol

// Liquid and vapour are states of their own, each with its own composition.
double methaneInLiquid = state.Liquid!.Model.Composition[0]; // 0.3662 mol/mol
double methaneInVapour = state.Vapour!.Model.Composition[0]; // 0.8855 mol/mol
double densityOfLiquid = state.Liquid.MassDensity; // 453.61 kg/m3

// The same mixture as text:
double same = CoolProp.PropsSI("Q", "P", 2e6, "T", 200, "Methane[0.8]&Ethane[0.2]"); // 0.8354
```

* `Liquid` and `Vapour` are null for a single phase. That is why the example needs exclamation marks.
* `VapourQuality` is per mole. The quality per kilogram is `state[Property.MassQuality]`.
* `Fluid.Load` returns the general type `FluidModel`, whose states do not have `Liquid` and `Vapour`. For a mixture, convert it to
  `MixtureModel`, as in the example of R454C below.

Refrigerant blends are often given in mass fractions:

<!-- example: CompositionFromMasses -->
```csharp
string[] names = ["R32", "R1234yf"];
double[] molarMasses = [.. names.Select(name => Fluid.Load(name).MolarMass)];

// R454B has 68.9 % of R32 by mass.
MixtureModel blend = Fluid.LoadMixture(names, Composition.FromMasses([68.9, 31.1], molarMasses));
double moleFraction = blend.Composition[0]; // 0.8292 mol/mol

// Another composition is another model.
MixtureModel leaner = blend.WithComposition(new Composition(0.8, 0.2));
```

**Predefined blends** need no composition. Do not forget the ending `.mix`. Only the few blends with an equation of their own, such as
`"R410A"`, have a name without it.

<!-- example: RefrigerantBlend -->
```csharp
FluidModel blend = Fluid.Load("R454C.mix");

double bubblePoint = blend.StateAt(Property.Pressure, 5e5, Property.MolarQuality, 0).Temperature; // 268.60 K
double dewPoint = blend.StateAt(Property.Pressure, 5e5, Property.MolarQuality, 1).Temperature; // 276.86 K
double glide = dewPoint - bubblePoint; // 8.26 K

// The type MixtureModel has more to offer, such as the composition of the liquid.
MixtureModel mixture = (MixtureModel)blend;
MixtureState boiling = mixture.StateAt(Property.Pressure, 5e5, Property.MolarQuality, 0.5);
double fractionOfR32 = boiling.Liquid!.Model.Composition[0]; // 0.2532 mol/mol

IReadOnlyList<string> allBlends = Fluid.PredefinedMixtureNames;
```

A blend boils over a range of temperatures, the glide. Use the bubble point for the subcooling and the dew point for the superheating.

`Fluid.PredefinedMixtureNames` also has blends with a pair of fluids without parameters, for example R401A and R402A. They are refused, unless
you [allow an estimate](#pairs-of-fluids-without-parameters).

### Phase envelope and critical point

The phase envelope is the border of the region with two phases, for one composition. `PhaseEnvelope.FindPoints` calculates exact points
between those of the list.

<!-- example: Envelope -->
```csharp
MixtureModel gas = Fluid.LoadMixture(["Methane", "Propane"], new Composition(0.9, 0.1));
PhaseEnvelope envelope = gas.CalculatePhaseEnvelope();

// Above this temperature nothing condenses, whatever the pressure is.
double highestTemperature = envelope.Cricondentherm.Temperature; // 255.78 K
double highestPressure = envelope.Cricondenbar.Pressure; // 8.427e6 Pa

// The points of the curve, for a drawing:
IEnumerable<(double, double)> curve = envelope.Points.Select(point => (point.Temperature, point.Pressure));

CriticalPoint critical = gas.FindCriticalPoints().First(point => point.IsStable);
double criticalTemperature = critical.Temperature; // 225.89 K
```

### Phase diagram of two components

A phase diagram shows all compositions at one pressure (T-x) or at one temperature (p-x).

<!-- example: DiagramOfTwoComponents -->
```csharp
// The composition of the model has no influence on the diagram.
MixtureModel mixture = Fluid.LoadMixture(["Ethanol", "Water"], new Composition(0.5, 0.5));
PhaseDiagram diagram = mixture.CalculatePhaseDiagram(Property.Pressure, 101_325);

// Each point has the boiling liquid and the vapour above it: here both curves for a drawing.
PhaseDiagramPoint[] points = [.. diagram.Curves.SelectMany(curve => curve.Points)];
IEnumerable<(double, double)> bubbleCurve = points.Select(point => (point.Liquid[0], point.Temperature));
IEnumerable<(double, double)> dewCurve = points.Select(point => (point.Vapour[0], point.Temperature));

PhaseDiagramPoint azeotrope = diagram.Azeotropes[0];
double temperature = azeotrope.Temperature; // 351.44 K
double ethanol = azeotrope.Liquid[0]; // 0.8918 mol/mol
```

`PhaseDiagram.IsComplete` is false if a part is missing. Two liquids that separate below the boiling temperature are not found.

### Pairs of fluids without parameters

The equation of a mixture needs parameters for every pair of its components, which were fitted to measurements. A mixture with an unknown
pair is refused. You can allow an estimate, but it can be far from the truth, above all for polar substances.

<!-- example: PairWithoutParameters -->
```csharp
string[] names = ["Propylene", "R1234yf"];
var half = new Composition(0.5, 0.5);

// Nobody has published parameters for this pair, so Fluid.LoadMixture(names, half) throws an exception.
// An estimate must be asked for:
var options = new MixtureOptions { EstimateForUnknownPairs = InteractionEstimate.LemmonMcLinden };
MultiFluidModel mixture = MultiFluidModel.Create(names, half, options);
int estimatedPairs = mixture.EstimatedPairs.Count; // 1
double boiling = mixture.StateAt(Property.Pressure, 5e5, Property.MolarQuality, 0).Temperature; // 272.68 K
```

For a refrigerant with a hydrocarbon use `InteractionEstimate.LemmonMcLinden`, for others `InteractionEstimate.Linear`. If you have
parameters of your own, `MultiFluidModel.WithInteraction` returns a model with them.

### What else to know about mixtures

* The highest and lowest temperature of a mixture are not checked, except by GERG. Compare with `Property.MaximumTemperature` yourself.
* The equations do not know ice. A dew point of a gas with water below 0 °C has no meaning.
* `MixtureState.CalculateExcessProperties` gives the heat of mixing. `FugacityOf`, `ChemicalPotentialOf` and `KValueOf` belong to one
  component, counted from 0.

## Example: a heat pump with propane

<!-- example: RefrigerationCycle -->
```csharp
// Heat pump with propane, one stage, no pressure losses. 1: inlet of the compressor, 2: its outlet,
// 3: outlet of the condenser, 4: inlet of the evaporator.
const double ZeroCelsius = 273.15;
const double Evaporation = ZeroCelsius - 10;
const double Condensation = ZeroCelsius + 40;
const double Superheating = 5;
const double Subcooling = 5;
const double IsentropicEfficiency = 0.7;
const double HeatingCapacity = 10_000;

FluidModel fluid = Fluid.Load("Propane");
double lowPressure = fluid.StateAt(Property.Temperature, Evaporation, Property.MolarQuality, 1).Pressure; // 345280 Pa
double highPressure = fluid.StateAt(Property.Temperature, Condensation, Property.MolarQuality, 1).Pressure; // 1369420 Pa

FluidState state1 = fluid.StateAt(
    Property.Pressure, lowPressure, Property.Temperature, Evaporation + Superheating);

// The real compressor needs more work than the one with constant entropy.
FluidState ideal = fluid.StateAt(Property.Pressure, highPressure, Property.MassEntropy, state1.MassEntropy);
double work = (ideal.MassEnthalpy - state1.MassEnthalpy) / IsentropicEfficiency; // 94904 J/kg
FluidState state2 = fluid.StateAt(
    Property.Pressure, highPressure, Property.MassEnthalpy, state1.MassEnthalpy + work);
double dischargeTemperature = state2.Temperature - ZeroCelsius; // 64.08 °C

// The liquid is colder than the bubble point, which is the condensation temperature of a pure fluid.
double bubblePoint = fluid.StateAt(Property.Pressure, highPressure, Property.MolarQuality, 0).Temperature;
FluidState state3 = fluid.StateAt(
    Property.Pressure, highPressure, Property.Temperature, bubblePoint - Subcooling);

// The expansion valve keeps the enthalpy.
FluidState state4 = fluid.StateAt(Property.Pressure, lowPressure, Property.MassEnthalpy, state3.MassEnthalpy);
double qualityAfterValve = state4.VapourQuality!.Value; // 0.3024

double heat = state2.MassEnthalpy - state3.MassEnthalpy; // 374065 J/kg
double coefficientOfPerformance = heat / work; // 3.942
double massFlow = HeatingCapacity / heat; // 0.02673 kg/s
double volumePerHour = massFlow / state1.MassDensity * 3600; // 12.93 m3/h
```

For another refrigerant, change the name. Two cases need more thought:

* **Blends** such as `"R454C.mix"`: here both temperatures are dew points. Your data may mean the bubble point, or the mean of both.
* **Carbon dioxide** cannot condense above 31 °C. Choose the high pressure and the temperature behind the gas cooler instead.

## Humid air

`HumidAirState` is the model of ASHRAE RP-1485. It treats air and steam as real gases, from 130 K to 623 K and up to 10 MPa.

<!-- example: HumidAir -->
```csharp
// Pressure first, then two other properties: here 25 °C and a relative humidity of 50 %.
HumidAirState room = HumidAirState.At(
    101_325, HumidAirProperty.DryBulbTemperature, 298.15, HumidAirProperty.RelativeHumidity, 0.5);

double humidityRatio = room.HumidityRatio; // 0.009926 kg/kg
double dewPoint = room.DewPointTemperature; // 287.017 K
double wetBulb = room.WetBulbTemperature; // 291.033 K
double enthalpy = room.EnthalpyPerDryAir; // 50423 J/kg

// Cooled to 10 °C, the air is saturated and water condenses.
HumidAirState cooled = HumidAirState.At(
    101_325, HumidAirProperty.DryBulbTemperature, 283.15, HumidAirProperty.RelativeHumidity, 1);
double condensate = room.HumidityRatio - cooled.HumidityRatio; // 0.002263 kg/kg

// The heat that a cooling coil takes out. The water leaves it at 10 °C.
FluidState water = Fluid.Load("Water").StateAt(Property.Temperature, 283.15, Property.Pressure, 101_325);
double heat = room.EnthalpyPerDryAir - cooled.EnthalpyPerDryAir - condensate * water.MassEnthalpy; // 20974 J/kg

// With the function of CoolProp. "D" is the dew point here, not the density.
double same = CoolProp.HAPropsSI("D", "T", 298.15, "P", 101_325, "R", 0.5); // 287.017 K
```

* A state needs the pressure and two other properties. One of these two must be the dry-bulb temperature, the relative humidity, or a measure
  of the water content, such as the humidity ratio or the dew point.
* `EnthalpyPerDryAir` is per kilogram of dry air, as in the usual charts. `HumidAirProperty.EnthalpyPerHumidAir` is per kilogram of the
  mixture.
* The enthalpy is zero for dry air and for liquid water at 0 °C. So you can subtract that of `"Water"`, as the example does.
* If the air contains more water than it can hold, `HumidAirState.IsSupersaturated` is true, and there is no relative humidity. The library
  does not remove the water for you.
* The names for `HAPropsSI` differ from those for `PropsSI`. `CoolProp.HumidAirPropertyNames` lists them.

`IceState` has the properties of ordinary ice.

## Brines and heat transfer fluids

These liquids are described by simple fits of measured data. Their density does not depend on the pressure.

<!-- example: Brine -->
```csharp
// Ethylene glycol in water, 30 % by mass.
FluidModel brine = Fluid.Load("INCOMP::MEG[0.3]");
FluidState cold = brine.StateAt(Property.Temperature, 268.15, Property.Pressure, 2e5);

double density = cold.MassDensity; // 1046.31 kg/m3
double heatCapacity = cold.MassIsobaricHeatCapacity; // 3642.6 J/(kg K)
double viscosity = cold.Viscosity; // 5.254e-3 Pa s
double freezing = brine.Constant(Property.FreezingTemperature); // 258.57 K

// What the short names mean, and which concentrations are possible:
IncompressibleLiquid glycol = IncompressibleLiquid.Find("MEG");
string meaning = glycol.Description; // Ethylene Glycol - aq
double highestFraction = glycol.MaximumFraction; // 0.6
CompositionBasis? basis = glycol.Basis; // Mass
```

* `Fluid.IncompressibleNames` lists the 127 names. `IncompressibleLiquid.All` also has their descriptions and limits. Solutions in water that
  are often needed:

  | Name | Substance | Name | Substance |
  |---|---|---|---|
  | `MEG` | Ethylene glycol | `MCA` | Calcium chloride |
  | `MPG` | Propylene glycol | `MNA` | Sodium chloride |
  | `MEA` | Ethanol | `MKF` | Potassium formate |
  | `MAM` | Ammonia | `LiBr` | Lithium bromide |

* **Check what the fraction means.** It is a mass fraction for all solutions in this table, but a volume fraction for most commercial
  antifreezes. `IncompressibleLiquid.Basis` tells it.
* A state below the freezing point is refused, if the freezing curve is known.
* Only differences of enthalpy between two states of the same liquid have a meaning.

## Water and steam with IF97

`"Water"` is the scientific equation IAPWS-95, the most accurate one. `"IF97::Water"` is the industrial standard for power plants. Take it if
a contract or a code demands it, or for speed. The densities agree within about 0.1 % in most of its range.

<!-- example: IndustrialWater -->
```csharp
FluidModel water = Fluid.Load("IF97::Water");
FluidState state = water.StateAt(Property.Temperature, 300, Property.Pressure, 3e6);
double volume = 1 / state.MassDensity; // 0.00100215168 m3/kg
double enthalpy = state.MassEnthalpy; // 115331.273 J/kg
```

IF97 has no derivatives and accepts fewer pairs of inputs. Do not mix states of both models in one energy balance.

## Cubic equations and PC-SAFT

These equations need only a few constants for each substance. They are less accurate, above all for the density of liquids:

<!-- example: SimpleEquations -->
```csharp
// The same question for four equations: density of liquid propane in kg/m3.
static double DensityFrom(string fluid) => Fluid.Load(fluid)
    .StateAt(Property.Temperature, 300, Property.Pressure, 2e6).MassDensity;

double reference = DensityFrom("Propane"); // 492.62
double soave = DensityFrom("SRK::Propane"); // 453.47
double pengRobinson = DensityFrom("PR::Propane"); // 514.00
double pcSaft = DensityFrom("PCSAFT::PROPANE"); // 492.80
```

* `"SRK::"` is the equation of Soave, Redlich and Kwong, `"PR::"` that of Peng and Robinson. `CubicFluid.All` lists the substances. These
  models have no viscosity and no conductivity.
* `"PCSAFT::"` is made for chains, polar substances, hydrogen bonds and salts in water. `PcSaftComponent.All` lists the substances. It has
  no enthalpy, only the difference from that of the ideal gas.
* `"VTPR::"`, with UNIFAC groups, needs data files that are not part of this library, see `Configuration.UnifacFolder`.

For mixtures, a cubic equation gets better with a parameter kij for each pair, which you find in the literature. `CubicModel.WithInteraction`
returns a model with it.

## Natural gas and heating values

<!-- example: NaturalGas -->
```csharp
string[] names = ["Methane", "Nitrogen", "CarbonDioxide", "Ethane"];
var composition = new Composition(0.93, 0.02, 0.01, 0.04);
GergModel gas = GergModel.Create(GergEdition.Gerg2008, names, composition);

MixtureState pipeline = gas.StateAt(Property.Temperature, 288.15, Property.Pressure, 6e6);
double density = pipeline.MassDensity; // 48.827 kg/m3
double compressibility = pipeline[Property.CompressibilityFactor]; // 0.87823

// DETAIL equation of AGA 8. It is only for gases, so say that this is one.
Aga8DetailModel detail = Aga8DetailModel.Create(names, composition);
double same = detail.StateAt(
    Property.Temperature, 288.15, Property.Pressure, 6e6, Phase.Gas).MassDensity; // 48.828 kg/m3

// Combustion at 25 °C, volume at 0 °C and 101325 Pa.
GasQuality quality = GasQuality.Of(gas, ReferenceConditions.Celsius25And0);
double perKilogram = quality.MassGrossHeatingValue; // 52.018e6 J/kg
double perCubicMetre = quality.RealGas.GrossHeatingValue; // 39.840e6 J/m3
double wobbeIndex = quality.RealGas.GrossWobbeIndex; // 51.766e6 J/m3
double methane = CoolProp.Props1SI("Methane", "HHVmolar"); // 890605 J/mol
```

* `"GERG2008::"` is made for natural gas, also as a liquid. `"EOSLNG::"` is a newer version for liquefied natural gas. If nobody demands a
  standard, the ordinary mixture model is a good choice too.
* `"AGA8DETAIL::"` and `Aga8GrossModel` are for gases only. Without an imposed phase they first test whether the mixture is a gas, which
  takes most of the time.
* `GasQuality` gives gross and net heating value, Wobbe index and relative density. A value per volume means nothing without its reference
  conditions, so you must always name them. The results are not exactly those of ISO 6976, because newer enthalpies of formation are used.
  Values per mole of natural gases differ by less than 0.01 %.
* `Supercompressibility.FactorOf` gives the factor for orifice meters.

## Viscosity, conductivity and surface tension

They are properties like all others. A few fluids have no equation for them, for example R41 and R1132(E). For pure fluids you get the
equation of CoolProp, or a newer one if CoolProp has none.

Some of these equations of CoolProp are inaccurate for liquids. The viscosity of R22 is 9 to 23 % too low. These are too low as well, above
all in the cold: R143a (44 % at 180 K), cyclopentane (52 % at 200 K, 26 % at 298 K), isopentane (30 % at 200 K, 12 % at 300 K) and n-pentane
below 230 K (31 % at 200 K). Set `UseNewerTransportModels` for these four.

For **mixtures** the default is the rough estimate of CoolProp. It can be very wrong for the conductivity of a liquid. The option
`UseNewerTransportModels` selects a published method, which is mostly better:

<!-- example: TransportOfABlend -->
```csharp
string[] names = ["R32", "R125"];
var r410a = new Composition(0.6976, 0.3024);
var options = new MixtureOptions { UseNewerTransportModels = true };

MixtureModel rough = Fluid.LoadMixture(names, r410a);
MixtureModel better = Fluid.LoadMixture(names, r410a, options);

// Conductivity of the boiling liquid at 280 K: estimate of CoolProp, newer method, and correlation for R410A.
double estimate = rough.StateAt(Property.Temperature, 280, Property.MolarQuality, 0).ThermalConductivity; // 0.1506 W/(m K)
double newer = better.StateAt(Property.Temperature, 280, Property.MolarQuality, 0).ThermalConductivity; // 0.1012 W/(m K)
double own = CoolProp.PropsSI("conductivity", "T", 280, "Q", 0, "R410A"); // 0.0993 W/(m K)
```

With this option, some mixtures are refused, because a component has no parameters or was never measured at such a density. Liquids with
water are much less accurate. The surface tension of a mixture belongs to a state of liquid and vapour. With water it is refused.
[DIFFERENCES.md](DIFFERENCES.md#viscosity-and-thermal-conductivity-of-mixtures) says how accurate the method is.

## Exergy and choked flow

The exergy of a state is the most work that you can gain from it in a given environment. Both states must come from the same model object.

<!-- example: Exergy -->
```csharp
FluidModel water = Fluid.Load("Water");
var environment = new DeadState(water.StateAt(Property.Temperature, 298.15, Property.Pressure, 101_325));

FluidState steam = water.StateAt(Property.Temperature, 800, Property.Pressure, 10e6);
double exergy = environment.MassFlowExergyOf(steam); // 1454661 J/kg
```

`MassFlowExergyOf` is for a flow, `MassClosedExergyOf` for a closed vessel. Chemical exergy is not included.

`CriticalFlow` calculates the largest flow through an ideal nozzle, for example a safety valve. Multiply it by the area and by the discharge
coefficient of the real nozzle. It is refused if the fluid condenses or boils on the way to the throat.

<!-- example: ChokedFlow -->
```csharp
FluidState vessel = Fluid.Load("Nitrogen").StateAt(Property.Pressure, 1e6, Property.Temperature, 300);
CriticalFlow flow = CriticalFlow.From(vessel);

double massFlux = flow.MassFlux; // 2302.6 kg/(m2 s)
double speed = flow.Speed; // 322.29 m/s
double pressureInThroat = flow.Throat.Pressure; // 527026 Pa
```

## Melting, sublimation and the range of the equations

Some fluids have equations for the lines at which they melt or sublimate:

<!-- example: IceAndDryIce -->
```csharp
double dryIce = CoolProp.SublimationTemperature("CO2", 101_325); // 194.686 K
double ice = CoolProp.MeltingTemperature("Water", 100e6); // 264.209 K
bool isSolid = CoolProp.IsSolid("CO2", 190, 101_325); // true
```

`PureFluidModel.HasMeltingLine` and `PureFluidModel.HasSublimationLine` tell whether a fluid has them.

What is checked when you ask for a state of a pure fluid:

* A temperature below the melting line or below the lowest temperature of the equation is refused.
* **A temperature, pressure or density above the range of the equation is not refused**, as in CoolProp. The result is an extrapolation, or
  nonsense: R134a at 300 K and 1,000,000 kg/m³ has "1.3e28 Pa". Compare with `Property.MaximumTemperature` and `Property.MaximumPressure`
  if it matters. Whether the substance decomposes is not known here either.

For special questions there are also `PureFluidModel.SpinodalAt`, the limit of metastable states, and `FluidModel.CalculateIdealCurve`, for
example for the inversion curve of the Joule-Thomson effect.

## Settings

Without settings, the results are those of CoolProp 8.1.0, except where it is wrong. A `Configuration` changes that:

| Setting | Effect |
|---|---|
| `UseNewerTransportModels` | Newer equations for viscosity and conductivity, also for mixtures |
| `Mixtures` | A `MixtureOptions` with the settings for mixtures: `EstimateForUnknownPairs`, `UseNewerInteractions` and more. Its own `UseNewerTransportModels` and `CheckLimits` have no effect here: use those of the `Configuration` |
| `CheckPropertyLimits` | `false` accepts states below the range of the equations. Such results can be wrong |
| `UseSuperancillaries` | `false` solves the equations for saturation instead of using ready-made curves. Hardly ever needed |
| `TableFolder`, `UnifacFolder` | Folders for tables and for the data of VTPR |

<!-- example: Settings -->
```csharp
var newest = new Configuration
{
    UseNewerTransportModels = true,
    Mixtures = new MixtureOptions { UseNewerInteractions = true },
};

// For one model:
FluidModel ethanol = Fluid.Load("Ethanol", newest);
double viscosity = ethanol.StateAt(Property.Temperature, 300, Property.Pressure, 1e5).Viscosity; // 1.0513e-3 Pa s

// For PropsSI in the whole program. Do this once at the start.
CoolProp.Configuration = newest;
double same = CoolProp.PropsSI("viscosity", "T", 300, "P", 1e5, "Ethanol"); // 1.0513e-3 Pa s
CoolProp.Configuration = Configuration.Default;
double usual = CoolProp.PropsSI("viscosity", "T", 300, "P", 1e5, "Ethanol"); // 1.0445e-3 Pa s
```

**The settings of the class `CoolProp` do not reach the class `Fluid`.** `CoolProp.Configuration`, `CoolProp.SetReferenceState` and
`CoolProp.AddFluids` act on `PropsSI` and `CoolProp.LoadModel` in the whole program, from the next call on. The result of
`Fluid.Load` depends only on its arguments. Models that exist already never change.

In a library or a web server, prefer `Fluid.Load` with a configuration. Then no other part of the program can change your results.

`Fluid.LoadPure` and `Fluid.LoadMixture` take only the options of their kind of model, `PureFluidOptions` and `MixtureOptions`.

## Your own fluids

A fluid with a reference equation is a JSON text in the format of CoolProp. `Fluid.DataFileOf` gives you that of an existing fluid as a
pattern.

<!-- example: OwnFluid -->
```csharp
// Start from the file of an existing fluid. JsonNode is in System.Text.Json.Nodes.
JsonNode file = JsonNode.Parse(Fluid.DataFileOf("Propane"))!;
file["INFO"]!["NAME"] = "MyPropane";
file["INFO"]!["CAS"] = "MyPropane";
file["INFO"]!["ALIASES"] = new JsonArray();
file["INFO"]!["REFPROP_NAME"] = "N/A";

CoolProp.AddFluids(file.ToJsonString());
double density = CoolProp.PropsSI("D", "T", 300, "P", 1e5, "MyPropane"); // 1.7960 kg/m3
FluidModel mine = CoolProp.LoadModel("MyPropane");
```

Load it with `CoolProp.LoadModel` and not with `Fluid.Load`, which knows only the fluids of the library. To add a fluid to the library for
good, see [ARCHITECTURE.md](ARCHITECTURE.md#fluids-and-lines-that-coolprop-does-not-have).

For a cubic equation, the critical point, the acentric factor and the molar mass are enough. Give a `CubicFluid` with them to
`CubicModel.Create`. Such a model has no enthalpy, because it does not know the heat capacity of the ideal gas. `CoolProp.AddCubicFluids`
reads fluids that have it from JSON. In the same way there are `CoolProp.AddPcSaftSubstances` and `CoolProp.AddIncompressibleLiquids`.

## Errors

The library never returns infinity or "not a number" to signal an error. It throws an exception, and its text says which value is wrong and
which limit it exceeds. All errors of a property calculation are a `FluidPropertyException`:

| Exception | Meaning |
|---|---|
| `UnknownFluidException` | No fluid with this name, or no parameters for a pair of a mixture |
| `UnknownPropertyException` | No property with this name |
| `UnsupportedModelException` | This kind of model does not exist here, such as `"REFPROP::Water"`, or cannot do what you ask, such as a table in `PropsSI` |
| `UnsupportedInputException` | This model cannot start from these two properties |
| `OutOfRangeException` | A value is outside the range of the equations, or the fluid would freeze |
| `PropertyNotAvailableException` | The model does not have the property, or it has no meaning in this state |
| `SolutionNotFoundException` | No state with these values was found |
| `AmbiguousStateException` | Several states have these values. It is a kind of `SolutionNotFoundException` |
| `InvalidFluidDataException`, `InvalidTableOptionsException` | Your own data or the options of a table are wrong |

An `ArgumentException` of .NET means a mistake in the program, for example null instead of a name, or a `Composition` whose mole fractions do
not add up to 1.

Messages often give density, enthalpy and entropy per mole, even if you gave them per kilogram. Divide an energy by `FluidModel.MolarMass`, or
multiply a density by it, to recognise your value.

<!-- example: Errors -->
```csharp
FluidModel water = Fluid.Load("Water");
try
{
    water.StateAt(Property.Temperature, 250, Property.Pressure, 1e5);
}
catch (FluidPropertyException error)
{
    // An OutOfRangeException, because water would freeze at this temperature.
    Console.WriteLine(error.Message);
}

// Without exceptions:
bool found = CoolProp.TryPropsSI("D", "T", 250, "P", 1e5, "Water", out double density); // false
```

`CoolProp.TryPropsSI` is meant for loops in which some states do not exist. It also returns `false` for a wrong name, so test your names with
`PropsSI` first.

## Speed, threads and tables

* **Reuse the model.** Loading a fluid takes much longer than calculating a state.
* **Vary the composition with `WithComposition`.** `Fluid.Load` and `PropsSI` remember up to 200 fluid strings, and a blend can take 1 MB.
  The models from `WithComposition` share their tables.
* **Read all properties from one state.** The search for the state takes most of the time.
* **Share models between threads.** Models and states never change, so you need no locks.
* **Call the functions from any thread.** `PropsSI`, `HAPropsSI`, `Fluid.Load` and all others can run at the same time.
* **Change settings before the threads start.** `CoolProp.Configuration`, `SetReferenceState` and the functions that add fluids, such as
  `AddFluids`, apply to the whole program. They are safe while other threads calculate: each call uses either the old or the new
  settings, never a mixture, but you cannot tell which. Enthalpies from before and after a new reference state do not fit together.
  If two threads need different settings, give each its own model, as in `Fluid.Load("Ethanol", settings)`.

<!-- example: ManyStates -->
```csharp
// Load once. All threads can use the same model.
FluidModel r134a = Fluid.Load("R134a");
double[] enthalpies = [.. Enumerable.Range(0, 100_000).Select(i => 250_000 + 1.5 * i)];
var temperatures = new double[enthalpies.Length];

Parallel.For(0, enthalpies.Length, i =>
    temperatures[i] = r134a.StateAt(Property.Pressure, 1e6, Property.MassEnthalpy, enthalpies[i]).Temperature);
```

These times were measured on a laptop with an i5-1250P that had nothing else to do. A busy computer can take twice as long.

| What | Time |
|---|---|
| **One state** | |
| Pure fluid from temperature and pressure | 1 to 3 µs |
| Pure fluid from pressure and enthalpy or entropy | 1 to 13 µs |
| Pure fluid from enthalpy and entropy, or from density and enthalpy | 2 to 20 µs |
| IF97 | 0.5 to 2 µs |
| Incompressible liquid | below 1 µs |
| Humid air from temperature and relative humidity | 10 µs, with the wet-bulb temperature 30 µs |
| R454C, a blend of two fluids, from pressure with temperature or quality | 0.1 to 0.3 ms |
| R454C from pressure and enthalpy or entropy, or from enthalpy and entropy | 0.05 to 0.3 ms |
| Natural gas of five components, from the same properties | 0.3 to 1.6 ms |
| Mixture from a quality and another property than temperature or pressure | 10 to 50 ms, with a mass quality up to twice as long |
| Mixture from enthalpy and internal energy | 0.1 to some seconds |
| **Once** | |
| `Fluid.Load("Water")` | 0.1 ms, after the first call below 1 µs |
| First call in a program: .NET compiles the code, and the data are read | some tenths of a second |
| Phase envelope, phase diagram or critical points of a mixture | some milliseconds to seconds |
| Tables of a `SurfaceModel`, usual size | 10 to 30 s |

The time for a mixture grows with the number of its components.

**Tables** are the way to more speed for a pure fluid. A `SurfaceModel` interpolates in tables that it first calculates from the equations.
After that, a state of R134a from pressure and enthalpy is about four times faster than with the equations. The error is mostly far below
0.01 %, but larger close to the critical point and in vapour that is almost saturated.

<!-- example: Tables -->
```csharp
// Calculating the tables takes seconds, so do it once and keep the model. These are smaller than usual.
var small = new SurfaceOptions { NodesAcross = 60, NodesAlong = 200 };
SurfaceModel fast = SurfaceModel.Create(Fluid.Load("R134a"), small);

double fromTables = fast.StateAt(Property.Pressure, 1e6, Property.MassEnthalpy, 430_000).Temperature; // 322.33 K
double exact = CoolProp.PropsSI("T", "P", 1e6, "H", 430_000, "R134a"); // 322.33 K
```

* Tables only pay off for some millions of states, because it takes long to calculate them. `SurfaceModel.Prepare` calculates all of them at
  once, and `SurfaceModel.Create` can store them in a folder.
* Surfaces have no heat capacities and no derivatives.
* `"BICUBIC&HEOS::…"` and `"TTSE&HEOS::…"`, or `GridTableModel`, are the older tables of CoolProp. They have derivatives and are ready
  sooner, but for a pure fluid they are mostly slower than the equations.

## How accurate the results are

Three questions must be kept apart.

**Does the library calculate the same as CoolProp?** Yes, except where the original is proven wrong, and as far as the original itself is
exact. [DIFFERENCES.md](DIFFERENCES.md) lists every such case with its proof, the errors that are kept, and all additions. A difference that
is not in it is an error of this library.

**How good are the equations?** That depends on the fluid. For a fluid with good measurements, a reference equation typically has an
uncertainty of some hundredths to some tenths of a percent for the density and the vapour pressure, and about one percent for heat
capacities. Viscosity and conductivity are known to some percent. `FluidDescription.References` names the publications, which have the numbers
for your fluid.

**What is less certain?**

* Mixtures, above all those with polar substances, and all pairs with estimated parameters. The bubble points of some blends with carbon
  dioxide differ by up to 10 K from those of ASHRAE, see [DIFFERENCES.md](DIFFERENCES.md#newer-refrigerant-blends).
* All fluids close to the critical point.
* Transport properties of mixtures.
* Liquids from cubic equations.

If a result matters, compare it with a measured value or a published table at one point of your range.
