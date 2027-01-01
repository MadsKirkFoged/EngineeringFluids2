# 05 - Public high-level behaviour

Behaviour specification of the string-based public interface of CoolProp 8.1.0 (MIT licence).
It describes what is computed, in which order decisions are taken, and what a caller sees when something
is wrong. It does not prescribe a class structure.

- Paths are relative to the CoolProp 8.1.0 source root and written `file:line`.
- "Checked" means the statement was run against the original DLL. The remaining statements come from reading the source.
- REFPROP and language wrappers are out of scope. The flash algorithms, equations of state and transport models are in other documents.

## Contents

1. [Conventions](#1-conventions)
2. [Life of a PropsSI call](#2-life-of-a-propssi-call)
3. [Fluid strings](#3-fluid-strings)
4. [Backends and the state factory](#4-backends-and-the-state-factory)
5. [Parameters](#5-parameters)
6. [Input pairs](#6-input-pairs)
7. [Derivative strings](#7-derivative-strings)
8. [Phases](#8-phases)
9. [How each output is computed](#9-how-each-output-is-computed)
10. [Constant ("trivial") outputs](#10-constant-trivial-outputs)
11. [Other public functions](#11-other-public-functions)
12. [Reference states](#12-reference-states)
13. [Information strings](#13-information-strings)
14. [Predefined mixtures and binary-pair data](#14-predefined-mixtures-and-binary-pair-data)
15. [Configuration](#15-configuration)
16. [Validity limits](#16-validity-limits)
17. [Error reporting](#17-error-reporting)
18. [Flat C interface](#18-flat-c-interface)
19. [Suspected bugs](#19-suspected-bugs)
20. [Reference values for tests](#20-reference-values-for-tests)
21. [Not covered](#21-not-covered)

---

## 1. Conventions

| Topic | Rule | Source |
|---|---|---|
| Units | SI base units everywhere (K, Pa, mol, kg, J, m). Exceptions are only the legacy kSI functions in section 18. | |
| Failure value | High-level functions returning a number return **+infinity**. They never throw. | `src/CoolProp.cpp:664-711`, `include/CoolProp/numerics/numerics.h:17-24` |
| Valid number | `x` is valid when `-DBL_MAX <= x <= DBL_MAX`, so NaN and both infinities are invalid. | `include/CoolProp/numerics/numerics.h:33` |
| Unset value | Cached state values start as -infinity. A quality or temperature that no backend ever set is read back as -infinity. | `src/AbstractState.cpp`, `include/CoolProp/AbstractState.h` |
| Molar basis | The Helmholtz backend works internally in mol. Mass-basis values are derived with the molar mass M. | |
| Case | Names are case sensitive, but every parameter name also exists in full upper case (section 5). | `src/DataStructures.cpp:120-230` |
| Text comparison | Ordinal. Sorting of lists is ordinal too, so upper case comes before lower case. | |

`DBL_EPSILON` is 2.220446049250313e-16 throughout.

---

## 2. Life of a PropsSI call

`PropsSI(Output, Name1, Value1, Name2, Value2, Fluid)` returns one number (`src/CoolProp.cpp:664-711`).
`PropsSImulti` is the array form: many outputs (columns) for many input points (rows) (`src/CoolProp.cpp:632-663`).
`PropsSI` is the array form with one point and one output.

### 2.1 Steps

1. **Split the fluid string** into backend and fluid (3.1), then extract fractions or a concentration (3.2, 3.3).
2. **Split `Output` on `&`** and the fluid on `&`.
3. **Create a state object** for the backend and component names (section 4).
4. **Apply the composition** (2.2).
5. **Remove phase hints** such as `T|liquid` from the two input names and impose that phase (section 8.3).
6. **Determine the input pair** (section 6), but only when both input names are valid parameter names. Otherwise the pair stays "invalid". That is not yet an error, because constant outputs need no pair.
7. **Parse every output** (2.3).
8. **Evaluate** (2.4).
9. `PropsSI` demands a 1 x 1 result. Two outputs such as `D&H` give the error `output should be 1x1; error was `. Checked.

The order matters because the first failure decides the message.

### 2.2 Applying the composition (`src/CoolProp.cpp:244-302`)

| Situation | Fractions used |
|---|---|
| No fluid names | Error `fluid_names cannot be empty` |
| More than one name | The supplied fraction vector as it is |
| One name containing brackets or a percent concentration | Parsed from the name |
| One name, no fractions supplied | `[1.0]` |
| One name, fractions supplied | The supplied vector |

After creating the state:

1. If the backend is not allowed in the high-level interface, fail with
   `This AbstractState derived class cannot be used in the high-level interface; see www.coolprop.org/dev/coolprop/LowLevelAPI.html` (4.3).
2. If the backend works in mole fractions, set mole fractions **only when the state has none yet**. Pure fluids and predefined mixtures already carry their composition, so a supplied fraction is silently ignored: `R410A.mix[0.5]` equals `R410A.mix`, and `Methane[0.5]` equals pure methane. Checked.
3. Otherwise, if the backend works in mass fractions, set mass fractions; otherwise set volume fractions.

Fractions are **never normalised and their sum is never checked**. `Methane[0.25]&Ethane[0.25]` at 300 K and 1e5 Pa gives M = 0.01152796 kg/mol and rho = 0.46209864828789754 kg/m3, while the 0.5/0.5 mixture gives 0.92806275776464 kg/m3. Checked. Whether the new library should reject such input is a design decision; for parity it must accept it.

Any failure in steps 3 or 4 of 2.1 is wrapped as
`Initialize failed for backend: "<backend>", fluid: "<fluid>" fractions "<vector>"; error: <inner>` (`src/CoolProp.cpp:586-630`).
The vector is written like `[ 0.5000000000, 0.5000000000 ]` (10 decimals); an empty vector gives an empty string.

### 2.3 Parsing outputs (`src/CoolProp.cpp:304-344`)

Each output string is tested in this order, and the first match wins:

1. a plain parameter name (constant or normal),
2. a first derivative along the saturation curve,
3. a first partial derivative,
4. a second partial derivative.

No match: `Output parameter parsing failed; error: Output string is invalid [<text>]`. An empty string is invalid.

### 2.4 Evaluation (`src/CoolProp.cpp:346-540`)

Decisions, in order:

1. The two input arrays differ in length: `lengths of in1 [n1] and in2 [n2] are not the same`.
2. No outputs: `At least one output must be requested`.
3. Valid pair but zero points: the result is empty, with no error.
4. **All outputs are constant outputs**: no state update is done, and the inputs are not validated. `PropsSI("Tcrit","",0,"",0,"Water")` works, and so does any nonsense input pair.
5. **All outputs are plain names equal to one of the two inputs**: the input value is echoed with no update and no validation. A request for `T,P` at T = -300 K returns -300. Checked. This rule needs a valid pair: `T` with inputs `T,T` fails.
6. Pair invalid while a normal output is requested: `Input pair variable is invalid and output(s) are non-trivial; cannot do state update`.
7. Otherwise loop over max(1, number of points). The result matrix starts filled with +infinity.

Inside the loop:

- If the **state update** fails and the request is exactly 1 point x 1 output, the error is passed on. With more points or outputs the row stays +infinity and the loop continues.
- If one **output** fails, the same rule applies to that cell.
- After the loop, if not a single cell succeeded: `No outputs were able to be calculated`. If at least one cell succeeded there is no error text at all, so partial failures are visible only as +infinity cells. Checked: temperatures 300, -5 and 400 K give rows good, infinity, good, and an empty error string.

A constant output that fails for a 1 x 1 request without a valid pair (for example `acentric` of a mixture through empty input names) reports the general text `No outputs were able to be calculated`, not the specific cause. Checked. With a valid pair the specific cause is reported.

### 2.5 Sequential guesses (`USE_GUESSES_IN_PROPSSI`, default false)

When enabled, the first point is updated normally; later points use the previous row's molar density, T, p, molar enthalpy and molar entropy as starting values (`src/CoolProp.cpp:470-530`).
In this mode only `Dmolar`, `T`, `P`, `Hmolar` and `Smolar` are accepted as normal outputs. Every other one, even `D`, fails with `Don't understand this parameter`. Checked. See bug B7.

Guess-based updating exists in the Helmholtz backend only for the pairs PQ, QT, PT, DmolarQ, HmolarQ and QSmolar (`src/Backends/Helmholtz/HelmholtzEOSMixtureBackend.cpp:1740-1790`).

---

## 3. Fluid strings

General form: `[backend::]name[fraction]&name[fraction]...[?options]`

### 3.1 Backend prefix (`src/CoolProp.cpp:115-136`)

1. Legacy prefixes `REFPROP-MIX:` and `REFPROP-` are rewritten to `REFPROP::` (out of scope, but `REFPROP-Water` must not be mistaken for a HEOS fluid).
2. Split at the **first** `::`. The left part is the backend, the rest is the fluid.
3. Without `::` the backend is `?`, which later means HEOS.

`HEOS::HEOS::Water` fails, because the fluid is then `HEOS::Water`. `?::Water` works. Backend names are case sensitive (`heos::Water` fails). Whitespace is not trimmed (`Water ` fails). All checked.

### 3.2 Mole or mass fractions in brackets (`src/CoolProp.cpp:138-242`)

This form is used when the string contains both `[` and `]`. For each piece between `&`:

1. An empty piece or one not ending in `]`: `Fluid entry [<piece>] must end with ']' character`. Fractions must therefore be given for all components or for none.
2. Remove the last character, split on `[`. Not exactly two parts: `Could not break [<piece without last char>] into name/fraction`.
3. Parse the number. The decimal separator is the first character of configuration `FLOAT_PUNCTUATION` (default `.`). Leading whitespace, a leading `+` and an exponent are accepted. Leftover characters: `fraction [<text>] was not converted fully`.
4. Outside [0, 1]: `fraction [<text>] was not converted to a value between 0 and 1 inclusive`.
5. Keep the component only if fraction > 10 * DBL_EPSILON, or if it is the only component. `Methane[1]&Ethane[0]` is therefore pure methane, including pure-fluid algorithms. Checked.

An empty bracket counts as 0, so `Methane[]&Ethane[0.5]` silently becomes pure ethane. Checked.
If all components are dropped the fluid name is empty and the lookup fails.
The remaining names are joined again with `&`.

### 3.3 Percent concentration for incompressible solutions (`src/CoolProp.cpp:138-242`)

Used when there are no brackets but the string contains both `-` and `%`, for example `MEG-20%`.

1. Split on `-`; not exactly two parts: `Format of incompressible solution string [<s>] is invalid, should be like "EG-20%"`.
2. Parse the number with `.` as separator regardless of configuration (checked). The remaining text must be exactly `%`, otherwise `Concentration [<part>] in incompressible solution string [<s>] is invalid, should be like "EG-20%"`.
3. Fraction = number x 0.01. There is no range check here; `MEG-150%` fails later in the state update.

`INCOMP::MEG[0.5]` and `INCOMP::MEG-50%` are identical. Checked. The fraction's meaning (mass, volume or mole) is fixed per fluid in the data file.

### 3.4 Finding a Helmholtz (HEOS) fluid by name (`src/Backends/Helmholtz/Fluids/FluidLibrary.cpp:375-390`)

A fluid is registered under: its exact canonical name, its CAS number, each alias, and the upper-case form of each alias.
Lower-case forms exist only if listed as aliases: `carbondioxide` works, `r134a` does not. Checked.

If the name is not found (`FluidLibrary.h:1323-1429`), a name ending in `-SRK` or `-PengRobinson` creates a cubic equation expressed as a Helmholtz fluid from the base fluid's critical temperature, critical pressure and acentric factor.
For fluids of the main library the gas constant is 8.3144598 J/mol/K; for fluids that exist only in the cubic library it is `R_U_CODATA`, with
v_c [L/mol] = 2.14107171795 * (Tc/pc * 1000) + 0.00773144012514 (pc in Pa), Tmin = 0.3 Tc, Tmax = 10 Tc, pmax = 100 pc.
`Propane-PengRobinson` is therefore close to, but not identical with, `PR::Propane` (0.8343202103695126 against 0.8343211601817351 kg/m3 at 320 K, 5e4 Pa). Checked.

Not found: `key [<name>] was not found in string_to_index_map in JSONFluidLibrary`.

Name rules of other backends:

| Backend | Lookup | Checked example |
|---|---|---|
| SRK, PR | Name is upper-cased, then searched among upper-case cubic names and aliases | `PR::Propane` works |
| PCSAFT | Exact match against names/aliases of its own list, no case folding | `PCSAFT::PROPANE` works, `PCSAFT::Propane` fails |
| INCOMP | Exact match | `INCOMP::water` fails |
| IF97, BOLLENGIER | Upper-cased name must be `WATER` or `H2O` | |

---

## 4. Backends and the state factory

### 4.1 Names (`src/DataStructures.cpp:804-908`)

Both the family name and the longer backend name are accepted.

| Family | Long name | Index | Purpose |
|---|---|---|---|
| HEOS | HelmholtzEOSBackend, HelmholtzEOSMixtureBackend | 1 | Multiparameter Helmholtz equations, pure fluids and mixtures (default) |
| REFPROP | - | 2 | Out of scope |
| INCOMP | IncompressibleBackend | 3 | Incompressible liquids and brines |
| IF97 | IF97Backend | 4 | IAPWS-IF97 water |
| TREND | TRENDBackend | 5 | Name reserved, no implementation |
| TTSE | TTSEBackend | 6 | Tabular, Taylor series |
| BICUBIC | BicubicBackend | 7 | Tabular, bicubic |
| SRK | SRKBackend | 8 | Soave-Redlich-Kwong |
| PR | PengRobinsonBackend | 9 | Peng-Robinson |
| VTPR | VTPRBackend | 10 | Volume-translated Peng-Robinson with UNIFAC |
| PCSAFT | PCSAFTBackend | 11 | PC-SAFT |
| SVDSBTL | SVDSBTLBackend | 12 | Spline tables compressed by SVD |
| GERG2004 | GERG2004Backend | 13 | GERG-2004 |
| GERG2008 | GERG2008Backend | 14 | GERG-2008 |
| BOLLENGIER | BollengierBackend | 15 | Bollengier water |

`A&B` composes a tabular backend A with a source backend B, split at the first `&`.
Names in the Helmholtz fluid list and those of GERG are different libraries.

### 4.2 Factory rules (`src/AbstractState.cpp:186-329`, `src/FactoryOptions.cpp`)

1. No names: `factory: fluid_names cannot be empty`. More than 256 components: error.
2. A suffix `?<JSON>` may follow the backend or exactly one fluid name. `?@path` reads the JSON from a file. Whitespace only counts as no options. Giving options in several places is an error.
3. Only TTSE, BICUBIC and SVDSBTL accept non-empty options. Others accept `{}` and otherwise fail with `This backend does not accept factory-string options. ...`. The message in the original points to an internal design document; the new library may use a clearer one.
4. Backend `?` or empty: a `::` inside the fluid string selects the backend; otherwise HEOS. More than one delimiter: `factory: the fluid string may contain only one '::' backend delimiter`.
5. TTSE, BICUBIC and SVDSBTL need a source backend and exactly one fluid.
6. IF97, BOLLENGIER and INCOMP need exactly one name.
7. SRK, PR and VTPR take the gas constant from configuration `R_U_CODATA`.
8. Unknown backend: `Invalid backend name [<name>] to factory function`.

### 4.3 Availability in PropsSI

TTSE and BICUBIC are refused by the high-level functions (`src/Backends/Tabular/TabularBackends.h:1153`), because each call would reload tables. SVDSBTL is refused unless `ALLOW_SVDSBTL_IN_PROPSSI` is true (`src/Backends/SVDSBTL/SVDSBTLBackend.cpp:374`).

---

## 5. Parameters

### 5.1 Table

Source: `src/DataStructures.cpp:19-114`, index order `include/CoolProp/DataStructures.h:64-179`. The table was generated from the DLL.
The index matters only for the flat interface and for tests. Index 0 is "invalid", 87 is "undefined"; neither has a name.
"Const" marks outputs that need no state update. IO = usable as input and output, O = output only.

| Index | Name | IO | Const | Units text | Meaning | Extra aliases |
|---|---|---|---|---|---|---|
| 1 | `gas_constant` | O | yes | J/mol/K | Molar gas constant | |
| 2 | `molar_mass` | O | yes | kg/mol | Molar mass | `M`, `molarmass`, `molemass` |
| 3 | `acentric` | O | yes | - | Acentric factor | |
| 4 | `rhomolar_reducing` | O | yes | mol/m^3 | Molar density at reducing point | |
| 5 | `rhomolar_critical` | O | yes | mol/m^3 | Molar density at critical point | |
| 6 | `T_reducing` | O | yes | K | Temperature at reducing point | |
| 7 | `T_critical` | O | yes | K | Critical temperature | `Tcrit` |
| 8 | `rhomass_reducing` | O | yes | kg/m^3 | Mass density at reducing point (always fails, bug B1) | |
| 9 | `rhomass_critical` | O | yes | kg/m^3 | Mass density at critical point | `rhocrit` |
| 10 | `p_critical` | O | yes | Pa | Critical pressure | `pcrit`, `Pcrit` |
| 11 | `p_reducing` | O | yes | Pa | Pressure at reducing point | |
| 12 | `T_triple` | O | yes | K | Triple-point temperature | `Ttriple` |
| 13 | `p_triple` | O | yes | Pa | Triple-point pressure (pure only) | `ptriple` |
| 14 | `T_min` | O | yes | K | Minimum temperature limit | `Tmin` |
| 15 | `T_max` | O | yes | K | Maximum temperature limit | `Tmax` |
| 16 | `P_max` | O | yes | Pa | Maximum pressure limit | `pmax` |
| 17 | `P_min` | O | yes | Pa | Minimum pressure limit | `pmin` |
| 18 | `dipole_moment` | O | yes | C-m | Dipole moment | |
| 19 | `HFORMATION` | O | yes | J/mol | Ideal-gas standard molar enthalpy of formation, 298.15 K | |
| 20 | `T` | IO | | K | Temperature | |
| 21 | `P` | IO | | Pa | Pressure | |
| 22 | `Q` | IO | | mol/mol | Molar vapour quality | |
| 23 | `Qmass` | IO | | kg/kg | Mass-basis vapour quality | |
| 24 | `Tau` | IO | | - | T_reducing / T | |
| 25 | `Delta` | IO | | - | rho / rho_reducing | |
| 26 | `Dmolar` | IO | | mol/m^3 | Molar density | |
| 27 | `Hmolar` | IO | | J/mol | Molar enthalpy | |
| 28 | `Smolar` | IO | | J/mol/K | Molar entropy | |
| 29 | `Cpmolar` | O | | J/mol/K | Molar isobaric heat capacity | |
| 30 | `Cp0molar` | O | | J/mol/K | Ideal-gas molar isobaric heat capacity | |
| 31 | `Cvmolar` | O | | J/mol/K | Molar isochoric heat capacity | |
| 32 | `Umolar` | IO | | J/mol | Molar internal energy | |
| 33 | `Gmolar` | O | | J/mol | Molar Gibbs energy | |
| 34 | `Helmholtzmolar` | O | | J/mol | Molar Helmholtz energy | |
| 35 | `Hmolar_residual` | O | | J/mol | Residual molar enthalpy | |
| 36 | `Smolar_residual` | O | | J/mol/K | Residual molar entropy at (T, rho) | |
| 37 | `Gmolar_residual` | O | | J/mol | Residual molar Gibbs energy | |
| 38 | `Hmolar_idealgas` | O | | J/mol | Ideal-gas molar enthalpy | |
| 39 | `Smolar_idealgas` | O | | J/mol/K | Ideal-gas molar entropy at (T, rho) | |
| 40 | `Umolar_idealgas` | O | | J/mol | Ideal-gas molar internal energy | |
| 41 | `Dmass` | IO | | kg/m^3 | Mass density | `D` |
| 42 | `Hmass` | IO | | J/kg | Specific enthalpy | `H` |
| 43 | `Smass` | IO | | J/kg/K | Specific entropy | `S` |
| 44 | `Cpmass` | O | | J/kg/K | Isobaric heat capacity | `C` |
| 45 | `Cp0mass` | O | | J/kg/K | Ideal-gas isobaric heat capacity | |
| 46 | `Cvmass` | O | | J/kg/K | Isochoric heat capacity | `O` |
| 47 | `Umass` | IO | | J/kg | Specific internal energy | `U` |
| 48 | `Gmass` | O | | J/kg | Specific Gibbs energy | `G` |
| 49 | `Helmholtzmass` | O | | J/kg | Specific Helmholtz energy | |
| 50 | `Hmass_idealgas` | O | | J/kg | Ideal-gas specific enthalpy | |
| 51 | `Smass_idealgas` | O | | J/kg/K | Ideal-gas specific entropy | |
| 52 | `Umass_idealgas` | O | | J/kg | Ideal-gas specific internal energy | |
| 53 | `viscosity` | O | | Pa-s | Viscosity | `V` |
| 54 | `conductivity` | O | | W/m/K | Thermal conductivity | `L` |
| 55 | `surface_tension` | O | | N/m | Surface tension | `I` |
| 56 | `Prandtl` | O | | - | Prandtl number | |
| 57 | `speed_of_sound` | O | | m/s | Speed of sound | `A` |
| 58 | `isothermal_compressibility` | O | | 1/Pa | Isothermal compressibility | |
| 59 | `isobaric_expansion_coefficient` | O | | 1/K | Isobaric expansion coefficient | |
| 60 | `isentropic_expansion_coefficient` | O | | - | Isentropic expansion coefficient | |
| 61 | `fundamental_derivative_of_gas_dynamics` | O | | - | Fundamental derivative | |
| 62 | `alphar` | O | | - | Residual reduced Helmholtz energy | |
| 63 | `dalphar_dtau_constdelta` | O | | - | d alphar / d tau | |
| 64 | `dalphar_ddelta_consttau` | O | | - | d alphar / d delta | |
| 65 | `alpha0` | O | | - | Ideal reduced Helmholtz energy | |
| 66 | `dalpha0_dtau_constdelta` | O | | - | d alpha0 / d tau | |
| 67 | `dalpha0_ddelta_consttau` | O | | - | d alpha0 / d delta | |
| 68 | `d2alpha0_ddelta2_consttau` | O | | - | second delta derivative of alpha0 | |
| 69 | `d3alpha0_ddelta3_consttau` | O | | - | third delta derivative of alpha0 | |
| 70 | `Bvirial` | O | | - (really m^3/mol) | Second virial coefficient | |
| 71 | `Cvirial` | O | | - (really m^6/mol^2) | Third virial coefficient | |
| 72 | `dBvirial_dT` | O | | - (really m^3/mol/K) | dB/dT | |
| 73 | `dCvirial_dT` | O | | - (really m^6/mol^2/K) | dC/dT | |
| 74 | `Z` | O | | - | Compressibility factor | |
| 75 | `PIP` | O | | - | Phase identification parameter | |
| 76 | `fraction_min` | O | yes | - | Minimum fraction of an incompressible solution | |
| 77 | `fraction_max` | O | yes | - | Maximum fraction | |
| 78 | `T_freeze` | O | yes | K | Freezing temperature | |
| 79 | `GWP20` | O | yes | - | 20-year global warming potential | |
| 80 | `GWP100` | O | yes | - | 100-year global warming potential | |
| 81 | `GWP500` | O | yes | - | 500-year global warming potential | |
| 82 | `FH` | O | yes | - | Flammability hazard | |
| 83 | `HH` | O | yes | - | Health hazard | |
| 84 | `PH` | O | yes | - | Physical hazard | |
| 85 | `ODP` | O | yes | - | Ozone depletion potential | |
| 86 | `Phase` | O | | - | Phase index as a number (section 8) | |

### 5.2 Name lookup

- Every name and alias above is also registered in full upper case (`HMASS`, `TCRIT`, `VISCOSITY`). When two upper-case forms collide, the first registration wins.
- Mixed forms such as `hmass` or `t` are unknown.
- Unknown name: `Your input name [<name>] is not valid in get_parameter_index (names are case sensitive)`.
- `parameter_list` returns all registered keys, including aliases and upper-case forms, sorted ordinally and joined with a comma.
- `get_parameter_information(name, kind)` has kinds `IO`, `short`, `long`, `units`. Another kind: `Bad info string [<kind>] to get_parameter_information`. An alias returns the data of its parameter (`D`, `short` gives `Dmass`).

---

## 6. Input pairs

Source: `include/CoolProp/DataStructures.h:293-470`, `src/DataStructures.cpp:507-789`.

The caller may give the two inputs in either order; they are swapped to the canonical order below.
Any combination not listed is invalid, for example mass enthalpy with molar entropy, the same key twice, `H` with `U`, or `Tau` with `Delta`.

| Index | Short name | First value | Second value |
|---|---|---|---|
| 1 | QT_INPUTS | Q | T |
| 2 | QmassT_INPUTS | Qmass | T |
| 3 | PQ_INPUTS | P | Q |
| 4 | PQmass_INPUTS | P | Qmass |
| 5 | QS_INPUTS | Q | Smolar |
| 6 | QmassS_INPUTS | Qmass | Smolar |
| 7 | QS_INPUTS (name shared with 5) | Q | Smass |
| 8 | QmassS_INPUTS (shared with 6) | Qmass | Smass |
| 9 | HQ_INPUTS | Hmolar | Q |
| 10 | HQmass_INPUTS | Hmolar | Qmass |
| 11 | HQ_INPUTS (shared with 9) | Hmass | Q |
| 12 | HQmass_INPUTS (shared with 10) | Hmass | Qmass |
| 13 | DmolarQ_INPUTS | Dmolar | Q |
| 14 | DmolarQmass_INPUTS | Dmolar | Qmass |
| 15 | DmassQ_INPUTS | Dmass | Q |
| 16 | DmassQmass_INPUTS | Dmass | Qmass |
| 17 | PT_INPUTS | P | T |
| 18 | DmassT_INPUTS | Dmass | T |
| 19 | DmolarT_INPUTS | Dmolar | T |
| 20 | HmolarT_INPUTS | Hmolar | T |
| 21 | HmassT_INPUTS | Hmass | T |
| 22 | SmolarT_INPUTS | Smolar | T |
| 23 | SmassT_INPUTS | Smass | T |
| 24 | TUmolar_INPUTS | T | Umolar |
| 25 | TUmass_INPUTS | T | Umass |
| 26 | DmassP_INPUTS | Dmass | P |
| 27 | DmolarP_INPUTS | Dmolar | P |
| 28 | HmassP_INPUTS | Hmass | P |
| 29 | HmolarP_INPUTS | Hmolar | P |
| 30 | PSmass_INPUTS | P | Smass |
| 31 | PSmolar_INPUTS | P | Smolar |
| 32 | PUmass_INPUTS | P | Umass |
| 33 | PUmolar_INPUTS | P | Umolar |
| 34 | HmassSmass_INPUTS | Hmass | Smass |
| 35 | HmolarSmolar_INPUTS | Hmolar | Smolar |
| 36 | SmassUmass_INPUTS | Smass | Umass |
| 37 | SmolarUmolar_INPUTS | Smolar | Umolar |
| 38 | DmassHmass_INPUTS | Dmass | Hmass |
| 39 | DmolarHmolar_INPUTS | Dmolar | Hmolar |
| 40 | DmassSmass_INPUTS | Dmass | Smass |
| 41 | DmolarSmolar_INPUTS | Dmolar | Smolar |
| 42 | DmassUmass_INPUTS | Dmass | Umass |
| 43 | DmolarUmolar_INPUTS | Dmolar | Umolar |

Lookup by short name returns the molar pair for the shared names. Checked: `QS_INPUTS` = 5, `HQ_INPUTS` = 9, `HmassQ_INPUTS` = not found.

### 6.1 Conversion to molar inputs (`src/AbstractState.cpp:357-490`)

The Helmholtz-type backends convert mass pairs first: density is divided by M; h, s and u are multiplied by M.
`HmassT` and `TUmass` are **not** converted, so PropsSI with `H,T` or `U,T` fails with `This pair of inputs [HmassT_INPUTS] is not yet supported`, although `Hmolar,T` and `Umolar,T` work. Checked (bug B5).

### 6.2 Pairs each backend solves

| Backend | Supported pairs |
|---|---|
| HEOS (after conversion) | PT, DmolarT, SmolarT, HmolarT, TUmolar, DmolarP, DmolarH/S/Umolar, HmolarP, PSmolar, PUmolar, HmolarSmolar, QT, PQ, QSmolar, HmolarQ, DmolarQ (`HelmholtzEOSMixtureBackend.cpp:1606-1727`). `SmolarUmolar` is not solved. |
| INCOMP | PT, DmassP, PSmass, HmassP, and QT with Q = 0 only (`Incompressible/IncompressibleBackend.cpp:100-137`) |
| IF97 | PT, PQ, QT, HmolarP, HmassP, PSmolar, PSmass, HmolarSmolar, HmassSmass (`IF97/IF97Backend.h:207-321`) |

Mixtures support only part of these; see the mixture and flash documents.
Unsupported: `This pair of inputs [<short name>] is not yet supported`.

### 6.3 Vapour quality (`src/AbstractState.cpp:864-1005`)

Before any flash with a quality: `Input vapor quality [Q] must be between 0 and 1, got <value>` unless 0 <= Q <= 1 (NaN also fails). The state is left untouched.

Conversions between molar quality Q and mass quality w, with M_L and M_V the molar masses of the saturated phases:

- w = Q M_V / (Q M_V + (1 - Q) M_L). For Q = 0, Q = 1 and pure fluids w = Q.
- Output `Qmass` outside two-phase: `Qmass requires a two-phase state (0 <= Q <= 1)`.
- **Mass quality as input, pure or pseudo-pure**: used directly as molar quality.
- **Mass quality as input, mixture**: Q must be found iteratively, because M_L and M_V depend on it.
  1. Outside [0, 1]: `Qmass out of range [0,1]: <value>`. Exactly 0 or 1: flash directly.
  2. Find the root of w(Q) - w_target on [1e-12, 1 - 1e-12] with the TOMS 748 bracketing method, 48-bit tolerance, at most 50 iterations, one full flash per evaluation.
  3. Take the midpoint of the final bracket and run one last flash there.

Checked: equimolar methane/ethane, 200 K, w = 0.5 gives Q = 0.5903625430082085.

---

## 7. Derivative strings

### 7.1 Syntax (`src/DataStructures.cpp:232-363`)

| Kind | Form | Example |
|---|---|---|
| First partial derivative | `d(A)/d(B)\|C` | `d(Hmass)/d(T)\|P` |
| Along saturation | `d(A)/d(B)\|sigma` | `d(P)/d(T)\|sigma` |
| Second partial derivative | `d(d(A)/d(B)\|C)/d(D)\|E` | `d(d(P)/d(Dmolar)\|T)/d(Dmolar)\|T` |

Rules:

- Exactly one `|` and exactly one `/` for the first two kinds.
- The name is the text between the first `(` and the next `)`. The parenthesis may not be the first character, but the letters before it are not checked: `x(P)/y(Dmolar)|T` is accepted, `(P)/d(Dmolar)|T` is not. Checked.
- `sigma` is accepted in any case. The other names follow the normal case rules (`|p` fails).
- For the second derivative the string is split at the last `|` and the last `/`; what lies between the outermost parentheses on the left must be a valid first derivative.

### 7.2 First partial derivatives

Temperature and molar density are the independent variables. For any three quantities

(dA/dB)_C = (A_T C_rho - A_rho C_T) / (B_T C_rho - B_rho C_T)

with A_T = (dA/dT)_rho and A_rho = (dA/drho)_T (`src/AbstractState.cpp:1066-1236`).
Reference named in the source: M. Thorade and A. Saadat, "Partial derivatives of thermodynamic state properties for dynamic simulation", Environ. Earth Sci. 70(8), 3497-3503 (2013), doi 10.1007/s12665-013-2394-z.

Write a = alpha0 + alphar, subscripts for tau/delta derivatives, R the gas constant, rho in mol/m3:

| Quantity | A_T | A_rho |
|---|---|---|
| T | 1 | 0 |
| rho (molar) | 0 | 1 |
| rho (mass) | 0 | M |
| p | rho R (1 + delta alphar_d - tau delta alphar_dt) | R T (1 + 2 delta alphar_d + delta^2 alphar_dd) |
| h | R [-tau^2 (alpha0_tt + alphar_tt) + 1 + delta alphar_d - tau delta alphar_dt] | (R T / rho)(tau delta alphar_dt + delta alphar_d + delta^2 alphar_dd) |
| s | -(R / T) tau^2 (alpha0_tt + alphar_tt) | -(R / rho)(1 + delta alphar_d - tau delta alphar_dt) |
| u | -R tau^2 (alpha0_tt + alphar_tt) | (R T / rho) tau delta alphar_dt |
| g = h - T s | h_T - s - T s_T | h_rho - T s_rho |
| tau | -T_r / T^2 | 0 |
| delta | 0 | 1 / rho_r |

Mass-basis h, s, u and g are divided by M. `Cvmolar/Cvmass`, `Cpmolar/Cpmass` and `speed_of_sound` are also supported; their T and rho derivatives follow by differentiating the definitions in section 9 and need third derivatives of a.
All other parameters: `input to get_dT_drho[<name>] is invalid`.

Checked with finite differences for water at 500 K, 1 MPa: d(A)/d(T)|P = 0.64609619 against 0.64609621.

### 7.3 Second partial derivatives (`src/AbstractState.cpp:1237-1376`)

Differentiate the quotient of 7.2 with respect to T and rho by the quotient rule, giving F_T and F_rho for F = (dA/dB)_C, then

(dF/dD)_E = (F_T E_rho - F_rho E_T) / (D_T E_rho - D_rho E_T).

Only T, molar or mass density, tau, delta, p, h, s and u are accepted here. `G`, `Cv`, `Cp` and `A` fail with `input to get_dT_drho_second_derivatives[<name>] is invalid`.
Checked: d2h/dT2 at constant p, water 500 K 1 MPa: -3.8272356 against a finite difference of -3.8272367.

### 7.4 Derivatives along the saturation curve (`src/Backends/Helmholtz/HelmholtzEOSMixtureBackend.cpp:4375-4434`)

Pure and pseudo-pure (Clapeyron): dT/dp = T (v_V - v_L) / (h_V - h_L).

Mixtures: along the bubble curve (Q = 0) with weights w_i = y_i, or the dew curve (Q = 1) with weights w_i = x_i:

dT/dp = - [sum_i w_i (d ln phi_i^L/dp - d ln phi_i^V/dp)] / [sum_i w_i (d ln phi_i^L/dT - d ln phi_i^V/dT)]

at fixed phase composition (Gernert, thesis, Eqs. 3.96 and 3.97). For another Q:
`calc_first_saturation_deriv requires Q==0 (bubble) or Q==1 (dew) for mixtures; got Q=<Q>`.

Then for a quantity y:

- dy/dT = (dy/dT)_p + (dy/dp)_T / (dT/dp)
- dy/dp = (dy/dp)_T + (dy/dT)_p (dT/dp)

The denominator must be T or P, otherwise `Not possible to take first saturation derivative with respect to <name>`.
For 0 < Q < 1 of a pure fluid the original evaluates the partial derivatives at the mixed density, which gives wrong numbers (bug B2). A state from single-phase inputs gives an error.

A second derivative along saturation exists in the low-level interface only, for p twice (`:4435-4461`). It is the total p-derivative of the dy/dp expression above, with the Clapeyron slope differentiated analytically.

---

## 8. Phases

### 8.1 Names and numbers (`src/DataStructures.cpp:371-381`, `src/CoolProp.cpp:1319`)

| Index | Name from PhaseSI | Name for input hints |
|---|---|---|
| 0 | liquid | phase_liquid |
| 1 | supercritical | phase_supercritical |
| 2 | supercritical_gas | phase_supercritical_gas |
| 3 | supercritical_liquid | phase_supercritical_liquid |
| 4 | critical_point | phase_critical_point |
| 5 | gas | phase_gas |
| 6 | twophase | phase_twophase |
| 7 | unknown | phase_unknown |
| 8 | not_imposed | phase_not_imposed |

`PropsSI("Phase", ...)` returns the index as a number.

### 8.2 Naming of states

Helmholtz, pure fluid (`HelmholtzEOSMixtureBackend.cpp:216-255`):

| Condition | Phase |
|---|---|
| p > pc and T > Tc | supercritical |
| p > pc and T <= Tc | supercritical_liquid |
| p <= pc and T > Tc | supercritical_gas |
| otherwise rho > rho_c | liquid |
| otherwise | gas |
| T and p both within 1e-10 relative of the critical point (PT input) | critical_point |

Saturated states, including Q = 0 and Q = 1, are always `twophase`. Checked.
Mixtures: single-phase states are `liquid` when rho > rho_reducing, otherwise `gas`; they are never called supercritical.

IF97 (`src/Backends/IF97/IF97Backend.h:95-165`) uses the same T-p map. It names `critical_point` when |T - Tc| < 3.3e-6 K and |p - pc| < 3.3e-5 Pa, and `twophase` when p is within a relative 3.3e-5 of psat(T). With PT inputs that last case is an error unless a liquid or gas phase is imposed.
Incompressible fluids are always liquid internally, but asking for the phase fails with `This backend does not implement calc_phase function`. Checked.

### 8.3 Imposing a phase in an input name (`src/CoolProp.cpp:542-584`)

An input name may carry a phase after `|`: `T|liquid`, `P|phase_gas`, `T|iphase_gas`. The prefix `phase_` is added, and `iphase_` is replaced by `phase_`.

| Condition | Error |
|---|---|
| Backend INCOMP | `Cannot set phase on Incompressible Fluid; always liquid phase` |
| Backend IF97 | `Can't set phase on IF97 Backend` |
| TTSE, BICUBIC, VTPR | similar refusal |
| More than one vertical bar | `Invalid phase format: "<text>"` |
| Unknown phase | `Phase string "<phase>" is not a valid phase` |
| Phase on both inputs | `Phase can only be specified on one of the input key strings` |

Imposing a phase skips phase determination and all the limit checks tied to it, so metastable states can be calculated. If the density solver finds no root, the solver error is reported.

---

## 9. How each output is computed

For Helmholtz-type backends in a homogeneous state (`src/AbstractState.cpp:555-1005`, `HelmholtzEOSMixtureBackend.h:683-770`). tau = T_r / T and delta = rho / rho_r use the reducing state cached at the last update.

| Output | Definition |
|---|---|
| p | rho R T (1 + delta alphar_d); for p,T input the given p is returned |
| h | R T [1 + tau (alpha0_t + alphar_t) + delta alphar_d] |
| s | R [tau (alpha0_t + alphar_t) - alpha0 - alphar] |
| u | R T tau (alpha0_t + alphar_t) |
| Cv | -R tau^2 (alpha0_tt + alphar_tt) |
| Cp | Cv + R (1 + delta alphar_d - delta tau alphar_dt)^2 / (1 + 2 delta alphar_d + delta^2 alphar_dd) |
| Cp0 (ideal gas) | R (1 - tau^2 alpha0_tt) |
| speed of sound c | c^2 = (R T / M) (Cp / Cv) (1 + 2 delta alphar_d + delta^2 alphar_dd) |
| Ideal-gas h, s, u | R T (1 + tau alpha0_t); R (tau alpha0_t - alpha0); R T tau alpha0_t, all at the state's T **and rho** |
| Residual h, s | R T (tau alphar_t + delta alphar_d); R (tau alphar_t - alphar) |
| Residual g | h_res - T s_res, i.e. R T (alphar + delta alphar_d) |
| g, Helmholtz energy | h - T s; u - T s |
| Z | p / (rho R T) |
| Prandtl | cp_mass mu / k |
| isothermal_compressibility | (1/rho)(drho/dp)_T |
| isobaric_expansion_coefficient | -(1/rho)(drho/dT)_p |
| isentropic_expansion_coefficient | (rho/p)(dp/drho)_s |
| fundamental derivative Gamma | 1 + rho / (2 c^2) (d2p/drho2)_s on a mass basis (P. Colonna et al., Fluid Phase Equilib. (2010), Eq. 1) |
| PIP | 2 - rho [ (d2p/drho dT) / (dp/dT)_rho - (d2p/drho2)_T / (dp/drho)_T ] (G. Venkatarathnam and L. R. Oellrich, "Identification of the phase of a fluid using partial derivatives of pressure, volume, and temperature without reference to saturation properties", Fluid Phase Equilib. (2011)) |
| Bvirial | alphar_d(tau, delta = 1e-12) / rho_r |
| Cvirial | alphar_dd(tau, delta = 1e-12) / rho_r^2 |
| dBvirial_dT, dCvirial_dT | mixed derivatives alphar_dt, alphar_ddt at delta = 1e-12, times -T_r / T^2, same density factors |

The virial evaluation point delta = 1e-12 must be kept to obtain the same numbers (`HelmholtzEOSMixtureBackend.cpp:1828-1843`).

Two-phase states:

| Output | Behaviour for 0 < Q < 1 |
|---|---|
| h, s, u, g, 1/rho | Lever rule between saturated phases with molar Q |
| Cpmass, Cvmass, compressibility, PIP, alphar, partial derivatives | Evaluated **silently at the mixed density**; physically meaningless. Water at 300 K, Q = 0.5 gives Cpmass = 2069.6051. Checked. |
| speed_of_sound | `Speed of sound is not defined for two-phase states because it depends on the distribution of phases.` |
| viscosity, conductivity, Prandtl | `Viscosity is not defined for two-phase states (Q = 0.5); evaluate the saturated liquid (Q = 0) or vapor (Q = 1) instead` and equivalent |
| surface_tension | Allowed only in two-phase: outside, `surface tension is only defined within the two-phase region; Try PQ or QT inputs` |

At Q = 0 or 1 the values are those of the saturated phase, because the mixed density equals the saturated density.

Quality reported for a homogeneous state:

| Backend | `Q` |
|---|---|
| HEOS, SRK, PR, IF97 | -1 |
| PCSAFT | 0 for a gas state (checked) |
| INCOMP | -infinity, with an empty error text |

INCOMP is mass based. Molar outputs fail with messages such as `Hmolar / hmolar is not defined for the INCOMP backend; use Hmass / hmass instead.` (`IncompressibleBackend.h:197-217`). Cv equals Cp. h and s are zero at 293.15 K, 101325 Pa and the current composition.

---

## 10. Constant ("trivial") outputs

These need no state update (`src/AbstractState.cpp:491-554`).

### 10.1 HEOS

z_i is the mole fraction and N the number of components.

| Output | Pure or pseudo-pure | Mixture |
|---|---|---|
| T_triple, p_triple, T_min, T_max, P_max, molar_mass | Data file | Sum of z_i times component value |
| P_min | Same as p_triple | Same |
| T_critical, p_critical, rho critical | With a superancillary and `ENABLE_SUPERANCILLARIES`: the **numerical** critical point of the equation; otherwise the data file | The single stable critical point; otherwise `critical point finding routine found <n> stable critical points (<m> in total)` |
| T_reducing, rhomolar_reducing, p_reducing | Data file | Reducing function (see mixture document) |
| gas_constant | The equation's own R | `R_U_CODATA` when `NORMALIZE_GAS_CONSTANTS`, else sum of z_i R_i |
| acentric | Data file | Error |
| GWP20/100/500, ODP | Data file; missing or negative is an error | Error |
| FH, HH, PH | Data file | Value of the **first component** |
| HFORMATION | Data file section `INFO.STANDARD_STATE` | Error |
| dipole_moment, fraction_min, fraction_max, T_freeze | Not available | Not available |

The triple temperature and pressure are those of the saturated-liquid minimum state in the data file (`sat_min_liquid`).

The numerical critical point differs slightly from the published one. Water: T_critical = 647.0959999999873 K, p_critical = 22063999.999997754 Pa, rhomolar_critical = 17873.72794440601 mol/m3 against 647.096, 22064000 and 17873.72799560906 with superancillaries off. Checked. Pseudo-pure fluids have no superancillary.

### 10.2 Cubic backends (`src/Backends/Cubics/CubicBackend.h:155-245`)

| Output | Value |
|---|---|
| T_critical, p_critical, acentric (pure) | Cubic data file |
| rhomolar_critical (pure) | 1 / (Zc R Tc / pc - c), Zc = 1/3 for SRK, 0.307401308698703848 for PR, c the volume translation. Other cubics use the 2.14107171795 fit of 3.4. |
| P_max | 100 max(pc_i) |
| p_triple, P_min | 0.01 min(pc_i) |
| T_min | 0.3 min(Tc_i) |
| T_max | 10 max(Tc_i) |

T_min, T_max, P_max and p_triple are search bounds, not physical limits.

### 10.3 Other backends

- **IF97**: constants of IAPWS-IF97. gas_constant = R_specific x molar mass.
- **INCOMP**: T_min, T_max, fraction_min, fraction_max from the data file. T_freeze at the current pressure and composition.
- **PCSAFT**: molar_mass works, critical point is not available. Checked.

---

## 11. Other public functions

### 11.1 Props1SI(a, b) (`src/CoolProp.cpp:903-928`)

Returns a constant output. The two arguments may come in either order; each is tested by trying to construct a state from it.

| Situation | Result |
|---|---|
| Both are fluids | `Both inputs to Props1SI [<b>,<a>] are valid fluids` |
| Neither is | `Neither input to Props1SI [<b>,<a>] is a valid fluid` |
| One fluid | `PropsSI(output, "", 0, "", 0, fluid)` |
| That fails | `Unable to use input parameter [<output>] in Props1SI for fluid <fluid>; error was <inner>` |

The names appear in reverse argument order in the first two messages. Checked. Asking for a non-constant output such as `T` fails.
`Props1SImulti` is the array form with empty input names.

### 11.2 PhaseSI (`src/CoolProp.cpp:1342`)

Evaluates `Phase` and returns the name from 8.1. On failure it returns `unknown: <error text>` and clears the stored error.

### 11.3 is_valid_fluid_string (`src/CoolProp.cpp:958`)

True when a state can be constructed. No update is done.

### 11.4 saturation_ancillary(fluid, output, Q, input, value) (`src/CoolProp.cpp:972`)

Evaluates the fitted ancillary equations of a HEOS pure fluid without solving phase equilibrium. Density is molar only: `D` fails with `calc of Dmass given T is invalid in calc_saturation_ancillary`.
Checked, water at 300 K, Q = 0: P = 3536.7902178278564 Pa, Dmolar = 55316.37343757333 mol/m3.

### 11.5 Adding fluids at run time (`src/CoolProp.cpp:713-737`)

`add_fluids_as_JSON(backend, json)` accepts HEOS, SRK or PR, PCSAFT and INCOMP (object or array). Otherwise
`You have provided an invalid backend [<b>] to add_fluids_as_JSON; valid options are SRK, PR, HEOS, PCSAFT, INCOMP`.
An existing fluid is refused unless `OVERWRITE_FLUIDS` is true.

### 11.6 Temperature helpers (`src/CoolPropLib.cpp`)

T_F = 1.8 T_K - 459.67 and T_K = (T_F + 459.67) x 5/9.

---

## 12. Reference states

Enthalpy and entropy have an arbitrary zero. It is moved by adding a1 + a2 tau to alpha0, which changes only h, s, u, g and a (`include/CoolProp/fluids/Helmholtz.h:979-1030`):

s_new = s_old - R a1, h_new = h_old + R T_r a2.

### 12.1 By name: set_reference_stateS(fluid, name) (`src/CoolProp.cpp:1017-1147`)

| Name | Requirement | State | Target |
|---|---|---|---|
| IIR | T_triple <= 273.15 K | Saturated liquid, 273.15 K | h = 200000 J/kg, s = 1000 J/kg/K |
| ASHRAE | T_triple <= 233.15 K | Saturated liquid, 233.15 K | h = 0, s = 0 |
| NBP | p_triple <= 101325 Pa | Saturated liquid, 101325 Pa | h = 0, s = 0 |
| DEF | | | Remove the user offset; back to the data-file reference |
| RESET | | | Intended to remove the offset, but does nothing (bug B3) |

With dh = h - h_target and ds = s - s_target in mass units at the current reference:

a1 increment = ds / (R/M), a2 increment = -dh / ((R/M) T_r).

Increments are **added** to an offset already in place. This is right, because dh and ds are measured from the current reference. Names are case sensitive. Otherwise: `Reference state string is invalid: [<name>]`.

Requirement errors, for example: `Cannot use IIR reference state; Ttriple [273.16] is greater than 273.15 K`. Water allows only NBP. Carbon dioxide allows IIR and ASHRAE but not NBP.

Accepted fluid strings: no prefix, or a HEOS prefix, with one library fluid. Mixtures and predefined mixtures fail in the fluid lookup. GERG is refused as not implemented. Others: `Cannot set the reference state for the [<backend>] backend (fluid string [<s>]); only the HEOS and REFPROP backends are supported ...`.

### 12.2 By value: set_reference_stateD(fluid, T, rhomolar, h0, s0) (`src/CoolProp.cpp:1148-1191`)

Uses the state at (T, rhomolar) and molar targets h0, s0: a1 increment = ds / R, a2 increment = -dh / (R T_r).
A backend prefix is **not** removed, so `HEOS::Propane` fails with a key error. Checked.

### 12.3 Effects

- The change is global and affects every state created later for that library fluid, including mixtures containing it.
- The stored h and s of the anchor, reducing, critical and triple-point states are recalculated, because flash algorithms use them as references. For Water and CarbonDioxide the reducing and critical states are evaluated at 1.00001 times T and rho to stay clear of the critical point (`FluidLibrary.cpp:87-150`).
- A non-finite offset is refused: `Not possible to set reference state for fluid <name> because offset values are NAN`.
- After NBP, h at the reference state is about 1e-11 J/kg rather than exactly 0, so tests need an absolute tolerance.

---

## 13. Information strings

### 13.1 Global (`src/CoolProp.cpp:1193-1233`)

| Key | Result |
|---|---|
| version | `8.1.0` |
| gitrevision | Commit id of the build |
| errstring, warnstring | Last error or warning; reading clears it |
| FluidsList, fluids_list, fluidslist | HEOS fluid names in load order (the data-file order), joined with `LIST_STRING_DELIMITER` |
| incompressible_list_pure, incompressible_list_solution | Names, always joined with a comma. The lists contain example fluids such as `ExamplePure`. |
| predefined_mixtures | Keys sorted ordinally, both spellings |
| mixture_binary_pairs_list | `CAS1&CAS2` keys |
| parameter_list | See 5.2 |
| cubic_fluids_list | Upper-case names |
| cubic_fluids_schema, pcsaft_fluids_schema | JSON schema text |
| HOME | User profile directory; on Windows `USERPROFILE`, else `HOMEDRIVE` + `HOMEPATH`, else empty |
| REFPROP_version | Out of scope |

Other: `Input parameter [<key>] is invalid`.

### 13.2 Per fluid: get_fluid_param_string(fluid, key)

HEOS (`HelmholtzEOSMixtureBackend.cpp:256-319`). For a mixture the **first component** is described, so `R410A.mix`, `name` gives `R32`. Checked.

| Key | Result |
|---|---|
| name, formula, ASHRAE34, SMILES or smiles | Text from the data file; `N/A` if missing |
| CAS, CAS_number | CAS number |
| REFPROPName, REFPROP_name, REFPROPname | REFPROP name |
| aliases / aliases_bar | Aliases joined with the list delimiter / with a vertical bar |
| BibTeX-EOS, -CP0, -VISCOSITY, -CONDUCTIVITY, -SURFACE_TENSION, -MELTING_LINE | Literature key, possibly empty |
| Anything starting with `pure` | `true` or `false`. Pseudo-pure fluids give `false`. |
| INCHI, InChI, INCHI_STRING | InChI |
| INCHI_Key, InChIKey, INCHIKEY | InChI key |
| CHEMSPIDER_ID | Integer, -1 if missing |
| JSON | The whole fluid record inside an array |

Other: `fluid parameter [<key>] is invalid`.

Cubic backends know only `name` (upper case), `aliases`, `CAS`, `CAS_number`, `pure...` and `JSON`; the rest gives "not available for cubic backends" (`CubicBackend.cpp:98-134`). INCOMP knows only `long_name`, and it returns the short name. IF97 and PCSAFT give `fluid_param_string has not been implemented for this backend`.

---

## 14. Predefined mixtures and binary-pair data

### 14.1 Predefined mixtures (`src/Backends/Helmholtz/MixtureParameters.cpp:16-75`)

- Data: `dev/mixtures/predefined_mixtures.json` with fluid names and mole fractions.
- The key is the mixture name plus `.mix`, and that text in full upper case. `R410A.mix` and `R410A.MIX` work, `r410a.mix` does not. Checked.
- `R410A.mix` (a mixture model) is not `R410A` (a pseudo-pure fluid): 2.947322388373633 against 2.947304301269727 kg/m3 at 300 K, 1e5 Pa.
- Recognised only as the single name of a HEOS state; not as part of a larger mixture and not with cubic backends. Checked.

### 14.2 Binary interaction data

- Data: `dev/mixtures/mixture_binary_pairs.json`, `dev/mixtures/mixture_departure_functions.json`.
- A pair is keyed by its two CAS numbers in sorted order. If the same pair occurs several times the last record wins. Reading a pair in the opposite order inverts betaT and betaV.
- Missing pair: `Could not match the binary pair [<CAS1>,<CAS2>] - for now this is an error.` This includes a fluid mixed with itself.
- Readable keys: name1, name2, BibTeX, function, type, F, xi, zeta, gammaT, gammaV, betaT, betaV (numbers with 16 significant digits).

### 14.3 apply_simple_mixing_rule(id1, id2, rule)

Creates estimated parameters. In both rules betaT = betaV = 1, F = 0 and no departure function.

- `Lorentz-Berthelot`: gammaT = gammaV = 1.
- `linear`: gammaT = 0.5 (Tc1 + Tc2) / sqrt(Tc1 Tc2) and gammaV = 4 (1/rho1 + 1/rho2) / (rho1^(-1/3) + rho2^(-1/3))^3, with rho the critical molar densities.

An existing pair is replaced only when `OVERWRITE_BINARY_INTERACTION` is true. Names with two hyphens are mishandled (bug B4).

---

## 15. Configuration

One process-wide set of typed values. Sources: `include/CoolProp/detail/configuration_keys.h:10-119`, `src/Configuration.cpp`.

| Key | Type | Default | Effect |
|---|---|---|---|
| NORMALIZE_GAS_CONSTANTS | bool | true | Mixtures use `R_U_CODATA` instead of the weighted component values |
| CRITICAL_WITHIN_1UK | bool | true | T within 1e-6 K of the maximum saturation temperature counts as critical |
| CRITICAL_SPLINES_ENABLED | bool | true | Use density splines near the critical point |
| SAVE_RAW_TABLES | bool | false | Also write uncompressed tables |
| ALTERNATIVE_TABLES_DIRECTORY | text | empty | Root folder of tables; default `<home>/.CoolProp/Tables` |
| ALTERNATIVE_SVDTABLES_DIRECTORY | text | empty | Same for SVDSBTL; default `<home>/.CoolProp/SVDTables` |
| MAXIMUM_TABLE_DIRECTORY_SIZE_IN_GB | number | 1.0 | Limit for the table folder |
| DONT_CHECK_PROPERTY_LIMITS | bool | false | Skip melting-line, minimum-temperature and saturation-range checks (section 16) |
| HENRYS_LAW_TO_GENERATE_VLE_GUESSES | bool | false | Henry's law guesses for dew points of water mixtures |
| PHASE_ENVELOPE_STARTING_PRESSURE_PA | number | 100.0 | First pressure of a phase envelope |
| R_U_CODATA | number | 8.31446261815324 | Universal gas constant, J/mol/K |
| VTPR_UNIFAC_PATH | text | empty | Folder with UNIFAC data, must end with a slash |
| SPINODAL_MINIMUM_DELTA | number | 0.5 | Lowest reduced density when tracing the spinodal |
| OVERWRITE_FLUIDS | bool | false | Allow replacing a library fluid |
| OVERWRITE_DEPARTURE_FUNCTION | bool | false | Allow replacing a departure function |
| OVERWRITE_BINARY_INTERACTION | bool | false | Allow replacing a binary pair |
| USE_GUESSES_IN_PROPSSI | bool | false | Section 2.5 |
| ASSUME_CRITICAL_POINT_STABLE | bool | false | Skip stability test of critical points |
| VTPR_ALWAYS_RELOAD_LIBRARY | bool | false | Reload UNIFAC data every time |
| FLOAT_PUNCTUATION | text | `.` | First character is the decimal separator in bracket fractions |
| ENABLE_SUPERANCILLARIES | bool | true | Use superancillary functions for pure-fluid saturation and the critical point |
| ENABLE_MELTING_CALORIC_HS | bool | true | Allow the melting-line seed in the h-s flash |
| HSU_D_TWOPHASE_EOS_POLISH | bool | true | Refine the two-phase flash from D with H, S or U with the full equation; without it about 1e-8 deviation |
| LIST_STRING_DELIMITER | text | `,` | Separator for returned lists |
| ALLOW_SVDSBTL_IN_PROPSSI | bool | false | Section 4.3 |
| SVDSBTL_SAMPLING_THREADS | integer | 1 | Threads for building a table; 0 = automatic |
| TABULAR_NX, TABULAR_NY | integer | 200, 200 | Grid size of TTSE and BICUBIC tables |
| MIXTURE_STABILITY_ALGORITHM | integer | 1 | 0 older algorithm, 1 Michelsen |
| SVDSBTL_SURFACE_CACHE_MAX_ENTRIES | integer | 16 | Tables kept in memory; 0 = none |
| SVDSBTL_SURFACE_CACHE_MAX_SIZE_MB | integer | 512 | Memory limit for them |
| CHEBYSHEV_DENSITY_SOLVER | bool | true | Find mixture density roots with Chebyshev expansions, older solvers as fallback |
| INCOMP_PREFER_CHEBYSHEV_CALORIC | bool | true | Prefer Chebyshev fits for density and heat capacity of incompressibles; read when a state is created |

The remaining nine keys concern REFPROP only and are not listed.

Behaviour:

- **Types are strict.** Setting a bool key with a number gives `type does not match`. An unknown key gives an error with an empty message. Checked.
- **Environment variables** `COOLPROP_<KEY>` override defaults, read once at first use. Booleans accept only `True`, `true`, `False`, `false`. A bad value makes every later call fail with `Unable to convert "<text>" to bool for key [<KEY>]` (or int, double). Checked.
- `COOLPROP_DISABLE_SUPERANCILLARIES_ENTIRELY` is a separate environment variable read when fluids are loaded.
- **As JSON**: the whole set can be read or written as one object. All keys are verified before any value is applied, but a wrong type later in the object leaves earlier values already changed.

---

## 16. Validity limits

T_max and P_max are **not enforced** for pure fluids. Water at 5000 K and 101325 Pa returns 0.04390813802579048 kg/m3 although T_max is 2000 K. Checked. The active limits are these:

| Situation | Check | Skipped by DONT_CHECK_PROPERTY_LIMITS |
|---|---|---|
| p,T input for a fluid with a melting line, p above the lower end of that line | T must be >= T_melt(p) - 0.001 K: `For now, we don't support T [x K] below Tmelt(p) [y K]` | Yes |
| p,T with p between p_triple and critical, no melting line, T below T_min - 0.001 K, no superancillary | `For now, we don't support T [x K] below Tmin(saturation) [y K]` | Yes |
| p below 0.9999 p_triple and T below T_min | `For now, we don't support p [x Pa] below ptriple [y Pa] when T [a] is less than Tmin [b]` | Yes |
| p,T on the saturation line | See below | No |
| Q,T with superancillary | T above the numerical critical point: `Temperature to QT_flash [x K] may not be above the numerical critical point of y K`. There is **no lower check at the triple point**; only the table's own range limits it. | No |
| Q,T without superancillary | T within [T_min,sat - 0.1, T_max,sat]: `Temperature to QT_flash [x K] must be in range [a K, b K]` | Yes |
| p,Q with superancillary | p above numerical critical pressure: `Pressure to PQ_flash [x Pa] may not be above the numerical critical point of y Pa` | No |
| p,Q without superancillary | p within [0.999999 p_min, 1.000001 p_max]: `Pressure to PQ_flash [x Pa] must be in range [a Pa, b Pa]` | Yes |
| D,p | T found must be <= 1.5 T_max | Yes, but the search bracket [T_min, 1.5 T_max] remains |
| H, S or U with D or p | Search stops at 1.5 T_max | No |
| Final check of every update | p, T, rho finite, rho >= 0, quality finite, phase known: `p is not a valid number` etc. | No |

Sources: `HelmholtzEOSMixtureBackend.cpp:1792-1826, 1862-2060, 2270-2290, 2350-2450`; `FlashRoutines.cpp:563-620, 738-787, 1195-1231, 1498-1557`.

Two-phase water is therefore returned below the triple point: 270 K, Q = 0 gives 484.692660924978 Pa; p = 100 Pa gives 250.5501788589447 K. Checked.

**p,T input close to saturation.** For a pure fluid the original first chooses which variable decides the phase:

- T < 0.9 T_triple + 0.1 T_max,sat: compare T with T_sat(p). Liquid when T < T_sat - 100 DBL_EPSILON, gas when T > T_sat + 100 DBL_EPSILON (absolute, so effectively any difference counts).
- Otherwise: compare p with p_sat(T). If |p_sat / p - 1| < 1e-6 the call fails: `Saturation pressure [x Pa] corresponding to T [y K] is within 1e-4 % of given p [z Pa]`. Below p_sat: gas; above: liquid.

Consequence: water at 300 K (below the switch at about 310.5 K) with p set to the calculated p_sat returns a liquid density, while 373.124295848 K with 101325 Pa is an error. Checked.

**Incompressible fluids** (`src/Backends/Incompressible/IncompressibleFluid.cpp:827-880`), always enforced after the update:

| Check | Message |
|---|---|
| T_min <= T <= T_max | `Your temperature x is not between a and b.` |
| T >= freezing temperature, when known | `Your temperature x is below the freezing point of y.` |
| p >= 0 | `You cannot use negative pressures: ...` |
| p >= p_sat(T), when known and defined at T | `Equations are valid for liquid phase only: p < psat (psat). ` |
| fraction_min (1 - eps) <= x <= fraction_max (1 + eps) | `Your composition x is not between a and b.` |

A solution named without a fraction gets 1.0 and therefore usually fails the last check (`INCOMP::MEG`). Checked.

**IF97** refuses non-finite inputs before the update and enforces its own range (273.15 K to 1073.15 K up to 100 MPa; 2273.15 K up to 50 MPa) with texts such as `Temperature out of range`.

---

## 17. Error reporting

- The high-level functions catch every error, return +infinity (or an empty matrix, or an empty text), and store the message.
- There is one message slot for errors and one for warnings for the whole process, shared by all threads and protected by a lock (`src/CoolProp.cpp:64-107`). Reading a message clears it. A new failure overwrites an unread one, and a success does not clear it.
- `PropsSI` appends the call: ` : PropsSI("<Output>","<Name1>",<v1>,"<Name2>",<v2>,"<Fluid>")` with numbers to 10 significant digits. The array form does not append anything.
- The source distinguishes error kinds: not implemented, solution failure, out of range, value, key, handle, unable to load, directory size, and special value errors for wrong fluid, composition, input, not available and multiple solutions (`include/CoolProp/Exceptions.h`). They are visible only in the low-level interface.
- "Multiple solutions" is raised by saturation inputs with two temperature roots, such as saturated-vapour enthalpy of water. The caller is expected to supply a temperature guess.
- `set_debug_level(n)` prints to standard output; default 0.

For the C# library, exceptions plus a separate non-throwing form are more natural than a global text slot. What needs to be preserved is when a call fails, not the text.

---

## 18. Flat C interface

`src/CoolPropLib.cpp`. Needed mainly to compare against the original.

| Topic | Behaviour |
|---|---|
| Text functions | Return 1 on success and 0 on failure, also when the buffer is too small |
| Index functions | Return -1 for an unknown name |
| Handle-based functions | Error code 0 success, 1 known error with message, 2 buffer too small, 3 unknown |
| `PropsSImulti` | Outputs and fluids are lists separated by `LIST_STRING_DELIMITER` (one character at most). The number of fractions must equal the number of fluids. Results are row-major: point first, then output. On failure both dimensions are set to 0. Different input lengths: `Length of input parameter 1 [n1] is not equal to length of input parameter 2 [n2]`. |
| Batch updates of a handle | A failing point leaves its output slots unchanged |

Legacy kSI functions (`Props`, `Props1`, `PropsS`) use kPa, kJ and kW (`CoolPropLib.cpp:67-122, 154-202`): factor 1000 for P, Cpmass, Cp0mass, Cvmass, Hmass, Umass, Smass, Gmass and conductivity; factor 1 for Dmass, speed of sound, Q, viscosity, T and surface tension. All others are refused. They are not recommended for the new library.

---

## 19. Suspected bugs

"Proven" means the numerical evidence was produced with the original DLL.

| Id | Location | Problem | Evidence or test |
|---|---|---|---|
| B1 | `src/AbstractState.cpp:491-554` | `rhomass_reducing` is listed as a constant output but no code returns it. It always fails. | **Proven.** Water: `rhomass_reducing` = infinity, while `rhomolar_reducing` x `molar_mass` = 17873.72799560906 x 0.018015268 = 322.0 kg/m3. |
| B2 | `HelmholtzEOSMixtureBackend.cpp:4375-4430` | Derivatives along saturation for a pure fluid with 0 < Q < 1 are evaluated from single-phase derivatives at the mixed density. | **Proven** by a thermodynamic identity: g_L = g_V on the saturation curve, so dg/dT must not depend on Q. Water 300 K: Q = 0 and Q = 1 give -392.8804 J/kg/K (finite difference agrees), Q = 0.5 gives -4129.58; finite difference -392.8804. dh/dT at Q = 0.5: 1909.15 against a finite difference of 2994.99. Correct rule at constant Q: weight the two saturated-phase derivatives with Q for h, s, u, g and v, then drho/dT = -rho^2 dv/dT. |
| B3 | `include/CoolProp/fluids/Helmholtz.h:993-1010` | `RESET` adds zero to the present offset instead of removing it. The header comment (`AbstractState.h:903-904`) says it removes the offset. | **Proven.** Propane at 300 K, 1e5 Pa: h = 633496.262 originally, 533139.969 after NBP, still 533139.969 after RESET, 633496.262 after DEF. |
| B4 | `MixtureParameters.cpp:251-267` | `apply_simple_mixing_rule` takes any identifier with two hyphens for a CAS number, so `cis-2-Butene` and `trans-2-Butene` are stored under a wrong key while success is reported. | **Proven.** After the rule for cis-2-Butene and R245fa the mixture still fails with "Could not match the binary pair"; after the same call with 590-18-1 and 460-73-1 it works. |
| B5 | `src/AbstractState.cpp:357-490` | `HmassT` and `TUmass` are not converted to molar inputs. | **Proven** missing: `H,T` fails, `Hmolar,T` works for the same state. It is a gap rather than a wrong number. |
| B6 | `src/DataStructures.cpp:513-563` | Four short pair names are shared between molar and mass pairs, so the mass version cannot be found by name. | **Proven.** `QS_INPUTS` gives 5, `HQ_INPUTS` gives 9; `HmassQ_INPUTS` and `QSmass_INPUTS` are unknown. The description of DmassQ also says "Molar density". |
| B7 | `src/CoolProp.cpp:470-530` | With `USE_GUESSES_IN_PROPSSI`, all outputs except Dmolar, T, P, Hmolar and Smolar fail, also for the first point, where no guess is used. | **Proven.** `D` and `V` at 300 K, 101325 Pa fail; `Dmolar` works. |
| B8 | `src/CoolPropLib.cpp:96-122` | Legacy `Props` cannot return the Prandtl number, although it is accepted in the conversion of inputs. | **Proven.** `index [56] is invalid in convert_from_SI_to_kSI`. |
| B9 | `src/DataStructures.cpp:19-114` | Units of the virial coefficients are given as "-" but the values have units. | **Proven.** (Z - 1)/rho at 500 K and rho = 0.01 mol/m3 is -1.69590e-4 m3/mol, equal to `Bvirial` -1.69590e-4. |
| B10 | `src/AbstractState.cpp` (keyed output), HEOS backend | In the two-phase region Cp, Cv, compressibilities, PIP and partial derivatives are returned silently for a non-physical homogeneous state. Speed of sound and viscosity refuse in the same situation. | **Proven inconsistent.** Water 300 K, Q = 0.5: Cpmass = 2069.6, which is neither the liquid (4180.9) nor the vapour value (1914.1), and lies on no lever rule; the true two-phase Cp is infinite. |
| B11 | `src/CoolProp.cpp:156-242` | An empty bracket counts as fraction 0 and drops the component without warning. Fractions are not checked to sum to 1. | Behaviour proven, but the intention is unknown. Treat as a question for the design. |

Suggested default: fix B1, B2, B3, B4, B5 and B9; offer unambiguous names for B6; for B10 decide deliberately between refusing and parity.

---

## 20. Reference values for tests

From the original DLL, default configuration.

| Call | Result |
|---|---|
| D; T = 300, P = 101325; Water | 996.5569352651672 |
| H; same state | 112654.89965453939 |
| S; same state | 393.06206844070493 |
| Cpmass; same | 4180.635776555821 |
| A; same | 1501.5226467501006 |
| V; same | 0.0008537424862859407 |
| L; same | 0.6094998584855923 |
| Bvirial; same | -0.0012012992809087295 |
| Cvirial; same | -4.204192102195587E-06 |
| PIP; same | -7.0214166219151135 |
| fundamental_derivative_of_gas_dynamics; same | 3.59542423461022 |
| Hmolar_residual; same | -43935.20629354515 |
| Hmolar_idealgas; same | 45964.71450233478 |
| d(d(P)/d(Dmolar)\|T)/d(Dmolar)\|T; same | 3.415042666925789 |
| P; T = 300, Q = 0; Water | 3536.8067523441227 (3536.806735007137 without superancillaries) |
| d(P)/d(T)\|sigma; T = 300, Q = 0; Water | 207.90345997878666 |
| I; T = 300, Q = 0; Water | 0.07176932405246211 |
| D; T = 300, P = 1e5; Methane[0.5]&Ethane[0.5] | 0.9280627577646429 |
| Same with PR | 0.9287345924021911 |
| T_critical; that mixture | 262.5286424489317 |
| P; T = 200, Q = 0; that mixture | 2638842.645818201 |
| d(P)/d(T)\|sigma; same | 60692.07281825133 |
| Qmass; T = 200, Q = 0.5; that mixture | 0.4065299148010128 |
| D; T = 320, P = 5e4; IF97::Water | 989.4156882763292 |
| D; same; SRK::Water | 743.6738649550647 |
| D; same; INCOMP::Water | 991.4835952316247 |
| D; T = 300, P = 1e5; INCOMP::MEG-50% | 1061.1793077190548 |
| H; T = 300, P = 1e5; Propane, IIR | 633496.2684823988 |
| T_freeze; INCOMP::MEG[0.3] | 258.57422213921586 |

---

## 21. Not covered

- Flash algorithms, density solvers, superancillary evaluation, transport and mixture models: only their visible limits and messages are described here.
- Phase labelling of the PCSAFT, GERG, Bollengier and VTPR backends.
- The options accepted by TTSE, BICUBIC and SVDSBTL.
- Humid air functions, which have their own document.
- JSON schema validation of added fluids, beyond the duplicate rule.
- The handle-based C functions were read but only the high-level ones were exercised.
