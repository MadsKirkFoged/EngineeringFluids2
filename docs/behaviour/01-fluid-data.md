# 01 - Fluid data files

Behaviour specification of the data that CoolProp 8.1.0 is driven by: what every field means, which variants occur, how often, and what happens to the data at load time. Written for a team that designs a new C# library; it describes *what* is stored and computed, not how the C++ is structured.

**Conventions**

- Paths are relative to the CoolProp 8.1.0 source root. `path:line` points at the evidence.
- Abbreviations: `FL.h` = `src/Backends/Helmholtz/Fluids/FluidLibrary.h`, `FL.cpp` = `src/Backends/Helmholtz/Fluids/FluidLibrary.cpp`, `HB` = `src/Backends/Helmholtz/HelmholtzEOSMixtureBackend.cpp`, `HH.h` = `include/CoolProp/fluids/Helmholtz.h`, `TR` = `src/Backends/Helmholtz/TransportRoutines.cpp`, `Anc.cpp` = `src/Backends/Helmholtz/Fluids/Ancillaries.cpp`.
- All quantities are SI and **molar** unless noted: K, Pa, mol/m^3, J/mol, J/(mol K), kg/mol.
- tau = T_red / T, delta = rho / rho_red, theta = 1 - T/T_r.
- eps = 2.220446049250313e-16 (double machine epsilon). "HUGE" means the "not set" marker, +infinity.
- "Active" means the entry the library really uses (first EOS, first transport entry). Counts were made by a script over the shipped files, not estimated.

---

## 1. Inventory

| Data set | Files | Records | Loaded as |
|---|---|---|---|
| Pure and pseudo-pure fluids (HEOS) | `dev/fluids/*.json` | 137 | one fluid per file |
| Binary pair parameters | `dev/mixtures/mixture_binary_pairs.json` | 892 | array |
| Departure functions | `dev/mixtures/mixture_departure_functions.json` | 32 | array |
| Predefined mixtures | `dev/mixtures/predefined_mixtures.json` | 154 | array |
| Cubic fluids (SRK, PR) | `dev/cubics/all_cubic_fluids.json` (+ schema) | 116 | array |
| PC-SAFT fluids | `dev/pcsaft/all_pcsaft_fluids.json` (+ schema) | 180 | array |
| PC-SAFT pairs | `dev/pcsaft/mixture_binary_pairs_pcsaft.json` | 140 | array |
| Incompressible fluids | `dev/incompressible_liquids/json/*.json` | 127 | one fluid per file |

Files that look like data but are **not** loaded: `dev/fluids/AceticAcid.json_disabled`, `dev/fluids/R407F.json_disabled`, `dev/mixtures/old_BIP.json`, and the `.txt`/`.tsv`/`.py` source tables in `dev/mixtures`.

### 1.1 How the shipped library is packaged

`dev/generate_headers.py:54-71` lists what is embedded in the binary. The fluid files are merged into one array (`dev/generate_headers.py:399-479`), in the order of the file system listing, and stored as CBOR; the round trip is checked. Everything else is embedded as JSON text. The packaging changes no numbers: the JSON returned by the 8.1.0 DLL (`get_fluid_param_string(name, "JSON")`) was compared value by value with the 137 source files and is identical.

`dev/package_json.py` is an older script that *injected* blocks into the fluid files: surface tension (Mulero et al. 2012, lines 8-210; Mulero and Cachadina 2014, lines 213-314), environmental data (lines 317-330) and ancillaries (lines 333-349). Its results are already in the files. It is not part of the build and need not be reproduced.

**Order matters in two places only**: the order of the fluid list, and duplicate handling in the pair file (section 7). In the Windows DLL the fluid list is alphabetical, ignoring case.

### 1.2 Reading the JSON

- **Property names are case-sensitive and some objects contain names that differ only in case**: `A` and `a`, `GAMMA` and `gamma`. A case-insensitive JSON binder will fail or silently mix them up.
- Type checks are strict (`include/CoolProp/detail/json.h`): a string where a number is expected is an error, and so is a missing required member. Integers are accepted as numbers.
- Unknown keys are ignored. This includes every `*_units` key, `description`, `_note`, `max_abserror_percentage` and similar documentation keys. Units are never converted; the shipped files are already in the units given below.
- Numbers are double precision. Parse with the invariant culture.

---

## 2. A fluid file: overview

Top-level object (`FL.cpp:173-407`):

| Key | Required | Meaning |
|---|---|---|
| `INFO` | yes | identity, environmental data, formation enthalpy |
| `EOS` | yes | array of equations of state; **only entry 0 is used** |
| `STATES` | yes | critical point and the two triple-point states |
| `ANCILLARIES` | yes | saturation curves, surface tension, melting line |
| `TRANSPORT` | no | viscosity and thermal conductivity (76 fluids have it) |

Processing order: identity, environment, standard state, aliases, `STATES`, all EOS entries, validation, ancillaries, surface tension, melting line, transport. Any error is reported as "Unable to load fluid [name] due to error: ...", and a failure during the initial load leaves the library empty so that the next call tries again (`FL.cpp:28-85`).

The library is loaded once, lazily, on first use, and must be thread safe. The environment variable `COOLPROP_DISABLE_SUPERANCILLARIES_ENTIRELY` makes the loader skip all superancillary blocks.

### 2.1 `INFO`

| Key | Type | Required | Default | Meaning / notes |
|---|---|---|---|---|
| `NAME` | string | yes | | Canonical name. Equals the file name except `R1224yd(Z).json`, whose name is `R1224YDZ` |
| `CAS` | string | yes | | CAS number, the primary key. Ten fluids have an invented one (below) |
| `REFPROP_NAME` | string | yes | | Name in REFPROP, `"N/A"` for ten fluids |
| `ALIASES` | string[] | yes | | 354 aliases in 117 files; may be empty |
| `FORMULA` | string | no | `"N/A"` | LaTeX-like formula with subscripts |
| `INCHI_STRING`, `INCHI_KEY`, `SMILES` | string | no | `"N/A"` | chemical identifiers |
| `CHEMSPIDER_ID` | integer | no | -1 | |
| `2DPNG_URL` and other keys | | no | | ignored |
| `ENVIRONMENTAL` | object | no | all "not set" | section 2.3 |
| `STANDARD_STATE` | object | no | not set | section 2.4 |

Invented CAS strings: `AIR.PPF`, `R404A.PPF`, `R407C.PPF`, `R410A.PPF`, `R507A.PPF`, `SES36.ppf`, `7782-39-0o` (OrthoDeuterium), `7782-39-0p` (ParaDeuterium), `1333-74-0o` (OrthoHydrogen), `1333-74-0p` (ParaHydrogen). The formula, InChI, SMILES and ChemSpider keys are absent in exactly these ten fluids.

`REFPROP_NAME` = "N/A": Dichloroethane, OrthoDeuterium, ParaDeuterium, PropyleneGlycol, R1130(E), R1132(E), R1132a, R1336mzz(E), SES36, Tetrahydrofuran.

### 2.2 Names and lookup

A fluid can be found by any of these keys (`FL.cpp:319-407`), compared **exactly and case-sensitively**:

1. the CAS string,
2. the name as written,
3. each alias as written,
4. each alias in upper case.

The upper-case form of the *name* is **not** registered. This normally does not matter because every fluid except `R1233zd(E)` lists its upper-case name as an alias. Consequence, checked with the DLL: `R1233ZD(E)` is not found by the HEOS backend. Likewise `R1224yd(Z)` (the file name) is not found; `R1224YDZ` is. `r32` is not found.

There are no identifier collisions in the shipped set.

**Adding a fluid at run time** (`add_fluids_as_JSON`, `src/CoolProp.cpp:713-737`): accepts one object or an array (`FL.cpp:153-171`), after making sure the shipped set is loaded. A fluid counts as a duplicate if any of CAS, name, upper-case name, alias or upper-case alias already exists, tested in that order. With the configuration switch `OVERWRITE_FLUIDS` off (default) this is an error; when on, the existing fluid is replaced at the same position, and the name in the fluid list stays as it was.

**Derived fluids by suffix** (`FL.h:1323-1429`). If a name is not found directly:

- `X-SRK` or `X-PengRobinson` (tested in this order), when `X` is a known HEOS fluid: take that fluid's ideal-gas part, limits, states and transport, drop its residual part and use the cubic equation instead, with T_c, p_c, rho_c from the EOS `reducing` state, omega from the EOS, and R = 8.3144598 J/(mol K).
- otherwise, when `X` is in the cubic library: use the cubic record (section 8), with R from the configuration value `R_U_CODATA`. If `rhomolarc` is missing or not positive, rho_c = 1 / (((2.14107171795 * (T_c/p_c * 1000)) + 0.00773144012514) / 1000), T_c in K, p_c in Pa. Limits are T_min = 0.3 T_c, T_max = 10 T_c, p_max = 100 p_c.
- anything else: error "key [...] was not found".

The equation of a component can also be switched at run time to `SRK`, `Peng-Robinson` or `XiangDeiters` with the same T_c, p_c, rho_c, omega and R = 8.3144598 (`HB:548-598`); the change is also applied to the saturated liquid and vapour helper states.

**String properties** (`HB:256-319`):

| Requested name | Answer |
|---|---|
| `name`, `CAS` / `CAS_number`, `formula`, `ASHRAE34` | the field |
| `aliases` | joined with the configured list delimiter; `aliases_bar` joins with a vertical bar |
| `REFPROPName`, `REFPROP_name`, `REFPROPname` | REFPROP name |
| `BibTeX-EOS`, `-CP0`, `-VISCOSITY`, `-CONDUCTIVITY`, `-SURFACE_TENSION`, `-MELTING_LINE` | reference keys. The `ECS_*` variants exist but answer "not implemented" |
| anything starting with `pure` | `"true"` / `"false"` (false for pseudo-pure) |
| `INCHI`, `InChI`, `INCHI_STRING`; `INCHI_Key`, `InChIKey`, `INCHIKEY`; `SMILES`, `smiles`; `CHEMSPIDER_ID` | the field |
| `JSON` | an array holding the original fluid object |

### 2.3 `INFO.ENVIRONMENTAL`

Present in 126 fluids. If the block is present, all eight read keys must be present (`FL.h:308-317`): `ASHRAE34` (string) and the numbers `GWP20`, `GWP100`, `GWP500`, `ODP`, `HH`, `FH`, `PH` (health, flammability and physical hazard). `Name` is not read.

- GWP is the global warming potential relative to CO2 over 20, 100 or 500 years. ODP is the ozone depletion potential relative to R11.
- A request for GWP20, GWP100, GWP500 or ODP fails with "... value is not specified or invalid" when the value is not finite **or negative** (`HB:1288-1346`). Shipped "unknown" markers are -1, -9999999999 and -99999999999. FH, HH and PH are returned as they are.
- For the marker 99999999 see bug B-2.
- `ASHRAE34` values: UNKNOWN 67, A1 26, "?" 13, A3 9, A2 5, B1 4, A2L 1, B2 1.
- Only valid for a single fluid, not for mixtures.

Fluids without the block: EthylBenzene, HFE143m, m-Xylene, MD4M, n-Undecane, o-Xylene, OrthoDeuterium, p-Xylene, ParaDeuterium, R1234ze(Z), SES36.

### 2.4 `INFO.STANDARD_STATE`

Present in 76 fluids. Holds the ideal-gas enthalpy of formation at 298.15 K and 100 kPa from the Active Thermochemical Tables (ATcT v1.220), with 95 % uncertainty. Read by `FL.h:320-390`.

`hmolar_formation` must be an object with `value` (number, J/mol), `uncertainty` (number), `units` = `"J/mol"`, `source`, `version`, `id` (strings). If any part is missing or has the wrong type the value is **silently declined**; the fluid still loads and a request for the formation enthalpy (`HFORMATION`) says that none is available (`HB:1321-1335`). `T`, `p` and `phase` are documentation only.

### 2.5 `STATES` (fluid level)

`critical`, `triple_liquid`, `triple_vapor` (`FL.h:1165-1213`), each with

| Key | Unit |
|---|---|
| `T` | K |
| `p` | Pa |
| `rhomolar` | mol/m^3 |
| `hmolar` | J/mol |
| `smolar` | J/(mol K) |

All three must exist. An empty object would mean "unknown" (T = p = rho = -1, h = s = not set) but does not occur.

---

## 3. An `EOS` entry

160 entries in 137 fluids. 23 fluids have a second entry (Ammonia, D4, D5, Helium, HydrogenChloride, MD2M, MD3M, MD4M, MDM, Methanol, MM, n-Hexane, n-Octane, n-Pentane, Neon, R11, R123, R1234yf, R1234ze(E), R1234ze(Z), R152A, R245fa, SulfurDioxide). Second entries are older or alternative equations. They are parsed (and must be valid) but are never used in calculations. A new library may ignore them.

### 3.1 Scalars (`FL.h:393-493`)

| Key | Unit | Required | Meaning |
|---|---|---|---|
| `gas_constant` | J/(mol K) | yes | the value the EOS was fitted with; use it for this fluid |
| `molar_mass` | kg/mol | yes | |
| `acentric` | - | yes | acentric factor |
| `pseudo_pure` | bool | yes | true for Air, R404A, R407C, R410A, R507A, SES36 |
| `T_max`, `p_max` | K, Pa | yes | upper validity limits |
| `Ttriple` | K | no | **ignored**, see below |
| `BibTeX_EOS`, `BibTeX_CP0` | - | yes | reference keys; CP0 is empty in 128 entries |
| `alpha0_prefactor` | - | no | multiplies the whole ideal-gas part; default 1; occurs in no shipped file |
| `alphar`, `alpha0` | | yes | arrays of terms |
| `STATES` | | yes | below |
| `SUPERANCILLARY` | | no | section 5 |
| `critical_region_splines` | | no | section 3.3 |

**The lower temperature limit and the triple point come from `STATES.sat_min_liquid`**: T_min = T_triple = `sat_min_liquid.T`, p_triple = `sat_min_liquid.p`. The JSON field `Ttriple` is ignored. The two differ in 16 active entries, some of them a lot:

| Fluid | `Ttriple` field | value used |
|---|---|---|
| CycloPropane | 145.7 | 273 |
| DiethylEther | 156.92 | 270 |
| MethylLinoleate | 238.1 | 260 |
| MethylLinolenate | 218.65 | 260 |
| Propyne | 170.5 | 273 |
| R114 | 180.63 | 273.15 |
| R124 | 75 | 120 |
| R13 | 92 | 98.15 |
| R14 | 89.54 | 120 |
| R21 | 142.8 | 200 |
| R236EA | 170 | 243 |
| R40 | 175 | 230 |
| Ammonia, Ethanol, MD4M, Neon | 195.49; 159; 214.5; 24.5561 | 195.495; 159.10000000000002; 214.15; 24.560000000000002 |

**Gas constants that occur** (160 entries): 8.314472 (77), 8.31451 (21), 8.3144621 (18), 8.314462618 (16), 8.3144598 (14), 8.314471 (7), 8.3143 (CycloPropane, Propyne), 8.31434 (Neon second entry, Oxygen), 8.31448 (Fluorine, Methanol), 8.314371357587 (Water).

### 3.2 `EOS.STATES`

| Key | Required | Members | Use |
|---|---|---|---|
| `reducing` | yes | T, rhomolar, p, hmolar, smolar | **T_red and rho_red of the equation** |
| `sat_min_liquid`, `sat_min_vapor` | yes | T, p, rhomolar | coldest saturation state; sets T_min, T_triple, p_triple |
| `hs_anchor` | no (157 of 160) | T, p, rhomolar, hmolar, smolar | zero point for the caloric ancillaries; nominally T = 1.1 T_red, rho = 0.9 rho_red |
| `pressure_max_sat`, `temperature_max_sat` | no | T, p, rhomolar, optional h, s | highest saturation pressure and temperature of a pseudo-pure fluid |

The reducing state is not always the critical point in `STATES.critical`. Differences beyond rounding: Air (132.6312 K, 10447.7 mol/m^3 against 132.5306 K, 11830.8), Helium (density 17383.7 against 18130), HydrogenChloride (324.68 against 324.55 K), IsoButane (407.81 against 407.817), MDM (565.3609 against 564.09), Methanol (513.38 against 512.5), MM (518.7 against 518.75). Always reduce with `reducing`.

**Which value is reported as "the critical point"** (`HB:1363-1428`):

- pure fluid with a superancillary, and `ENABLE_SUPERANCILLARIES` on (default): T_c = `Tcrittrue`, rho_c = `rhocrittrue`, p_c = the superancillary pressure at its upper end;
- otherwise `STATES.critical`;
- mixture: from a critical point solver.

For pseudo-pure fluids the maximum saturation pressure is `pressure_max_sat.p` and the maximum saturation temperature is `temperature_max_sat.T`.

For a mixture, T_min, T_max, p_max, T_triple and p_triple are mole-fraction averages of the component values (`HB:1230-1243`, `1453-1473`).

### 3.3 `critical_region_splines`

63 active entries. Members `T_min`, `T_max`, `rhomolar_min`, `rhomolar_max`, `cL[4]`, `cV[4]` (`include/CoolProp/CoolPropFluid.h:54-122`). Just below T_c the saturation densities are the roots of a cubic

T = c0 rho^3 + c1 rho^2 + c2 rho + c3.

The liquid density is the single root in (rho_c, rhomolar_max), the vapour density the single root in (rhomolar_min, rho_c). Zero or several roots in the interval is an error.

### 3.4 Reference state

A fluid's enthalpy and entropy zero is fixed by an ideal-gas term of type `IdealGasHelmholtzEnthalpyEntropyOffset` with `a1`, `a2` and a `reference` label. Active entries: IIR 27, NBP 24, OTH 3 (Air, Argon, R14), CUSTOM 1 (Oxygen); the other 82 have the zero built into the `Lead` term. The label is information only.

User-defined reference states add a **second** offset (`HB:5059-5141`). For one fluid, with the current h and s (which include everything set so far):

| Name | State | Target h, s |
|---|---|---|
| `IIR` | saturated liquid, 273.15 K | 200000 J/kg, 1000 J/(kg K) |
| `ASHRAE` | saturated liquid, 233.15 K | 0, 0 |
| `NBP` | saturated liquid, 101325 Pa | 0, 0 |
| `DEF`, `RESET` | | removes the user offset |
| numeric | given T, rho | given molar h0, s0 |

IIR and ASHRAE fail when T_triple exceeds the reference temperature, NBP when p_triple exceeds 101325 Pa. Then

Delta a1 = (s - s0) / R, Delta a2 = -(h - h0) / (R T_red)

(R mass-based when h, s are mass-based), and the user offset accumulates. The effect is a constant shift: h changes by R T_red Delta a2, s by -R Delta a1.

After a change the stored h and s of `hs_anchor`, `reducing`, `critical`, `triple_liquid`, `triple_vapor` and (pseudo-pure only) the two maximum-saturation states are recomputed from the EOS at their stored T and rho (`HB:5143-5193`, `FL.cpp:87-150`). For Water and CarbonDioxide T and rho of the reducing and critical states are first multiplied by 1.00001 to stay off the singular point.

---

## 4. Helmholtz energy terms

`alphar` and `alpha0` are arrays of objects with a `type` string plus coefficient arrays of equal length. Unequal lengths are an error. No shipped file has one.

### 4.1 Residual terms (`FL.h:43-131`)

| `type` (prefix `ResidualHelmholtz`) | Fields | Sum over terms i | Active | Second entries |
|---|---|---|---|---|
| `Power` | n, d, t, l | n delta^d tau^t exp(-c delta^l), c = 1 if l > 0 else 0 | 135 | 23 |
| `Gaussian` | n, d, t, eta, epsilon, beta, gamma | n delta^d tau^t exp(-eta (delta-epsilon)^2 - beta (tau-gamma)^2) | 79 | 4 |
| `Exponential` | n, d, t, g, l | n delta^d tau^t exp(-g delta^l) | 11 | 0 |
| `NonAnalytic` | n, a, b, beta, A, B, C, D | n Delta^b delta psi, below | 2 | 0 |
| `GaoB` | n, d, t, eta, beta, gamma, epsilon, b | n delta^d tau^t exp(**+**eta (delta-epsilon)^2 + 1/(b + beta (tau-gamma)^2)) | 1 | 0 |
| `Lemmon2005` | n, d, t, l, m | n delta^d tau^t exp(-delta^l - tau^m) | 1 | 0 |
| `DoubleExponential` | n, d, t, gd, ld, gt, lt | n delta^d tau^t exp(-gd delta^ld - gt tau^lt) | 1 | 0 |
| `Associating` | a, m, epsilonbar, vbarn, kappabar | SAFT association term | 0 | 1 (Methanol) |

Fluids using the rarer kinds: Exponential - Fluorine, Methanol, Propyne, R1130(E), R1132a, R114, R1243zf, R13, R14, R21, RC318. NonAnalytic - CarbonDioxide, Water (Span and Wagner 1996; Wagner and Pruss 2002). GaoB - Ammonia (Gao et al., J. Phys. Chem. Ref. Data 2023). Lemmon2005 - R125 (Lemmon and Jacobsen 2005). DoubleExponential - Methanol (de Reuck and Craven 1993).

Rules that matter:

- **Skipped exponents.** The delta factor in the exponent is only applied when l > 0 and |c| > eps, the tau factor only when |m| > 0 (`src/Helmholtz.cpp:167-196`). So in `Lemmon2005` an l = 0 or m = 0 means *no factor*, not exp(-1).
- In `GaoB` eta enters with a plus sign; the file stores negative values.
- d and l are whole numbers in every shipped file, but d <= 0 occurs (Methane; CycloPropane, Propyne, R114, R123, R13, R14, R152A, R21, RC318) and t < 0 occurs in 13 fluids, among them Water, Methane, R134a and R22. Do not assume positive exponents.
- l counts as a whole number when |trunc(l) - l| < 1e-14 and is then evaluated by repeated multiplication, otherwise by exp(l ln delta). delta^d tau^t is always exp(t ln tau + d ln delta + u). This only affects the last digits.
- Several blocks of kind Power, Gaussian, Exponential, Lemmon2005 or DoubleExponential may be present and are simply appended. A second GaoB block would replace the first. Only one `NonAnalytic` and one `Associating` block is allowed.
- An unknown `type` in `alphar` is an error.

Non-analytic term: with x = (delta-1)^2,

theta = (1-tau) + A x^(1/(2 beta)), Delta = theta^2 + B x^a, psi = exp(-C (delta-1)^2 - D (tau-1)^2).

When |tau - 1| < 10 eps it is evaluated at 1 + 10 eps instead, and the same for delta (`src/Helmholtz.cpp:455-468`).

Combinations in the 137 active equations: Power + Gaussian 73, Power 49, Power + Exponential 7, Power + Exponential + Gaussian 3, Power + Gaussian + NonAnalytic 2, Power + Gaussian + GaoB 1, Lemmon2005 1, Exponential + DoubleExponential 1.

### 4.2 Ideal-gas terms (`FL.h:134-304`)

T_c below is the `Tc` (or `Tcrit`) *inside the term*, which may differ from T_red. tau0 = T_c / T0.

| `type` (prefix `IdealGasHelmholtz`) | Fields | Contribution to alpha0 | Active | Second entries |
|---|---|---|---|---|
| `Lead` | a1, a2 | ln delta + a1 + a2 tau | 137 | 23 |
| `LogTau` | a | a ln tau | 137 | 23 |
| `PlanckEinstein` | n, t | sum n ln(1 - exp(-t tau)) | 108 | 7 |
| `EnthalpyEntropyOffset` | a1, a2, reference | a1 + a2 tau | 55 | 16 |
| `CP0PolyT` | c, t, Tc, T0 | from cp0/R = sum c T^t, below | 21 | 7 |
| `Power` | n, t | sum n tau^t | 17 | 4 |
| `PlanckEinsteinFunctionT` | n, v, Tcrit | sum n ln(1 - exp(-(v/T_c) tau)) | 7 | 0 |
| `CP0Constant` | cp_over_R, Tc, T0 | from constant cp0/R, below | 4 | 6 |
| `CP0AlyLee` | c[5], Tc, T0 | below | 3 | 9 |
| `PlanckEinsteinGeneralized` | n, t, c, d | sum n ln(c + d exp(t tau)) | 2 | 0 |
| `GERG2004Cosh`, `GERG2004Sinh` | n, theta, Tcrit | -sum n ln abs(cosh(theta T_c/T)); sum n ln abs(sinh(theta T_c/T)) | 0 | 0 |

Counts for the last column are blocks. Fluids: FunctionT - Hydrogen, Methane, Nitrogen, OrthoHydrogen, ParaHydrogen, Methanol, R1336mzz(Z). CP0Constant - HFE143m, R11, R123, R22. AlyLee - D6 (one), n-Heptane (two). Generalized - Air, Fluorine. The GERG kinds are supported by the reader but occur in no fluid file.

cp0 terms:

- Constant: cp (1 - tau/tau0 + ln(tau/tau0)) with cp = `cp_over_R`.
- Polynomial, per term (`src/Helmholtz.cpp:1388-1404`):
  - |t| < 10 eps: c (1 - tau/tau0 + ln(tau/tau0))
  - |t + 1| < 10 eps: (c/T_c) (tau ln(tau0/tau) + tau - tau0)
  - otherwise: -c T_c^t tau^(-t) / (t (t+1)) - c T0^(t+1) tau / (T_c (t+1)) + c T0^t / t
- Aly-Lee: cp0/R = A + B ((C/T)/sinh(C/T))^2 + D ((E/T)/cosh(E/T))^2, with c = [A, B, C, D, E]. It is turned into simpler terms: A as a polynomial term with t = 0; B as a generalised Planck-Einstein term (n = B, theta = -2C/T_c, c = 1, d = -1); D as (n = -D, theta = -2E/T_c, c = 1, d = +1). Each part is added only when |A|, |B| or |D| exceeds 1e-14.

Reader rules:

- Only one block each of Lead, LogTau, Power and CP0PolyT is allowed; a second one is an error. All Planck-Einstein kinds are concatenated into one list. Aly-Lee's A part may extend an existing polynomial block, but only with identical T_c and T0.
- An unknown ideal-gas type prints a message and is **ignored**, unlike in `alphar`.
- A key `R` inside a CP0PolyT block (Methanol, R1336mzz(Z)) is ignored; coefficients are already divided by R.
- T0 values are 273.15, 298, 298.15 or a normal boiling temperature. The term's T_c differs from T_red in R123 (456.82 against 456.831).
- Summation order, for bit-equality: Lead, file offset, user offset, LogTau, Power, Planck-Einstein list, CP0Constant, CP0PolyT, Cosh, Sinh, then times the prefactor (`HH.h:1499-1526`).

---

## 5. Superancillary (`EOS[].SUPERANCILLARY`)

Piecewise Chebyshev expansions that reproduce the saturation curve of the EOS itself to close to double precision, used in place of iterative saturation solving (Bell and Alpert, "fastchebpure"). Present in all 131 pure fluids' active entry, and in the second R1234yf entry. Read by `src/superancillary.cpp:43-68` and `include/CoolProp/superancillary/superancillary.h:816-1110`.

| Key | Meaning |
|---|---|
| `jexpansions_p`, `jexpansions_rhoL`, `jexpansions_rhoV` | arrays of intervals `{xmin, xmax, coef}`; x is T in K; results in Pa and mol/m^3 |
| `meta["Tcrittrue / K"]` | the true critical temperature of the EOS (dp/drho = d2p/drho2 = 0) |
| `meta["rhocrittrue / mol/m^3"]` | its density |
| `check_points` | reference states computed with extended precision; tests only |
| `crit_anc`, `source_eos_hash`, other `meta` | not used at run time |

On one interval, with u = (2T - (xmax + xmin)) / (xmax - xmin): y(T) = sum c_k T_k(u) (Clenshaw).

Facts: 13 coefficients (degree 12) per interval everywhere; 8281 intervals per property over all fluids; intervals are contiguous; the first xmin equals `sat_min_liquid.T`; the last xmax equals `Tcrittrue` except for Chlorine (416.8653028).

Built from it at run time: p_min and p_max from the pressure expansion at its ends; expansions of h, s and u along saturation, degree 12, made on first use from the EOS; and an inverse T(ln p) by repeated halving (tolerance 1e-12, at most 26 passes, at least 3). Details belong in the saturation specification.

`Tcrittrue` differs from T_red by more than 1e-6 relative in 37 fluids. The largest: Propyne 402.701 against 402.38, R114 420.608 against 418.83, R21 452.720 against 451.48, R40 418.626 against 416.3, R13 303.050 against 301.88, DiethylEther 467.900 against 466.7, n-Heptane 541.226 against 540.13, CycloPropane 398.692 against 398.3. This is a property of those equations, not an error.

---

## 6. `ANCILLARIES`

### 6.1 Saturation curves

| Key | Quantity | Unit | Required |
|---|---|---|---|
| `rhoL`, `rhoV` | saturated densities | mol/m^3 | yes |
| `pS` | saturation pressure | Pa | either `pS` or both `pL` and `pV` |
| `pL`, `pV` | bubble and dew pressure | Pa | pseudo-pure fluids (6) |
| `hL`, `sL` | h' - h_anchor, s' - s_anchor | J/mol, J/(mol K) | no |
| `hLV`, `sLV` | h'' - h', s'' - s' | J/mol, J/(mol K) | no |

`h_anchor`, `s_anchor` are the values in `EOS[0].STATES.hs_anchor`. The four caloric curves are absent in 27 fluids: Chlorine, Dichloroethane, DiethylEther, EthyleneOxide, HeavyWater, HydrogenChloride, MD2M, n-Perfluorobutane, n-Perfluorohexane, n-Perfluoropentane, Novec649, PropyleneGlycol, R1123, R1130(E), R1132(E), R1132a, R115, R1224YDZ, R1233zd(E), R1243zf, R1336mzz(E), R1336mzz(Z), R13I1, R245ca, R40, Tetrahydrofuran, VinylChloride.

Form, by `type` (`src/Backends/Helmholtz/Fluids/FluidLibraryFactories.h:41-73`):

| `type` | y(T) | Used for |
|---|---|---|
| `rational_polynomial` | (sum A_i T^i) / (sum B_i T^i) | h and s (8 A, 2 B); also has `max_abs_error` (required), `Tmin`, `Tmax` |
| `rhoLnoexp` | y_r (1 + sum n_i theta^t_i) | rhoL |
| **any other string** (`pV`, `pL`, `rhoV`, ...) | y_r exp(k sum n_i theta^t_i) | pressures, rhoV |

y_r = `reducing_value`, T_r = `T_r`, k = T_r/T when `using_tau_r` is true, else 1. Required: `n`, `t` (equal lengths), `Tmin`, `Tmax`, `reducing_value`, `using_tau_r`, `T_r`.

`using_tau_r` decides, not the `description` text. For rhoV it is true in 103 fluids and false in 34. In D5, MD3M, n-Octane, n-Pentane and SulfurDioxide the description claims a T_r/T factor while the flag says no. The flag is right: without the factor the curve matches the DLL saturation density to better than 0.05 %, with it the error is 15 to 90 %.

theta < 0 (T above T_r) gives NaN, not an error (`Anc.cpp:54-56`).

Inverse T(y) (`Anc.cpp:75-106`): Brent on [Tmin - 0.01, Tmax], tolerance 1e-10, at most 100 iterations; if that fails, a secant search from Tmax with first step -0.01, tolerance 1e-12, 100 iterations.

### 6.2 Surface tension

109 fluids. Members `a`, `n`, `Tc`, `BibTeX`.

sigma = sum a_i (1 - T/T_c)^n_i, in N/m.

T > T_c is an error; no block means "not implemented"; only defined for two-phase states of a single fluid (`HB:769-779`). T_c is the value in the block, which in D5, Ethanol, MDM, n-Octane and Neon is more than 0.1 % away from the EOS value.

Sources: Mulero, Cachadina and Parra, J. Phys. Chem. Ref. Data 2012 (75 fluids), Mulero and Cachadina 2014 (27), Okada et al., Int. J. Thermophys. 1999 (R404A, R407C, R410A, R507A), Kondou et al. 2015, Akasaka 2026 (R1132a), IAPWS 1994 (HeavyWater).

### 6.3 Melting line

30 fluids. `T_m`, `BibTeX`, `type`, `parts[]` are required (`FL.h:1109-1162`). Every part has `T_0`, `p_0`, `T_min`, `T_max`, and:

| `type` | Extra fields | p(T) | Fluids |
|---|---|---|---|
| `Simon` | a, c | p_0 + a ((T/T_0)^c - 1) | 18 |
| `polynomial_in_Tr` | a[], t[] | p_0 (1 + sum a_i ((T/T_0)^t_i - 1)) | 9 |
| `polynomial_in_Theta` | a[], t[] | p_0 (1 + sum a_i (T/T_0 - 1)^t_i) | 3 (CarbonDioxide, Methanol, Neon) |

More than one part: ParaHydrogen and Propylene (Simon, 2), Ethylene (2), HeavyWater and Water (4: ice Ih, III, V, VI). For Water and HeavyWater the first part runs *downwards*: its `T_min` (273.16 K) is larger than its `T_max` (251.165 K).

Load time: p_min and p_max of each part are p(T_min) and p(T_max). The limits of the whole curve are T_min and p_min of the first part and T_max and p_max of the last (`Anc.cpp:108-143`).

p(T): first part, in file order, whose closed interval [T_min, T_max] contains T; otherwise an error. As a consequence Water and HeavyWater have no p(T) on their ice Ih branch, because that interval is reversed; T(p) works.

T(p) (`Anc.cpp:186-253`):

- Simon: T = T_0 ((p - p_0)/a + 1)^(1/c), first part where **T_0** <= T <= T_max (not T_min). With `DONT_CHECK_PROPERTY_LIMITS` on, the first part's value is returned unchecked. Many fluids have T_0 = 1 K, so the lower check does nothing for them.
- polynomials: first part whose closed [p_min, p_max] contains p, then Brent on [T_min, T_max], tolerance 1e-12, 100 iterations.
- nothing fits: error.

Usage elsewhere: a (p, T) request with p above the melting curve's p_min is refused when T < T_melt(p) - 0.001 K (`HB:1871-1876`).

`T_m` is never used. It is -1 for Air, HeavyWater, Neon and Water, and for several fluids holds the boiling temperature instead (B-5).

---

## 7. Mixture files (`dev/mixtures`)

Reader: `src/Backends/Helmholtz/MixtureParameters.cpp`. Theory is in `08-mixtures-gerg.md`; here only the data.

### 7.1 `mixture_binary_pairs.json`

| Key | Meaning |
|---|---|
| `CAS1`, `CAS2` | the pair. Looked up in sorted (ordinal) order |
| `Name1`, `Name2` | information only; often REFPROP-style names that differ from the fluid names |
| `betaT`, `gammaT`, `betaV`, `gammaV` | GERG reducing parameters (886 records) |
| `xi`, `zeta` | Lemmon-Jacobsen reducing parameters, K and m^3/mol (6 records, all from Lemmon-JPCRD-2004: R32/R125, R32/R134a, R125/R134a, R125/R143a, R134a/R143a, R134a/R152a) |
| `F` | weight of the departure function |
| `function` | name of the departure function; required only when abs(F) > eps |
| `BibTeX` | reference |

Handling:

- Records with `xi` and `zeta` are recognised first, otherwise the four GERG parameters are needed. A record with neither is skipped with a message.
- beta is not symmetric. When the file order of the CAS numbers is not the sorted order (394 of 892 records), betaT and betaV are replaced by their reciprocals, and again when the mixture is composed the other way round. gamma, xi, zeta and F are symmetric.
- **Duplicates: the last record in the file is in force.** 892 records make 888 pairs. The four doubles are all with hydrogen, where the Beckmueller 2021 record follows and overrides the Kunz 2012 record: Methane/Hydrogen, Nitrogen/Hydrogen, CarbonDioxide/Hydrogen, CarbonMonoxide/Hydrogen.
- Records added at run time for an existing pair are an error unless `OVERWRITE_BINARY_INTERACTION` is on.
- 848 records have F = 0 (no departure function), 44 have one.
- 116 CAS numbers occur; six have no fluid file (116-15-4, 629-59-4, 540-84-1, 108-87-2, 1678-92-8, 375-03-1).

Records per source: Bell-JCED-2016 582, Kunz-JCED-2012 194, Bell-JCED-2025 74, Gernert-Thesis-2013 15, Lemmon-JPCRD-2004 6, Bell-JPCRD-2023 5, Beckmueller-JPCRD-2021 4, Bell-JPCRD-2022 3, McLinden-NISTIR-8570 3, Tkaczuk-JPCRD-2020 3, Akasaka-Purdue-2014 1, Bell-IJT-2020 1, REFPROP 9.1 (with permission) 1.

A pair missing from the file is an error unless the user creates it by a simple rule: "linear" gives betaT = betaV = 1, gammaT = (T_c1 + T_c2) / (2 sqrt(T_c1 T_c2)), gammaV = 4 (1/rho_c1 + 1/rho_c2) / (rho_c1^(-1/3) + rho_c2^(-1/3))^3; "Lorentz-Berthelot" sets all four to 1.

### 7.2 `mixture_departure_functions.json`

32 functions. Common keys `Name` (unique), `aliases`, `type`, `BibTeX`, `n`, `d`, `t`.

| `type` | Count | Extra keys | Term |
|---|---|---|---|
| `Exponential` | 16 | l | n delta^d tau^t exp(-delta^l), no factor for l = 0 |
| `GERG-2008` | 9 | eta, epsilon, beta, gamma, Npower | first `Npower` terms n delta^d tau^t, the rest times exp(-eta (delta-epsilon)^2 - beta (delta-gamma)) |
| `Gaussian+Exponential` | 7 | l, eta, epsilon, beta, gamma, Npower | first `Npower` terms as Exponential, the rest as ordinary Gaussian terms in delta and **tau** |

Note the difference: in the GERG form both factors in the exponent depend on delta. Extra keys present in the file but not in this table (for example `Npower` in two Exponential functions) are unused. Arrays always have the full length, padded with zeros. A duplicate name is an error unless `OVERWRITE_DEPARTURE_FUNCTION` is on. Every `function` referred to in the pair file exists; `GeneralizedAirComponents` is present but referred to by no pair.

### 7.3 `predefined_mixtures.json`

`name`, `fluids[]` (names or aliases), `mole_fractions[]` (sum to 1 within 1.2e-15). Each is registered as `name + ".mix"` and the upper-case form of that whole string (`.MIX`). A mixed-case request that is neither fails, e.g. `typicalnaturalgas.mix`.

The first record with a name wins. Seven names appear twice with identical content (R429A to R434A without R435A, and R438A), so this has no effect. 154 records, 147 distinct; 2 to 10 components. All component names resolve through the HEOS names and aliases.

---

## 8. Cubic library (`dev/cubics`)

116 fluids, validated against `cubic_fluids_schema.json` before reading (`src/Backends/Cubics/CubicsLibrary.cpp:29-127`).

| Key | Required | Meaning |
|---|---|---|
| `name`, `CAS`, `aliases` | yes | names are all upper case in the shipped file |
| `Tc`, `pc`, `acentric`, `molemass` | yes | K, Pa, -, kg/mol |
| `rhomolarc` | no | mol/m^3; present for all shipped fluids |
| `alpha` | no | `{type, c[3]}` with type `Twu`, `Mathias-Copeman` or `default`; **no shipped fluid has one** |
| `alpha0` | no | ideal-gas terms exactly as in section 4.2; present for all |

Ideal-gas blocks: Lead 116, LogTau 116, PlanckEinstein 85, offset 58, CP0PolyT 23, Power 13, AlyLee 11, CP0Constant 6, Generalized 1.

- Lookup is **case-insensitive for the user**: the request is converted to upper case, then matched against upper-case names and the aliases as stored. An alias with lower-case letters added by a user can therefore never be found. The shipped aliases are all upper case.
- 18 refrigerants (R11, R113, ... RC318) carry an empty string as alias. The first one wins; treat the empty string as not a name.
- Every cubic fluid also exists in the HEOS library, but the numbers are **older snapshots** and must not be replaced by the HEOS values. Largest differences: D5 (p_c +7.6 %, omega +0.027), MD2M (p_c +7.3 %), MD4M (p_c +5.9 %), MDM, R1233ZD(E) (p_c +1.1 %), Neon, Methanol, Ammonia (rho_c -3.5 %).

---

## 9. PC-SAFT library (`dev/pcsaft`)

180 components, validated against `pcsaft_fluids_schema.json`, read by `src/Backends/PCSAFT/PCSAFTFluidFactory.h:13-33`.

| Key | Required | Default | Meaning |
|---|---|---|---|
| `name`, `CAS`, `aliases`, `molemass` | yes | | kg/mol |
| `m` | yes | | number of segments |
| `sigma` | yes | | segment diameter, **Angstrom** |
| `u` | yes | | dispersion energy over k_B, K |
| `uAB` | no | 0 | association energy over k_B, K (18 components) |
| `volA` | no | 0 | association volume, dimensionless (the units key says Angstrom^3) |
| `assocScheme` | no | empty | list, one entry per associating group. Only `["2B"]` occurs (18) |
| `dipm`, `dipnum` | no | 0 | dipole moment in debye, number of dipoles (66 components, always 1) |
| `charge` | no | 0 | ion charge number (26 ions, -3 to +2, plus WATER = 0) |
| `BibTeX` | no | | not read |

**WATER has `sigma` = -1.** This is a marker: the calculation replaces it by a temperature-dependent diameter. See the PC-SAFT specification.

Lookup keys: CAS, name, aliases, upper-case aliases. No collisions occur.

Pairs file: 140 records with `CAS1`, `CAS2`, `Name1`, `Name2`, `BibTeX`, `kij`, optional `kijT` (default 0; only WATER/K+ and WATER/Na+), used as k_ij = kij + kijT T. Order of the pair does not matter, no duplicates, all components exist. A run-time duplicate is an error unless `OVERWRITE_BINARY_INTERACTION` is on.

Sources: Gross and Sadowski 2001 and 2002, Kleiner and Sadowski 2007, Held et al. 2014 (electrolytes), Ghosh et al. 2003, Fuchs et al. 2006.

---

## 10. Incompressible fluids (`dev/incompressible_liquids/json`)

127 files; `name` equals the file name. 75 pure, 52 solutions: 39 with composition given as mass fraction and 13 as volume fraction (none as mole fraction). Reader: `src/Backends/Incompressible/IncompressibleLibrary.cpp:348-599`; checks: `src/Backends/Incompressible/IncompressibleFluid.cpp:271-362`.

### 10.1 Scalars

| Key | Required | Default | Meaning |
|---|---|---|---|
| `name`, `description`, `reference` | yes | | the name must not contain a comma, vertical bar, square bracket, colon or ampersand |
| `Tmin`, `Tmax` | yes | | K |
| `TminPsat` | no | 0 | no saturation pressure at or below this temperature, K |
| `xmin`, `xmax` | no | 0, 1 | composition limits, 0 to 1 |
| `xid` | no | pure | `pure`, `mass`, `mole`, `volume` or `not defined`: which kind of fraction x is |
| `Tbase`, `xbase` | no | 0 | centre of the polynomials |

### 10.2 Property fits

Each property is an object `{type, coeffs, NRMS}`. A missing fit is shipped as type `"notdefined"` with `coeffs` = the *string* `"null"`; asking for that property gives an error naming fluid and property. `NRMS` is documentation.

Let y = T - Tbase, z = x - xbase, and P(y, z) = sum_i sum_j C_ij y^i z^j (row i = power of temperature, column j = power of composition).

| `type` | Value | Coefficients |
|---|---|---|
| `polynomial` | P(y, z) | matrix |
| `exppolynomial` | exp(P(y, z)) | matrix |
| `exponential` | exp(c0 / (T + c1) - c2) | 3; T in K, no Tbase |
| `logexponential` | exp(ln(1/q + 1/q^2) c1 + c2), q = T + c0 | 3 |
| `polyoffset` | sum over k >= 1 of c_k (v - c0)^(k-1), v = the variable | vector |
| `chebyshev` | sum_i sum_j C_ij T_i(u) z^j, u = (2T - (Tr1 + Tr0)) / (Tr1 - Tr0) | matrix + `Trange` |

Close to the poles T + c = 0 the exponential forms are interpolated rather than evaluated (see the incompressible specification).

| Property | Unit | Shapes shipped |
|---|---|---|
| `density` | kg/m^3 | polynomial; 53 pure with 4 rows, 21 with 2, 1 with 3; solutions mostly 4 x 6 |
| `specific_heat` | J/(kg K) | polynomial; pure 4, 2 or 3 rows; solutions mostly 4 x 6 |
| `density_cheb`, `specific_heat_cheb` | same | chebyshev, in all 127 files; also `Trange[2]`, `xbase`, `fit_source` (`tabular_data` or `basis_conversion`, not read) |
| `viscosity` | Pa s | exponential 46, exppolynomial 66, logexponential 3, polynomial 2, undefined 10 |
| `conductivity` | W/(m K) | polynomial 124, undefined 3 |
| `saturation_pressure` | Pa | undefined 100, exppolynomial 16, exponential 8, logexponential 3 |
| `T_freeze` | K | solutions only: exppolynomial 29, polynomial 16, polyoffset 1, undefined 6. The row variable is *pressure* (centre 0), one row shipped, so only x matters |
| `mass2input` | - | AEG, APG, GKN, PK2, PKL: polynomial converting mass fraction to the file's fraction |
| `volume2input`, `mole2input` | - | never defined |

**Which caloric fit is used**: the configuration key `INCOMP_PREFER_CHEBYSHEV_CALORIC` selects between the polynomial and the Chebyshev version of density and specific heat. **Its default is true: the Chebyshev fits are used** (`include/CoolProp/detail/configuration_keys.h:115`). The two differ slightly where `fit_source` is `tabular_data`.

### 10.3 Load-time checks

- density and specific heat must be present in at least one form. An unknown type is an error for these two and means "not set" for the others.
- `*_cheb` must be `chebyshev`; a fluid may not have a Chebyshev fit under both names.
- Chebyshev fits need 0 < Trange[0] < Trange[1] and must cover [Tmin, Tmax] within 1e-6 max(1, Tmax - Tmin). ZS10, ZS25, ZS40 and ZS45 have a specific-heat range that starts 2 K below Tmin on purpose. HFE2 has Trange[1] = 337.41999999999996 against Tmax = 337.42: compare with the tolerance, not exactly.
- **A fluid is "pure" when its density matrix has one column**, not because of `xid`. Both density fits must agree.
- Derivative and integral matrices needed for enthalpy and entropy are prepared once here.
- A later fluid with the same name replaces the earlier one if the pure/solution class is the same.
- If one shipped fluid fails, a message is printed and the remaining ones are not loaded.
- `LiBr` is data in this set; an older built-in special class for it is disabled.

---

## 11. `TRANSPORT`

76 fluids have the block; all 76 have a `viscosity`, 72 a `conductivity` (missing: DimethylEther, HydrogenSulfide, Krypton, PropyleneGlycol). Read by `FL.h:516-1107`. This section defines the fields and forms. Hard-coded models and the conformal state solver belong in the transport specification.

### 11.1 Choosing the model

`viscosity` or `conductivity` can be an array. **Only the first element is used and read**; an empty array is an error. The per-fluid table is in appendix B. `BibTeX` is required.

Viscosity, first match when reading:

1. `type` = `ECS` (15 fluids: 7 with Propane, 7 with R134a, 1 with Nitrogen as reference),
2. `type` = `rhosr-CS` (4: R1233zd(E), R124, R152A, R22),
3. `type` = `Chung` (2: Cyclopentane, Isopentane),
4. `hardcoded` = name (8),
5. three separate stages `dilute`, `initial_density` (optional), `higher_order` (47).

Conductivity: `ECS` (17: 8 Propane, 8 R134a, 1 Nitrogen), `hardcoded` (5), stages `dilute`, `residual`, `critical` (50).

The result is the sum of the stages. If no model exists the request fails with "... model is not available for this fluid". Transport properties are refused for 1e-9 < Q < 1 - 1e-9 (`HB:905-911`). For mixtures: ln eta = sum x_i ln eta_i and lambda = sum x_i lambda_i, each component evaluated at the mixture's T and molar density (`HB:913-935`, `1182-1204`).

### 11.2 Lennard-Jones parameters

`sigma_eta` (m) and `epsilon_over_k` (K) are read from the viscosity object when **both** are present (48 fluids). Otherwise (28 fluids, and every fluid without a `TRANSPORT` block) they are estimated after Chung et al., Ind. Eng. Chem. Res. 27 (1988) 671:

sigma = 0.809e-9 m / (rho_red / 1000)^(1/3), epsilon/k = T_red / 1.2593,

with T_red in K and rho_red in mol/m^3 from the active EOS. If `TRANSPORT` exists but has no viscosity they stay unset; this does not occur.

### 11.3 Viscosity stages (all results in Pa s)

Tstar = T / (epsilon/k), sigma in nm, M in g/mol.

Collision integral for the kinetic theory form (Neufeld et al. 1972): Omega = 1.16145 Tstar^-0.14874 + 0.52487 exp(-0.77320 Tstar) + 2.16178 exp(-2.43787 Tstar).

| `dilute.type` | Fields | eta_0 | Fluids |
|---|---|---|---|
| `collision_integral` | a, t, molar_mass (kg/mol), C | C sqrt(M T) / (sigma^2 exp(sum a (ln Tstar)^t)), M from the block | 18 |
| `expression` | section 11.6 | formula | 16 |
| `powers_of_T` | a, t | sum a T^t | 7 |
| `powers_of_Tr` | a, t, T_reducing | sum a (T/T_reducing)^t | 1 (n-Pentane) |
| `collision_integral_powers_of_Tstar` | a, t, T_reducing, C | C sqrt(T) / sum a (T/T_reducing)^t | 1 (HydrogenSulfide) |
| `kinetic_theory` | none | 26.692e-9 sqrt(M T) / (sigma^2 Omega), M from the EOS | 1 (R125) |
| `hardcoded` | Ethane, Cyclohexane, CarbonDioxideLaeseckeJPCRD2017 | | 3 |

| `initial_density.type` | Fields | Contribution | Fluids |
|---|---|---|---|
| `Rainwater-Friend` | b, t | eta_0 rho B, B = 6.02214129e23 sigma_m^3 sum b Tstar^t (sigma in m) | 18 |
| `expression` | | the formula gives the whole contribution in Pa s, not B | 13 |
| `empirical` | n, d, t, T_reducing, rhomolar_reducing | sum n (rho/rho_r)^d (T_r/T)^t | 1 (CycloHexane) |
| absent | | 0 | 15 |

`higher_order.type`:

- `modified_Batschinski_Hildebrand` (20): fields `T_reduce`, `rhomolar_reduce`, `a, d1, t1, gamma, l`, `f, d2, t2`, `g, h`, `p, q`. With delta = rho/rho_r, tau = T_r/T:
  sum a delta^d1 tau^t1 exp(**gamma** delta^l) + (sum f delta^d2 tau^t2) (1/(delta0 - delta) - 1/delta0), delta0 = (sum g tau^h) / (sum p tau^q).
  The exponent has a plus sign; the file stores gamma = 0 or -1.
- `expression` (16).
- `friction_theory` (3: HydrogenSulfide, n-Pentane, SulfurHexafluoride; Quinones-Cisneros and Deiters): fields `T_reduce, c1, c2`, three-element arrays `Ai, Aa, Ar, Aaa` with exponents `Na, Nr, Naa`, exactly one of `Arr` or `Adrdr` with `Nrr`, optional `Aii` + `Nii`, optional `Arrr` + `Nrrr` + `Aaaa` + `Naaa`. With tau = T_r/T, psi1 = exp(tau) - c1, psi2 = exp(tau^2) - c2, each coefficient is k = (A0 + A1 psi1 + A2 psi2) tau^N (N = 1 for `Ai`). Pressures in **bar**: p, p_r = T (dp/dT)_rho, p_a = p - p_r, p_id = rho R T, Dp = p_r - p_id.
  eta = k_a p_a + k_r Dp + k_i p_id + k_aa p_a^2 + k_drdr Dp^2 + k_rr p_r^2 + k_ii p_id^2 + k_rrr p_r^3 + k_aaa p_a^3.
- `hardcoded` (8): Benzene, CarbonDioxideLaeseckeJPCRD2017, Ethane, Hydrogen (Hydrogen and ParaHydrogen), n-Heptane, n-Hexane, Toluene.

### 11.4 Whole viscosity models

- `ECS`: `reference_fluid`, `psi` = {`a`, `t`, `rhomolar_reducing`}, sigma_eta, epsilon_over_k. psi(rho) = sum a (rho/rho_r)^t corrects the density at which the reference fluid is evaluated. Klein, McLinden and Laesecke 1997; Huber et al. 2003.
- `rhosr-CS`: `C`, `c_liq[4]`, `c_vap[4]`, `rhosr_critical`, `x_crossover` (finite and > 0, otherwise an error). x = rho R (tau dalphar/dtau - alphar) / rhosr_critical; f_liq and f_vap are cubics in x; w = 1/(1 + exp(-100 (x - x_crossover))); eta = eta_0 (1 + C (exp(w f_liq + (1-w) f_vap) - 1)), eta_0 from kinetic theory.
- `Chung`: `rhomolar_critical`, `T_critical`, `molar_mass` (kg/mol), `dipole_moment_D` (debye), `acentric`; `kappa` is ignored and taken as 0. Constants in `TR:697-742`.
- `hardcoded`: Water, HeavyWater, HeavyWater-IAPWS-2020, Helium, R23, Methanol, m-Xylene, o-Xylene, p-Xylene. HeavyWater uses the 2020 one.

An unknown type or hard-coded name is a load error.

### 11.5 Conductivity (all results in W/(m K))

| `dilute.type` | Fields | lambda_0 | Fluids |
|---|---|---|---|
| `ratio_of_polynomials` | A, n, B, m, T_reducing | sum A Tr^n / sum B Tr^m, Tr = T/T_reducing | 33 |
| `expression` | | formula | 12 |
| `eta0_and_poly` | A, t | A_0 eta_0 (in microPa s) + sum over i >= 1 of A_i tau^t_i, tau of the EOS | 3 (Air, Argon, Oxygen) |
| `hardcoded` | CO2, CarbonDioxideHuberJPCRD2016, Ethane, none | | 2 |

| `residual.type` | Fields | Contribution | Fluids |
|---|---|---|---|
| `polynomial` | B, d, t, T_reducing, rhomass_reducing (kg/m^3) | sum B (T_r/T)^t (rho_mass/rho_r)^d | 35 |
| `expression` | | formula | 12 |
| `polynomial_and_exponential` | A, d, t, gamma, l | sum A tau^t delta^d exp(-gamma delta^l), tau and delta of the EOS | 3 |

Any reducing values stored with `polynomial_and_exponential` are ignored.

`critical.type` = `simplified_Olchowy_Sengers` (45), or `hardcoded` = None (4: R404A, R407C, R410A, R507A) or R123 (1). The names Ammonia and CarbonDioxideScalabrinJPCRD2006 are known but not used by an active entry.

Simplified Olchowy-Sengers parameters, all optional (`include/CoolProp/CoolPropFluid.h:197-215`):

| Key | Default | |
|---|---|---|
| `qD` | 2e9 1/m | inverse cut-off length |
| `zeta0` | 1.94e-10 m | |
| `GAMMA` | 0.0496 | |
| `gamma` | 1.239 | |
| `R0` | 1.03 | |
| `T_ref` | 1.5 T_red | K |
| `nu` | 0.63 | fixed; a value in the file is not read (CarbonDioxide has one, equal to 0.63) |
| k | 1.3806488e-23 J/K | fixed |

Formula (`TR:794-844`): with T_red, rho_red, p_red of the EOS reducing state and D(T) = (dp/drho)_T at the given density,

X = (p_red rho / rho_red^2) (1/D(T) - (T_ref/T)/D(T_ref)); zero enhancement if X < 10 eps; zeta = zeta0 (X/GAMMA)^(nu/gamma);

W = (2/pi) (((cp-cv)/cp) atan(qD zeta) + (cv/cp) qD zeta); W0 = (2/pi) (1 - exp(-1 / (1/(qD zeta) + (qD zeta)^2 / (3 delta^2))));

lambda_c = rho cp R0 k T / (6 pi eta zeta) (W - W0).

`ECS` conductivity: `reference_fluid`, `psi` {a, t, rhomolar_reducing}, `f_int` {a, t, T_reducing} with f_int(T) = sum a (T/T_r)^t; the critical part is always the simplified Olchowy-Sengers term **with the defaults above**; the block's own `q_D` is ignored (B-3).

`hardcoded` whole models: Water, HeavyWater, HeavyWater-IAPWS-2021, Methane, R23, Helium. HeavyWater uses the 2021 one.

### 11.6 `expression` blocks

A stage can carry its own formula as text (`src/expression/ExpressionBlock.cpp:13-43`, `src/expression/Expression.cpp`).

| Key | Meaning |
|---|---|
| `formula` | the program text (required) |
| `state_variables` | list of the state variables the formula may read |
| `constants` | name to number |
| `arrays` | name to list of numbers |
| `note` | ignored |

Example (illustrative): `let Tr = T/Tc` on one line, then `1e-3*sum(i: a[i]*Tr^i)/sum(i: b[i]*Tr^i)`. Results are in SI units.

Language:

- A program is zero or more `let name = expression` statements followed by exactly one result expression. Statements are separated by a newline or a semicolon. So an expression cannot be broken over lines.
- Names: letters, digits, underscore, case-sensitive. Numbers: digits, optional decimal point and exponent.
- Operators: `+ -` (lowest), `* /`, unary minus, `^` (highest, right-associative). So `-a^b` is -(a^b), `-a*b` is (-a)*b and `a^-b` is allowed. Parentheses as usual.
- Functions: `exp ln log10 sqrt abs sinh cosh tanh sin cos atan` with one argument, `pow` with two.
- `sum(i: body)` runs the index from 0 to N-1, N being the common length of all arrays subscripted with that index in the body. At least one such array is needed, lengths must agree, and the subscript must be the plain index. The index can be used as a number. Nested sums are not allowed.
- State variables that may be declared: `T`, `P`, `Dmolar`, `Dmass`, `molar_mass`, `Smolar_residual`, `Bvirial`, `dBvirial_dT`, in SI units.
- A name resolves to a `let`, then a declared state variable, then a constant. An undeclared state variable, an unknown name, a `let` that hides a state variable, a declared but unused state variable, and a state variable that is also a constant or array are load errors.
- Arithmetic follows IEEE rules: log(0) or 0/0 give infinities or NaN without an error. A state variable that is not finite is an error.
- Values are evaluated as written, power by the general power function, sums in index order starting from 0.

---

## 12. Things that must match to get the same numbers

1. T_min, T_triple and p_triple from `sat_min_liquid`, not from `Ttriple`.
2. The per-fluid gas constant, and R = 8.3144598 for the derived `-SRK` and `-PengRobinson` fluids.
3. `reducing`, not `critical`, for tau and delta; the superancillary critical point for reported T_c, p_c, rho_c.
4. No exponential factor for l = 0 or m = 0; plus signs in GaoB and Batschinski-Hildebrand.
5. T_c inside a cp0 term, not T_red.
6. `using_tau_r` over the description text.
7. Last-wins for binary pairs, first-wins for predefined mixtures and cubic aliases.
8. beta inverted when the pair order is reversed.
9. First array element for transport.
10. Default Chung values for missing Lennard-Jones parameters.
11. Case-sensitive JSON keys.
12. Chebyshev density and specific heat for incompressible fluids by default (`INCOMP_PREFER_CHEBYSHEV_CALORIC` = true).
13. The older parameter values in the cubic file.

---

## 13. Suspected bugs

Status "proven" means a published value or identity was compared with the output of the 8.1.0 DLL.

### B-1 Water, melting pressure of ice VI (proven, data)

`dev/fluids/Water.json:98` has p_0 = 623.4 MPa for the fourth part. The IAPWS release on melting pressures (2011) and Wagner et al., J. Phys. Chem. Ref. Data 40 (2011) 043103 give the ice V - ice VI - liquid triple point as 273.31 K and **632.4 MPa**: two digits are swapped.

- Published check value: p(320 K) = 1356.76 MPa. File: 1337.448 MPa. With 632.4: 1356.757 MPa.
- Continuity: the ice V part of the same file gives 632.399 MPa at 273.31 K.
- DLL: at 800 MPa it reports T_melt = 287.57 K, which is the value for 623.4; the correct one is 286.72 K.

Effect: all pressures on this branch are 1.42 % too low, T_melt about 0.8 K too high, so valid liquid states just above the melting line are refused above 632 MPa (below that the ice V part, which comes first, is used). CoolProp's own test allows 1 K here (`Anc.cpp:299-305`) and so does not notice.

### B-2 ODP of 99999999 (proven, data)

Eleven fluids have the "unknown" marker with the wrong sign: ODP = +99999999, which passes the check for negative values. n-Perfluorobutane, n-Perfluorohexane, n-Perfluoropentane, PropyleneGlycol, R1123, R1132(E), R1132a, R1224YDZ, R1233zd(E), Tetrahydrofuran, VinylChloride. The DLL returns 99999999 for `Props1SI("R1233zd(E)", "ODP")`. ODP is relative to R11 = 1, so this is not a possible value. The other unknown markers in the same blocks are negative.

In ten of these (not R1132a) GWP100 is 0.0, which looks like an unset default as well. For n-Perfluorobutane (PFC-3-1-10) the IPCC AR5 value is about 9200, not 0; the same goes for the other two perfluoroalkanes. These should be reported as "not specified".

### B-3 `q_D` of the ECS conductivity block is ignored (behaviour proven, effect to be judged)

17 ECS conductivity blocks store `q_D` but the reader never looks at it and uses 2e9 1/m. Proof that it is ignored: R14, R218, R142b and R13 were loaded a second time in the DLL with q_D = 1; the conductivity near the critical point was identical to the last digit.

12 blocks have the default value anyway. Five do not:

| Fluid | q_D in file, 1/m | change of lambda at 1.01 T_red, rho_red if it were used |
|---|---|---|
| R14 | 4.4137e9 | +12.6 % |
| RC318 | 2.8083e9 | +6.5 % |
| R13 | 2.8601e9 | +4.9 % |
| R142b | 1.6243e9 | -3.5 % |
| R218 | 9.1707e8 | -14.6 % |

To settle it: compare with the published tables of McLinden, Klein and Perkins, Int. J. Refrig. 23 (2000) 43 or Huber, Laesecke and Perkins, Ind. Eng. Chem. Res. 42 (2003) 3163, or with REFPROP. Until then match CoolProp. (The file labels the unit "m"; the values are clearly 1/m.)

### B-4 Upper-case name of R1233zd(E) (proven, minor)

`R1233ZD(E)` is found by the cubic backend but not by HEOS, unlike every other fluid, because the upper-case name is not registered (section 2.2).

### B-5 Melting temperature `T_m` holds the boiling temperature (data, harmless)

Nitrogen 77.34 K (melts at 63.15), Argon 87.28 (83.8), Ethylene 169 (104.0), Methanol 337.8 (175.6). The field is never used.

### B-6 Copied environmental blocks (data, harmless)

`Name` in the block is "R115" for R13I1, "DiethylEther" for R40 and "Water" for HeavyWater. The R13I1 numbers were corrected (GWP100 0.4) but its ODP is unknown; R40 has no values although its published ODP is 0.02. The DLL gives an error, not a wrong number.

### B-7 Two behaviours of the melting line that are inconsistent but have no visible effect in the shipped data

T(p) for Simon parts checks T_0 where p(T) checks T_min (section 6.3). A round trip T to p to T over every part of all 30 fluids was exact except where Water's ice V and ice VI branches overlap, which is B-1.

---

# Appendix A - Equations, melting lines and surface tension per fluid

Reference keys are those of `CoolPropBibTeXLibrary.bib`. The first EOS key is the one in use.

| Fluid | CAS | EOS (active; further entries) | Residual term types (active) | Melting line | Surface tension |
|---|---|---|---|---|---|
| 1-Butene | 106-98-9 | Lemmon-FPE-2005 | Power | - | Mulero-JPCRD-2012 |
| Acetone | 67-64-1 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| Air | AIR.PPF | Lemmon-JPCRD-2000 | Power | Simon [Lemmon-JPCRD-2000] | - |
| Ammonia | 7664-41-7 | Gao-JPCRD-2023; TillnerRoth-DKV-1993 | Power, Gaussian, GaoB | - | Mulero-JPCRD-2012 |
| Argon | 7440-37-1 | Tegeler-JPCRD-1999 | Power, Gaussian | polynomial_in_Tr [Tegeler-JPCRD-1999] | Mulero-JPCRD-2012 |
| Benzene | 71-43-2 | Thol-HTHP-2012 | Power, Gaussian | - | Mulero-JPCRD-2012 |
| CarbonDioxide | 124-38-9 | Span-JPCRD-1996 | Power, Gaussian, NonAnalytic | polynomial_in_Theta [Span-JPCRD-1996] | Mulero-JPCRD-2012 |
| CarbonMonoxide | 630-08-0 | Lemmon-JCED-2006 | Power | Simon [Barreiros-JCT-1982] | Mulero-JPCRD-2012 |
| CarbonylSulfide | 463-58-1 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| Chlorine | 7782-50-5 | Thol-AICHE-2021 | Power, Gaussian | - | - |
| cis-2-Butene | 590-18-1 | Lemmon-FPE-2005 | Power | - | Mulero-JPCRD-2014 |
| CycloHexane | 110-82-7 | Zhou-JPCRD-2014 | Power, Gaussian | Simon [Penoncello-IJT-1995] | Mulero-JPCRD-2012 |
| Cyclopentane | 287-92-3 | Gedanitz-JCED-2015 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| CycloPropane | 75-19-4 | Polt-CT-1992 | Power | - | Mulero-JPCRD-2014 |
| D4 | 556-67-2 | Thol-JCED-2016-D4; Colonna-FPE-2006 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| D5 | 541-02-6 | Thol-FPE-2019-siloxanes; Colonna-FPE-2006 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| D6 | 540-97-6 | Colonna-FPE-2008 | Power | - | Mulero-JPCRD-2014 |
| Deuterium | 7782-39-0 | Richardson-JPCRD-2013 | Power, Gaussian | Simon [Diatschenko-PRB-1985] | Mulero-JPCRD-2012 |
| Dichloroethane | 107-06-2 | Thol-MP-2017-Dichloroethane | Power, Gaussian | - | - |
| DiethylEther | 60-29-7 | Thol-IJT-2014 | Power | - | Mulero-JPCRD-2014 |
| DimethylCarbonate | 616-38-6 | Zhou-JPCRD-2011 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| DimethylEther | 115-10-6 | Wu-JPCRD-2011 | Power, Gaussian | - | Mulero-JPCRD-2012 |
| Ethane | 74-84-0 | Buecker-JPCRD-2006 | Power, Gaussian | polynomial_in_Tr [Buecker-JPCRD-2006] | Mulero-JPCRD-2012 |
| Ethanol | 64-17-5 | Schroeder-JPCRD-2014 | Power, Gaussian | Simon [Sun-BBPC-1988] | Mulero-JPCRD-2012 |
| EthylBenzene | 100-41-4 | Zhou-JPCRD-2012 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| Ethylene | 74-85-1 | Smukala-JPCRD-2000 | Power, Gaussian | polynomial_in_Tr [Smukala-JPCRD-2000] | Mulero-JPCRD-2012 |
| EthyleneOxide | 75-21-8 | Thol-CES-2015,Thol-CES-2015-CORR,Thol-THESIS-2015 | Power, Gaussian | - | - |
| Fluorine | 7782-41-4 | deReuck-BOOK-1990 | Power, Exponential | polynomial_in_Tr [deReuck-BOOK-1990] | Mulero-JPCRD-2012 |
| HeavyWater | 7789-20-0 | Herrig-JPCRD-2019 | Power, Gaussian | polynomial_in_Tr [Herrig-JPCRD-2019] | IAPWS-SurfaceTension-1994 |
| Helium | 7440-59-7 | OrtizVega-NISTIR-2023; OrtizVega-2010 | Power, Gaussian | Simon [Datchi-PRB-2000] | Mulero-JPCRD-2012 |
| HFE143m | 421-14-7 | Akasaka-IJR-2012 | Power | - | - |
| Hydrogen | 1333-74-0 | Leachman-JPCRD-2009 | Power, Gaussian | Simon [Datchi-PRB-2000] | Mulero-JPCRD-2012 |
| HydrogenChloride | 7647-01-0 | Thol-JCED-2018-HCl; Thol-THESIS-2015 | Power, Gaussian | - | - |
| HydrogenSulfide | 7783-06-4 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| IsoButane | 75-28-5 | Buecker-JPCRD-2006B | Power, Gaussian | polynomial_in_Tr [Buecker-JPCRD-2006B] | Mulero-JPCRD-2012 |
| IsoButene | 115-11-7 | Lemmon-FPE-2005 | Power | - | Mulero-JPCRD-2012 |
| Isohexane | 107-83-5 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| Isopentane | 78-78-4 | Lemmon-JCED-2006 | Power | Simon [Reeves-JCP-1964] | Mulero-JPCRD-2012 |
| Krypton | 7439-90-9 | Lemmon-JCED-2006 | Power | Simon [Michels-PHYSICA-1962] | Mulero-JPCRD-2012 |
| m-Xylene | 108-38-3 | Zhou-JPCRD-2012 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| MD2M | 141-62-8 | Thol-JCED-2017-siloxanes; Colonna-FPE-2008 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| MD3M | 141-63-9 | Thol-FPE-2019-siloxanes; Colonna-FPE-2008 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| MD4M | 107-52-8 | Thol-FPE-2019-siloxanes; Colonna-FPE-2006 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| MDM | 107-51-7 | Thol-JCED-2017-siloxanes; Colonna-FPE-2008 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| Methane | 74-82-8 | Setzmann-JPCRD-1991 | Power, Gaussian | Simon [Abramson-HPR-2011] | Mulero-JPCRD-2012 |
| Methanol | 67-56-1 | deReuck-BOOK-1993; Piazza-FPE-2013 | Exponential, DoubleExponential | polynomial_in_Theta [deReuck-BOOK-1993] | Mulero-JPCRD-2012 |
| MethylLinoleate | 112-63-0 | Huber-EF-2009 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| MethylLinolenate | 301-00-8 | Huber-EF-2009 | Power, Gaussian | - | - |
| MethylOleate | 112-62-9 | Huber-EF-2009 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| MethylPalmitate | 112-39-0 | Huber-EF-2009 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| MethylStearate | 112-61-8 | Huber-EF-2009 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| MM | 107-46-0 | Thol-FPE-2016-MM,Thol-THESIS-2015; Colonna-FPE-2006 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| n-Butane | 106-97-8 | Buecker-JPCRD-2006B | Power, Gaussian | polynomial_in_Tr [Buecker-JPCRD-2006B] | Mulero-JPCRD-2012 |
| n-Decane | 124-18-5 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| n-Dodecane | 112-40-3 | Lemmon-EF-2004 | Power | - | Mulero-JPCRD-2012 |
| n-Heptane | 142-82-5 | Span-IJT-2003B | Power | - | Mulero-JPCRD-2012 |
| n-Hexane | 110-54-3 | Thol-FPE-2019-alkanes-hexane; Span-IJT-2003B | Power, Gaussian | - | Mulero-JPCRD-2012 |
| n-Nonane | 111-84-2 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| n-Octane | 111-65-9 | Beckmueller-JPCRD-2022-octane; Span-IJT-2003B | Power, Gaussian | - | Mulero-JPCRD-2012 |
| n-Pentane | 109-66-0 | Thol-FPE-2019-alkanes-pentane; Span-IJT-2003B | Power, Gaussian | Simon [Reeves-JCP-1964] | Mulero-JPCRD-2012 |
| n-Perfluorobutane | 355-25-9 | Gao-2022-CxFy | Power, Gaussian | - | - |
| n-Perfluorohexane | 355-42-0 | Gao-2022-CxFy | Power, Gaussian | - | - |
| n-Perfluoropentane | 678-26-2 | Gao-2022-CxFy | Power, Gaussian | - | - |
| n-Propane | 74-98-6 | Lemmon-JCED-2009 | Power, Gaussian | Simon [Reeves-JCP-1964] | Mulero-JPCRD-2012 |
| n-Undecane | 1120-21-4 | Aleksandrov-TE-2011 | Power | - | Mulero-JPCRD-2014 |
| Neon | 7440-01-9 | Thol-JPCRD-2019-Neon; Katti-ACE-1986 | Power, Gaussian | polynomial_in_Theta [Bell-NeonMelting-2026] | Mulero-JPCRD-2012 |
| Neopentane | 463-82-1 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2014 |
| Nitrogen | 7727-37-9 | Span-JPCRD-2000 | Power, Gaussian | polynomial_in_Tr [Span-JPCRD-2000] | Mulero-JPCRD-2012 |
| NitrousOxide | 10024-97-2 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| Novec649 | 756-13-8 | McLinden-JCED-2015-Novec649 | Power, Gaussian | - | - |
| o-Xylene | 95-47-6 | Zhou-JPCRD-2012 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| OrthoDeuterium | 7782-39-0o | Richardson-JPCRD-2013 | Power, Gaussian | Simon [Diatschenko-PRB-1985] | - |
| OrthoHydrogen | 1333-74-0o | Leachman-JPCRD-2009 | Power, Gaussian | Simon [Datchi-PRB-2000] | - |
| Oxygen | 7782-44-7 | Schmidt-FPE-1985,Stewart-JPCRD-1991 | Power | Simon [Younglove-NIST-1982] | Mulero-JPCRD-2012 |
| p-Xylene | 106-42-3 | Zhou-JPCRD-2012 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| ParaDeuterium | 7782-39-0p | Richardson-JPCRD-2013 | Power, Gaussian | Simon [Diatschenko-PRB-1985] | - |
| ParaHydrogen | 1333-74-0p | Leachman-JPCRD-2009 | Power, Gaussian | Simon [Younglove-NIST-1982] | Mulero-JPCRD-2012 |
| Propylene | 115-07-1 | Lemmon-PROPYLENE-2013 | Power, Gaussian | Simon [Reeves-JCP-1964] | Mulero-JPCRD-2012 |
| PropyleneGlycol | 57-55-6 | Eisenbach-JPCRD-2021 | Power, Gaussian | - | - |
| Propyne | 74-99-7 | Polt-CT-1992 | Power, Exponential | - | Mulero-JPCRD-2012 |
| R11 | 75-69-4 | Jacobsen-FPE-1992; Span-IJT-2003C | Power | - | Mulero-JPCRD-2012 |
| R1123 | 359-11-5 | Akasaka-IJR-2020-R1123 | Power, Gaussian | - | - |
| R113 | 76-13-1 | Marx-BOOK-1992 | Power | - | Mulero-JPCRD-2012 |
| R1130(E) | 156-60-5 | Huber-IJT-2025-R1130E | Power, Exponential, Gaussian | - | - |
| R1132(E) | 1630-78-0 | Akasaka-IJT-2024-R1132E | Power, Gaussian | - | - |
| R1132a | 75-38-7 | Akasaka-IJT-2026-R1132a | Power, Exponential, Gaussian | - | Akasaka-IJT-2026-R1132a |
| R114 | 76-14-2 | Platzer-BOOK-1990 | Power, Exponential | - | Mulero-JPCRD-2012 |
| R115 | 76-15-3 | Lemmon-JCED-2016-365227 | Power | - | - |
| R116 | 76-16-4 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| R12 | 75-71-8 | Marx-BOOK-1992 | Power | - | Mulero-JPCRD-2012 |
| R1224YDZ | 111512-60-8 | Akasaka-IJT-2023-R1224ydZ | Power, Gaussian | - | - |
| R123 | 306-83-2 | Younglove-JPCRD-1994; Span-IJT-2003C | Power | - | Mulero-JPCRD-2012 |
| R1233zd(E) | 102687-65-0 | Akasaka-JPCRD-2022-R1233zdE | Power, Gaussian | - | - |
| R1234yf | 754-12-1 | Lemmon-IJT-2022; Richter-JCED-2011 | Power, Gaussian | - | Mulero-JPCRD-2012 |
| R1234ze(E) | 29118-24-9 | Thol-IJT-2016-R1234zeE; Thol-IJT-2016-R1234zeE,McLinden-PURDUE-2010 | Power, Gaussian | - | Mulero-JPCRD-2014 |
| R1234ze(Z) | 29118-25-0 | Akasaka-JCED-2019; Akasaka-DELFT-2013 | Power, Gaussian | - | Kondou-IJR-2015 |
| R124 | 2837-89-0 | deVries-ICR-1995 | Power | - | Mulero-JPCRD-2012 |
| R1243zf | 677-21-4 | Akasaka-IJT-2025-R1243zf | Power, Exponential, Gaussian | - | - |
| R125 | 354-33-6 | Lemmon-JPCRD-2005 | Lemmon2005 | - | Mulero-JPCRD-2012 |
| R13 | 75-72-9 | Platzer-BOOK-1990 | Power, Exponential | - | Mulero-JPCRD-2012 |
| R1336mzz(E) | 66711-86-2 | Akasaka-IJT-2023 | Power, Gaussian | - | - |
| R1336mzz(Z) | 692-49-9 | McLinden-JCED-2020-R1336mzzZ | Power, Gaussian | - | - |
| R134a | 811-97-2 | TillnerRoth-JPCRD-1994 | Power | - | Mulero-JPCRD-2012 |
| R13I1 | 2314-97-8 | Lemmon-JCED-2016-365227 | Power | - | - |
| R14 | 75-73-0 | Platzer-BOOK-1990 | Power, Exponential | - | Mulero-JPCRD-2012 |
| R141b | 1717-00-6 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| R142b | 75-68-3 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| R143a | 420-46-2 | LemmonJacobsen-JPCRD-2000 | Power | - | Mulero-JPCRD-2014 |
| R152A | 75-37-6 | Outcalt-JPCRD-1996-R152A; Span-IJT-2003C | Power | - | Mulero-JPCRD-2012 |
| R161 | 353-36-6 | Wu-IJT-2012 | Power, Gaussian | - | Mulero-JPCRD-2012 |
| R21 | 75-43-4 | Platzer-BOOK-1990 | Power, Exponential | - | Mulero-JPCRD-2012 |
| R218 | 76-19-7 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| R22 | 75-45-6 | Kamei-IJT-1995 | Power | - | Mulero-JPCRD-2012 |
| R227EA | 431-89-0 | Lemmon-JCED-2016-365227 | Power, Gaussian | - | Mulero-JPCRD-2012 |
| R23 | 75-46-7 | Penoncello-JPCRD-2003 | Power | - | Mulero-JPCRD-2012 |
| R236EA | 431-63-0 | Rui-FPE-2013 | Power, Gaussian | - | Mulero-JPCRD-2012 |
| R236FA | 690-39-1 | Pan-FPE-2012 | Power, Gaussian | - | Mulero-JPCRD-2012 |
| R245ca | 679-86-7 | Zhou-IJT-2016-R245ca | Power, Gaussian | - | Mulero-JPCRD-2012 |
| R245fa | 460-73-1 | Akasaka-JPCRD-2015-R245fa; Lemmon-JCED-2006 | Power, Gaussian | - | Mulero-JPCRD-2012 |
| R32 | 75-10-5 | TillnerRoth-JPCRD-1997 | Power | - | Mulero-JPCRD-2012 |
| R365MFC | 406-58-6 | Lemmon-JCED-2016-365227 | Power, Gaussian | - | Mulero-JPCRD-2012 |
| R40 | 74-87-3 | Thol-IJT-2014 | Power | - | Mulero-JPCRD-2014 |
| R404A | R404A.PPF | Lemmon-IJT-2003 | Power | - | Okada-IJT-1999 |
| R407C | R407C.PPF | Lemmon-IJT-2003 | Power | - | Okada-IJT-1999 |
| R41 | 593-53-3 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| R410A | R410A.PPF | Lemmon-IJT-2003 | Power | - | Okada-IJT-1999 |
| R507A | R507A.PPF | Lemmon-IJT-2003 | Power | - | Okada-IJT-1999 |
| RC318 | 115-25-3 | Platzer-BOOK-1990 | Power, Exponential | - | Mulero-JPCRD-2012 |
| SES36 | SES36.ppf | Thol-2012 | Power, Gaussian | - | - |
| SulfurDioxide | 7446-09-5 | Gao-JCED-2016; Lemmon-JCED-2006 | Power, Gaussian | - | Mulero-JPCRD-2012 |
| SulfurHexafluoride | 2551-62-4 | Guder-JPCRD-2009 | Power, Gaussian | - | Mulero-JPCRD-2012 |
| Tetrahydrofuran | 109-99-9 | Fiedler-IJT-2023-THF | Power, Gaussian | - | - |
| Toluene | 108-88-3 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |
| trans-2-Butene | 624-64-6 | Lemmon-FPE-2005 | Power | - | Mulero-JPCRD-2014 |
| VinylChloride | 75-01-4 | Thol-IJT-2022-VinylChloride | Power, Gaussian | - | - |
| Water | 7732-18-5 | Wagner-JPCRD-2002 | Power, Gaussian, NonAnalytic | polynomial_in_Tr [IAPWS-Melting-2011] | Mulero-JPCRD-2012 |
| Xenon | 7440-63-3 | Lemmon-JCED-2006 | Power | - | Mulero-JPCRD-2012 |

# Appendix B - Transport models in force per fluid

Stages are shown as dilute / initial density / higher order for viscosity and dilute / residual / critical for conductivity; "hard:" marks a hard-coded stage, "-" an absent one.

| Fluid | Viscosity in force [reference] | Thermal conductivity in force [reference] |
|---|---|---|
| Air | collision_integral / - / modified_Batschinski_Hildebrand [Lemmon-IJT-2004] | eta0_and_poly / polynomial_and_exponential / simplified_Olchowy_Sengers [Lemmon-IJT-2004] |
| Ammonia | expression / expression / expression [Monogenidou-JPCRD-2018-ammonia] | expression / expression / simplified_Olchowy_Sengers [Monogenidou-JPCRD-2018-ammonia-conductivity] |
| Argon | collision_integral / - / modified_Batschinski_Hildebrand [Lemmon-IJT-2004] | eta0_and_poly / polynomial_and_exponential / simplified_Olchowy_Sengers [Lemmon-IJT-2004] |
| Benzene | collision_integral / Rainwater-Friend / hard:Benzene [Avgeri-JPCRD-2014-Benzene] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Assael-JPCRD-2012-Benzene] |
| CarbonDioxide | hard:CarbonDioxideLaeseckeJPCRD2017 / Rainwater-Friend / hard:CarbonDioxideLaeseckeJPCRD2017 [Laesecke-JPCRD-2017-CO2] | hard:CarbonDioxideHuberJPCRD2016 / polynomial / simplified_Olchowy_Sengers [Huber-JPCRD-2016-CO2] |
| CycloHexane | hard:Cyclohexane / empirical / modified_Batschinski_Hildebrand [Tariq-JPCRD-2014-Cyclohexane] | expression / expression / simplified_Olchowy_Sengers [Koutian-JPCRD-2017-Cyclohexane] |
| Cyclopentane | Chung [Chung-IECR-1988] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Vassiliou-JPCRD-2015-pentanes] |
| DimethylEther | collision_integral / - / modified_Batschinski_Hildebrand [Meng-JCED-2012] | none |
| Ethane | hard:Ethane / - / hard:Ethane [Friend-JPCRD-1991] | hard:Ethane / polynomial / simplified_Olchowy_Sengers [Friend-JPCRD-1991] |
| Ethanol | powers_of_T / Rainwater-Friend / modified_Batschinski_Hildebrand [Kiselev-IECR-2005] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Assael-JPCRD-2013-Ethanol] |
| EthylBenzene | expression / expression / expression [Meng-JPCRD-2017-ethylbenzene] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Mylona-JPCRD-2014-xylenes] |
| Ethylene | expression / expression / expression [Sotiriadou-IJT-2024-ethene] | expression / expression / simplified_Olchowy_Sengers [Assael-JPCRD-2016-Ethylene-Propylene] |
| HeavyWater | hardcoded HeavyWater-IAPWS-2020 [IAPWS-D2O-2020-Viscosity] | hardcoded HeavyWater-IAPWS-2021 [IAPWS-D2O-2021-ThermalConductivity] |
| Helium | hardcoded Helium [Arp-NIST-1998] | hardcoded Helium [Hands-CRYO-1981] |
| Hydrogen | collision_integral / Rainwater-Friend / hard:Hydrogen [Muzny-JCED-2013] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Assael-JPCRD-2011-Hydrogen] |
| HydrogenSulfide | collision_integral_powers_of_Tstar / Rainwater-Friend / friction_theory [QuinonesCisneros-JCED-2012] | none |
| IsoButane | collision_integral / Rainwater-Friend / modified_Batschinski_Hildebrand [Vogel-IJT-2000] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Perkins-JCED-2002-Isobutane] |
| Isopentane | Chung [Chung-IECR-1988] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Vassiliou-JPCRD-2015-pentanes] |
| Krypton | expression / - / expression [Polychroniadou-IJT-2022-Krypton] | none |
| m-Xylene | hardcoded m-Xylene [Cao-JPCRD-2016-mxylene] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Mylona-JPCRD-2014-xylenes] |
| Methane | expression / expression / expression [Sotiriadou-IJT-2025-methane] | hardcoded Methane [Friend-JPCRD-1989] |
| Methanol | hardcoded Methanol [Xiang-JPCRD-2006] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Sykioti-JPCRD-2013-Methanol] |
| n-Butane | collision_integral / Rainwater-Friend / modified_Batschinski_Hildebrand [Vogel-HTHP-1999] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Perkins-JCED-2002-nButane] |
| n-Decane | collision_integral / Rainwater-Friend / modified_Batschinski_Hildebrand [Huber-FPE-2004] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Huber-FPE-2005] |
| n-Dodecane | collision_integral / Rainwater-Friend / modified_Batschinski_Hildebrand [Huber-EF-2004] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Huber-EF-2004] |
| n-Heptane | collision_integral / Rainwater-Friend / hard:n-Heptane [Michailidou-JPCRD-2014-Heptane] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Assael-JPCRD-2013-Heptane] |
| n-Hexane | collision_integral / Rainwater-Friend / hard:n-Hexane [Michailidou-JPCRD-2013-Hexane] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Assael-JPCRD-2013-Hexane] |
| n-Nonane | collision_integral / Rainwater-Friend / modified_Batschinski_Hildebrand [Huber-FPE-2004] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Huber-FPE-2005] |
| n-Octane | collision_integral / Rainwater-Friend / modified_Batschinski_Hildebrand [Huber-FPE-2004] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Huber-FPE-2005] |
| n-Pentane | powers_of_Tr / - / friction_theory [QuinonesCisneros-JPCB-2006] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Vassiliou-JPCRD-2015-pentanes] |
| n-Propane | collision_integral / Rainwater-Friend / modified_Batschinski_Hildebrand [Vogel-JPCRD-1998] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Marsh-JCED-2002] |
| n-Undecane | expression / - / expression [Assael-JPCRD-2017-undecane] | expression / expression / simplified_Olchowy_Sengers [Assael-JPCRD-2017-undecane] |
| Nitrogen | expression / - / expression [Huber-IJT-2024-nitrogen] | expression / expression / simplified_Olchowy_Sengers [Sotiriadou-IJT-2025-nitrogen] |
| Novec649 | expression / expression / expression [Wen-JCED-2017-Novec649] | expression / expression / simplified_Olchowy_Sengers [Perkins-JCED-2018-Novec649] |
| o-Xylene | hardcoded o-Xylene [Cao-JPCRD-2016-oxylene] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Mylona-JPCRD-2014-xylenes] |
| Oxygen | collision_integral / - / modified_Batschinski_Hildebrand [Lemmon-IJT-2004] | eta0_and_poly / polynomial_and_exponential / simplified_Olchowy_Sengers [Lemmon-IJT-2004] |
| p-Xylene | hardcoded p-Xylene [Balogun-JPCRD-2015-pxylene] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Mylona-JPCRD-2014-xylenes] |
| ParaHydrogen | collision_integral / Rainwater-Friend / hard:Hydrogen [Muzny-JCED-2013] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Assael-JPCRD-2011-Hydrogen] |
| Propylene | ECS (Propane) [Huber-IECR-2003] | expression / expression / simplified_Olchowy_Sengers [Assael-JPCRD-2016-Ethylene-Propylene] |
| PropyleneGlycol | expression / expression / expression [Velliadou-IJT-2022-propyleneglycol] | none |
| R11 | ECS (R134a) [Klein-IJR-1997] | ECS (R134a) [McLinden-IJR-2000] |
| R1132a | ECS (R134a) [Huber-NISTIR-8209] | ECS (R134a) [Huber-NISTIR-8209] |
| R116 | ECS (R134a) [Huber-IECR-2003] | ECS (R134a) [Huber-IECR-2003] |
| R12 | ECS (R134a) [Klein-IJR-1997] | ECS (R134a) [McLinden-IJR-2000] |
| R123 | powers_of_T / - / modified_Batschinski_Hildebrand [Tanaka-IJT-1996] | ratio_of_polynomials / polynomial / hard:R123 [Laesecke-IJR-1996] |
| R1233zd(E) | rhosr-CS [Bell-PURDUE-2016-ETA] | expression / expression / simplified_Olchowy_Sengers [Perkins-JCED-2017-R1233zdE] |
| R1234yf | expression / expression / expression [Huber-IJR-2016-R1234] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Perkins-JCED-2011] |
| R1234ze(E) | expression / expression / expression [Huber-IJR-2016-R1234] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Perkins-JCED-2011] |
| R124 | rhosr-CS [Bell-PURDUE-2016-ETA] | ECS (Propane) [Huber-IECR-2003] |
| R125 | kinetic_theory / Rainwater-Friend / modified_Batschinski_Hildebrand [Huber-IECR-2006] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Perkins-JCED-2006] |
| R13 | ECS (Propane) [Huber-IECR-2003] | ECS (Propane) [Huber-IECR-2003] |
| R134a | collision_integral / Rainwater-Friend / modified_Batschinski_Hildebrand [Huber-IECR-2003] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [McLinden-IJR-2000] |
| R14 | ECS (Nitrogen) [Huber-IECR-2003] | ECS (Nitrogen) [Huber-IECR-2003] |
| R141b | ECS (Propane) [Huber-IECR-2003] | ECS (Propane) [Huber-IECR-2003] |
| R142b | ECS (Propane) [Huber-IECR-2003] | ECS (Propane) [Huber-IECR-2003] |
| R143a | ECS (R134a) [Klein-IJR-1997] | ECS (R134a) [McLinden-IJR-2000] |
| R152A | rhosr-CS [Bell-PURDUE-2016-ETA] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Krauss-IJT-1996] |
| R161 | expression / expression / expression [Tsolakidou-JPCRD-2017-R161] | expression / expression / simplified_Olchowy_Sengers [Tsolakidou-JPCRD-2017-R161] |
| R218 | ECS (Propane) [Huber-IECR-2003] | ECS (Propane) [Huber-IECR-2003] |
| R22 | rhosr-CS [Bell-PURDUE-2016-ETA] | ECS (R134a) [McLinden-IJR-2000] |
| R227EA | ECS (Propane) [Huber-IECR-2003] | ECS (Propane) [Huber-IECR-2003] |
| R23 | hardcoded R23 [Shan-ASHRAE-2000] | hardcoded R23 [Shan-ASHRAE-2000] |
| R236EA | ECS (R134a) [Huber-IECR-2003] | ECS (R134a) [Huber-IECR-2003] |
| R236FA | ECS (R134a) [Huber-IECR-2003] | ECS (R134a) [Huber-IECR-2003] |
| R245fa | expression / expression / expression [Perkins-JCED-2016-R245fa] | expression / expression / simplified_Olchowy_Sengers [Perkins-JCED-2016-R245fa] |
| R32 | expression / expression / expression [Velliadou-IJT-2022-R32] | ECS (Propane) [Huber-IECR-2003] |
| R404A | powers_of_T / - / modified_Batschinski_Hildebrand [Geller-PURDUE-2000] | ratio_of_polynomials / polynomial / hard:None [Geller-IJT-2001] |
| R407C | powers_of_T / - / modified_Batschinski_Hildebrand [Geller-PURDUE-2000] | ratio_of_polynomials / polynomial / hard:None [Geller-IJT-2001] |
| R410A | powers_of_T / - / modified_Batschinski_Hildebrand [Geller-PURDUE-2000] | ratio_of_polynomials / polynomial / hard:None [Geller-IJT-2001] |
| R507A | powers_of_T / - / modified_Batschinski_Hildebrand [Geller-PURDUE-2000] | ratio_of_polynomials / polynomial / hard:None [Geller-IJT-2001] |
| RC318 | ECS (Propane) [Huber-IECR-2003] | ECS (Propane) [Huber-IECR-2003] |
| SulfurHexafluoride | powers_of_T / - / friction_theory [QuinonesCisneros-JPCRD-2012] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Assael-JPCRD-2012-SF6] |
| Tetrahydrofuran | expression / expression / expression [Sotiriadou-IJT-2024-THF] | expression / expression / simplified_Olchowy_Sengers [Sotiriadou-IJT-2024-THF] |
| Toluene | collision_integral / Rainwater-Friend / hard:Toluene [Avgeri-JPCRD-2015-Toluene] | ratio_of_polynomials / polynomial / simplified_Olchowy_Sengers [Assael-JPCRD-2012-Toluene] |
| Water | hardcoded Water [Huber-JPCRD-2009] | hardcoded Water [Huber-JPCRD-2012] |
| Xenon | expression / expression / expression [Velliadou-IJT-2021-xenon,Velliadou-IJT-2021-xenon-CORR] | expression / expression / simplified_Olchowy_Sengers [Velliadou-IJT-2021-xenon-conductivity] |
