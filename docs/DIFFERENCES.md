# Differences from CoolProp 8.1.0

CoolPropSharp gives the same results as CoolProp 8.1.0, except where the original is proven to be wrong. This file lists
every deliberate deviation with its proof.

* [In one page: are the results for my fluid different?](#in-one-page-are-the-results-for-my-fluid-different)
* [How to read this file](#how-to-read-this-file): references, tests, and what was not compared
* [1. Wrong numbers](#1-wrong-numbers) of the original, corrected here
* [2. States that the original does not find](#2-states-that-the-original-does-not-find), but CoolPropSharp does
* [3. Decisions without influence on correct results](#3-decisions-without-influence-on-correct-results): which of several
  solutions is returned, what is refused, what was left out
* [4. Errors of the original that are kept](#4-errors-of-the-original-that-are-kept)
* [5. Suspected, not changed](#5-suspected-not-changed): probably wrong, but not proven
* [6. Additions](#6-additions): fluids, mixtures and properties that the original does not have

Sections 1 and 2 are roughly in the order of the references. The table below has links to the parts about one kind of fluid.

## In one page: are the results for my fluid different?

For ordinary questions, no: density, enthalpy, entropy, heat capacity or boiling point of a stable state, from temperature,
pressure and one other property, agree within the accuracy with which the original solves its equations. The exceptions that can
matter in ordinary work are printed in **bold**. Everything else needs an unusual state: next to the critical point, below the
triple point, outside of the range of the equation, or with an imposed phase.

| Your fluid | Where the numbers differ | Errors that both have |
|---|---|---|
| Pure fluid, `Water` | **R245fa: enthalpy, entropy, cp, cv and speed of sound** ([01-B-8](#01-b-8-ideal-gas-of-r245fa)). **cp and similar properties of a mixture of liquid and vapour are refused** ([05-B10](#05-b10-properties-of-a-uniform-fluid-for-a-mixture-of-liquid-and-vapour)). **Slopes along the saturation curve between liquid and vapour** ([05-B2](#05-b2-derivatives-along-the-saturation-curve-between-liquid-and-vapour)). **Temperature from pressure and density of a cold liquid** ([03-17.2](#03-172-cold-compressed-liquids-taken-for-saturated)). The third virial coefficient of the original has only three to six correct digits ([02-7.3](#02-73-third-virial-coefficient)). Chemical potential, for example of R134a ([02-B2](#02-b2-chemical-potential-of-a-pure-fluid)). **Viscosity of n-pentane**, in the saturated liquid 12 % higher at 248 K, 19 % at 300 K and 72 % at 450 K ([04-16.2](#04-162-viscosity-of-n-pentane)). **Conductivity of R22 and R124**, about 10 % lower in the vapour ([04-16.4](#04-164-thermal-conductivity-of-r22-and-r124)). Viscosity of helium from 100 to 110 K, by up to 2 % ([04-16.7](#04-167-viscosity-of-helium-between-100-and-110-k)). Conductivity of helium near its critical point ([04-16.1](#04-161-thermal-conductivity-of-helium-near-the-critical-point)), and of toluene, ethylbenzene, the xylenes and ethanol, by less than 1 % ([04-16.10](#04-1610-critical-enhancement-of-toluene-ethylbenzene-the-xylenes-and-ethanol)), and of ethane, by about 1 % ([04-16.11](#04-1611-critical-enhancement-of-ethane)). Searches that end at a wrong state ([03-20](#03-20-a-state-without-the-properties-that-were-asked-for)) | [Pure fluids and blends](#pure-fluids-and-blends-1), and the [suspected](#5-suspected-not-changed) ones |
| Blend with one equation: Air, R404A, R407C, R410A, R507A, SES36 | As for pure fluids. **Boiling states from temperature and density, or from entropy** ([03-17.7](#03-177-two-different-saturation-curves-for-one-blend), [03-17.1](#03-171-enthalpy-and-entropy-of-a-boiling-blend)). Density with quality is found ([03-17.3](#03-173-density-and-quality-of-blends-also-in-the-splined-density)) | [Slopes along the bubble and dew curve](#pure-fluids-and-blends-1) |
| Mixture, `Methane[0.9]&Ethane[0.1]`, `R454C.mix` | **h, s, u, cp, cv and speed of sound if a component is R134a, helium, isobutane, methanol, water or another one whose reducing constants are not the critical ones** ([08-5](#08-5-ideal-part-of-a-mixture)), at most by about 0.03 R T in h. **Boiling and dew pressure, density and all other properties of R1234yf with R1234ze(E), also in R448A, R448B, R459A, R459B, R475A, R488A and R495A** ([08-4.1](#08-41-r1234yf-with-r1234zee)). **Chemical potential** ([08-14.1](#08-141-chemical-potential-of-a-component)). **Number, composition and names of the phases**, where the original overlooks one, exchanges the names or stops too early ([M1](#m1-a-more-stable-phase-is-overlooked), [M6](#m6-the-names-of-liquid-and-vapour), [M7](#m7-two-phases-that-are-not-in-equilibrium), and the others up to M13). Viscosity and conductivity with n-pentane, R22, R124, ethane and the others of 04-16 change like those of the [pure fluid](#04-162-viscosity-of-n-pentane) | [Mixtures](#mixtures-1): the viscosity is a rough estimate, unless a better method is chosen |
| `GERG2004::`, `GERG2008::` | Phase equilibria as for other mixtures. States with two phases are found from more inputs ([M5](#m5-searches-with-two-phases-for-gerg), [M8](#m8-existing-states-of-two-phases)) | None known |
| Cubic, `SRK::`, `PR::`, `VTPR::` | **`Propane-SRK` boils as its cubic equation says** ([09-2.10](#09-210-saturation-of-a-fluid-with--srk-or--pengrobinson-in-its-name)). Name of the phase of a mixture ([10-7.5](#10-75-names-of-the-phases-of-a-cubic-mixture)). Mixtures as above. **VTPR: enthalpy and entropy are refused without data for the ideal gas** ([09-2.11b](#09-211b-ideal-gas-of-vtpr)) | [Cubic equations](#cubic-equations-1) |
| `PCSAFT::` | Density and pressure of one phase are the same. **Water at ambient conditions is a liquid** ([09-B2](#09-b2-water-at-ambient-conditions-is-called-a-gas)). **Enthalpy, entropy and fugacity of water and of mixtures of polar or bonding substances** ([09-B4](#09-b4-enthalpy-and-entropy-of-a-mixture-of-polar-substances) to [09-B7](#09-b7-fugacity-coefficients-in-a-mixture-of-polar-substances)). **Phases of mixtures** ([09-P1](#09-p1-wrong-or-missed-phases-from-temperature-and-pressure) to [09-P3](#09-p3-residual-properties-and-z-of-two-phases)). **kg/m3 of n-butane and three others** ([09-P4](#09-p4-mistyped-molar-masses)). **Everything about ethyl propanoate** ([09-P10](#09-p10-ethyl-propanoate-with-the-parameters-of-another-substance)) | 1,3-Propylene oxide and ethyl methacrylate are probably wrong, see [Suspected](#5-suspected-not-changed) |
| Liquid or brine, `INCOMP::` | **Entropy of ten liquids has another zero point; differences are nearly the same** ([07-A10.6](#07-a106-zero-point-of-the-entropy)). Two derivatives at constant enthalpy or entropy ([07-A10.4](#07-a104-derivatives-at-constant-enthalpy-or-entropy)). **Vapour pressure of `T72` and `HC40`** ([07-A10.8](#07-a108-vapour-pressure-of-therminol-72), [07-A10.9](#07-a109-vapour-pressure-of-dynalene-hc-40)) | [Incompressible liquids](#incompressible-liquids-1) |
| `IF97::Water` | Enthalpy with entropy beside the saturation line ([07-B7a](#07-b7a-single-phases-beside-saturation-from-enthalpy-and-entropy)), the ends of the range ([07-B6](#07-b6-temperatures-out-of-range-from-pressure-with-enthalpy-or-entropy)), wet steam above 21.9 MPa ([07-B10.1](#07-b101-entropy-and-enthalpy-of-a-mixture-above-219-mpa)) | [Water with IAPWS-IF97](#water-with-iapws-if97-1) |
| `BOLLENGIER::Water` | None | None known |
| Humid air, `HAPropsSI` | Dew point of dry air ([06-BUG-4](#06-bug-4-dew-point-of-dry-air)). Cold or strongly supersaturated air of high pressure ([06-BUG-10](#06-bug-10-volumes-that-are-not-those-of-a-gas)). Temperature from viscosity and similar properties ([06-10.4](#06-104-temperatures-that-do-not-have-the-property-they-were-calculated-from)) | [Humid air](#humid-air-1): entropy, and the viscosity of hot moist air |
| Tables, `BICUBIC&`, `TTSE&`, `SVDSBTL&` | **States beside the saturation curve and next to the critical point, and searches from density, entropy or internal energy** ([09-B1](#09-b1-grids-cells-with-points-of-a-liquid-and-of-a-gas), [09-T1](#09-t1-grids-the-search-from-pressure-with-density-entropy-or-internal-energy), [05-S-1](#05-s-1-surfaces-the-regions-do-not-end-at-the-saturation-curve)). Tables are approximations in both libraries, with different errors | [Tables](#tables-1) |

Some values are refused where the original returns a number. In these cases the number is proven to be wrong, or no such state
exists. The message says what is missing.

These fluids, mixtures and properties are only in CoolPropSharp, so there is nothing to compare: see [Additions](#6-additions).
Some of them are used without any setting, for example the viscosity of fluids for which the original has none.

## How to read this file

* A **reference** such as 03-17.2 means section 17.2 of `docs/behaviour/03-pure-flash.md`. The same reference is used in
  the code, in the names of the tests and in the comparison tool. There, `tools/ReferenceComparison/Judging` has one list
  each for outputs, imposed phases, blends, saturation, searches, humid air, incompressible liquids, IAPWS-IF97 and
  properties from grids (`OutputDefects.cs` and so on), and one judge each for mixtures, their phase equilibria, cubic
  equations, PC-SAFT, grids and surfaces (`MixtureJudge.cs` and so on). A small letter, as in 03-17.7d, tells several errors of one section apart.
* Section 6 is no deviation: it lists what the original does not have.
* M1 to M10, M13 and M15 stand for errors in the phase equilibria of mixtures. `docs/behaviour/08-mixtures-gerg.md` describes
  the methods that have them, but not the errors. M11, M12 and M14 are no errors, but other choices, see section 3. M16 is in
  section 5.
* "The original" is the official DLL of version 8.1.0. All values attributed to it were calculated with that DLL.
* Unless another test is named, the test is in one of the files `Corrected...DefectTests.cs` in
  `tests/CoolPropSharp.Tests/PureFluids`, and its name starts with `Defect_` and the reference.

Other tests are in the folders of `tests/CoolPropSharp.Tests`:

| References | Subject | Tests |
|---|---|---|
| 04-... | Transport properties | `Transport/CorrectedTransportDefectTests.cs` |
| 06-... | Humid air | `HumidAir/CorrectedHumidAirDefectTests.cs`, `HumidAir/SeveralSolutionsTests.cs` and `HumidAir/DocumentedStateTests.cs` |
| 07-A... | Incompressible liquids | `Incompressible/CorrectedIncompressibleDefectTests.cs` and `Incompressible/CorrectedVapourPressureDefectTests.cs` |
| 07-B... | Water with IAPWS-IF97 | `Water97/CorrectedWaterDefectTests.cs`, and `Water97/RecordedWaterTests.cs` for the critical pressure |
| L1 to L4 | Functions of the low-level interface | `Mixtures/ExcessPropertiesTests.cs`, `IdealCurves/IdealCurveTests.cs`, `Api/EquationReplacementTests.cs` |
| 08-..., 10-7.7 | Equations for mixtures, GERG | `Mixtures/CorrectedMixtureDefectTests.cs` |
| M1 to M10, M13, M15 | Phase equilibria of mixtures | `Mixtures/Equilibrium/CorrectedEquilibriumDefectTests.cs` |
| 09-2..., 09-S2, 10-7.4, 10-7.5 | Cubic equations | `Cubics/CorrectedCubicDefectTests.cs` |
| 09-B2 to 09-B8, 09-P..., 10-7.8 | PC-SAFT | `PcSaft/CorrectedPcSaftDefectTests.cs` |
| 09-B1, 09-B9, 09-S1, 09-T... | Tables BICUBIC and TTSE | `Tables/Grids/CorrectedTableDefectTests.cs` |
| 05-S-... | Tables SVDSBTL | `Tables/Surfaces/CorrectedSurfaceDefectTests.cs` |

06-BUG-2 means BUG-2 in section 14 of `docs/behaviour/06-humid-air.md`. A few errors were found later and are not
described in `docs/behaviour`: those under 06-10.3 and 06-10.4, which concern the searches of sections 10.3 and 10.4, and
04-16.10, 04-16.11, 07-A10.6, M1 to M15, 09-2.9e to 09-2.9g, 09-2.10 for the saturation curve, 09-P1 to 09-P11 (there is no 09-P6), and those of
tables except 09-B1 and 09-B9, which are 09-S1, 09-T1 to 09-T13 and 05-S-1 to 05-S-9. The last ones are the errors of surfaces: document 05 has no section S,
and surfaces are described in section 5 of document 09. No error
was found in the model of Bollengier, Brown and Shaw for water at high pressure.

Some errors are wrong numbers in the data files of the original: 01-B-8, 04-16.2, 04-16.4, 04-16.10, 04-16.11, 07-A10.8, 07-A10.9,
08-4.1, 09-P10 and 09-P11. Only 04-16.2 and 04-16.4 are described in `docs/behaviour`. All of them were corrected in the files
themselves, and `data/NOTICE.md` names the files.
The comparison tool puts the numbers of the original back before it compares. Its list of them, with our number beside each, is
`tools/ReferenceComparison/Libraries/CorrectedNumber.cs`.

Errors of pure fluids that are described only once also occur in the other models: 02-7.4, 03-12.1, 03-12.4, 03-14.1,
03-17.2, 03-17.5, 03-17.8, 03-20, 05-B1, 05-B5 and 05-B10 with cubic equations, and 03-12.1 and 03-14.1 with PC-SAFT. For
example, PC-SAFT returns a gas with 2.17 mol/m3 for argon that is imposed as a liquid at 138.4761 K and 2502.288 Pa.

The comparison tool does not cover phase envelopes, critical points, VTPR and the fugacities of mixtures. They were compared
with separate programs. Grids for helium are not compared either, because they are useless: they reach to 3000 K, and at the
usual size there are 15 K between two temperatures.

## 1. Wrong numbers

### 01-B-1 Melting pressure of water in the region of ice VI

The data file has 623.4 MPa for the triple point of ice V, ice VI and liquid. IAPWS R14-08(2011) gives 632.4 MPa: two
digits are swapped. The published check value at 320 K is 1356.76 MPa. The original gives 1337.45 MPa, the corrected
number 1356.757 MPa. Tests: `Saturation/MeltingLineTests.cs`.

### 01-B-2 Unknown ozone depletion potential

Eleven fluids, for example R1233zd(E), have the marker 99999999 for an unknown value. The original returns it as a
number. The potential is relative to R11, which has 1 by definition, so this value is impossible. CoolPropSharp says
that the value is not available.

### 01-B-8 Ideal gas of R245fa

The default equation is that of R. Akasaka, Y. Zhou and E. W. Lemmon, J. Phys. Chem. Ref. Data 44 (2015) 013104. In the original,
its part for the ideal gas has other numbers than table 5 of that publication:

| Number | Original | Publication |
|---|---|---|
| Three temperatures in K, divided by 427.01 K in the file | 221.92, 1009.65, 2449.14 | 222, 1010, 2450 |
| `a1` | -13.4283638514 | -13.38560883 |
| `a2` | 9.87236538 | 9.845374371 |

Proof: with the published numbers, CoolPropSharp meets the check values in table 7 of the publication. At 250 K and 11000 mol/m3:

| Property | Original | CoolPropSharp | Table 7 |
|---|---|---|---|
| cv in J/(mol K) | 114.5589 | 114.5357 | 114.536 |
| cp in J/(mol K) | 162.0827 | 162.0595 | 162.060 |
| Speed of sound in m/s | 908.5629 | 908.5899 | 908.590 |
| Enthalpy in J/mol | 23467.14 | 23368.28 | 23368.3 |
| Entropy in J/(mol K) | 118.6343 | 118.2544 | 118.254 |

The publication sets 200 kJ/kg and 1 kJ/(kg K) for the boiling liquid at 273.15 K. The original returns 200741.67 J/kg and
1002.8503 J/(kg K) there, and CoolPropSharp 200000 and 1000.

Effect: cv and cp of the liquid and of the vapour change by about 0.02 %, and the speed of sound by less. Enthalpies are 740 to
770 J/kg lower than those of the original between 250 and 400 K, and entropies 2.8 to 2.9 J/(kg K). So do not mix them. With the
reference states IIR, ASHRAE and NBP both libraries have the same zero points. Density, vapour pressure and heat of evaporation do
not change. Enthalpy and entropy of mixtures with R245fa shift as well. The older equation of 2006 in the same file is not
changed.

Tests: `PureFluids/CorrectedR245faDefectTests.cs`.

### 02-7.3 Third virial coefficient

The original evaluates the equation at a reduced density of 1e-12 and divides by its square, which leaves three to six
correct digits. CoolPropSharp uses the exact limit. Proof: the coefficient is the slope of (Z - 1) / rho at zero
density, and that finite difference agrees with our value. Water at 600 K: original -2.171328e-9, here -2.171288e-9
m6/mol2.

The same happens with mixtures, also with GERG. GERG-2004, ethane and water, 0.160742/0.839258, at 700 K: original
7.143397e-10, here 7.142674e-10 m6/mol2. The difference quotient of the original's own first derivative confirms our value.

### 02-7.4 Compressibility factor of a cold liquid

Z = p / (rho R T) by definition. The original adds up terms that nearly cancel in a cold liquid. Propane at 100 K and
1 Pa: original 7.384943e-8, definition 7.384938e-8.

### 02-7.5 Derivatives of second order in a very dilute gas

For the same reason as in 02-7.3, the original loses digits in proportion to 1 / density. At constant temperature
(d2h/drho2) of a gas approaches a constant. Propane at 400 K, in 1e-4 J m6/mol3:

| Density in mol/m3 | Original | CoolPropSharp |
|---|---|---|
| 1e-2 | 2.00068811939 | 2.00068811944 |
| 1e-4 | 2.0006918086 | 2.0006918111 |
| 1e-6 | 2.0006919430 | 2.0006918480 |
| 1e-8 | 2.0006151797 | 2.0006918484 |

### 02-B2 Chemical potential of a pure fluid

It is the Gibbs energy per mole by definition. The original scales the density with the critical instead of the reducing
constants. Where the two differ, as in R134a or helium, the result is wrong. R134a at 372.827 K and 3685.12 mol/m3:
original -19710.36 J/mol, its own Gibbs energy -19690.44 J/mol.

### 02-B8 Derivative of the splined density with respect to pressure

The original does not return the derivative of its own splined density. R134a at 5e5 Pa, end quality 0.1:

| Quality | Original | Finite difference of the original's density | CoolPropSharp |
|---|---|---|---|
| 0.02 | 0.04241853 | 0.04200580 | 0.04200580 |
| 0.05 | 0.06900644 | 0.06744272 | 0.06744272 |
| 0.08 | 0.04980955 | 0.04822073 | 0.04822073 |

### 02-B10 Splined density with another end quality

The original keeps the first answer of a state. R134a at 5e5 Pa and quality 0.05: end quality 0.1 gives 7244.384 mol/m3,
and asking the same state for 0.3 gives 7244.384 again. A new state gives 11166.032. Here every question is answered by
itself.

### 03-12.1 An imposed phase that does not exist

Between gas and liquid lies a region in which compression lowers the pressure. No fluid is stable there, so this region
tells the two apart. CoolPropSharp accepts an imposed gas if compressing a thin gas leads to it without passing this
region, and an imposed liquid if expanding a dense liquid does. That includes supercooled gases and superheated
liquids. Otherwise it refuses, but the original returns the other phase:

* **Two-phase.** Temperature and pressure do not tell how much of the fluid is liquid. For water at 700 K and 3e7 Pa,
  imposed as two-phase, the original returns 10226.7 mol/m3 and the phase "twophase", although this is above the
  critical temperature.
* **Gas.** For R142b at 394.957 K and 3.5602e6 Pa, imposed as a gas, the original returns 7692 mol/m3. That is the
  density of the liquid; the critical density is 4438 mol/m3. The same happens with h, s or u: 1-butene at 377.3612 K and
  46.15926 J/(mol K) gives 8583.03 mol/m3, denser than its saturated liquid. SRK, n-dodecane at 601.0973 K and
  141.96468 J/(mol K) even gives 3.7e-189 mol/m3. For this density the original calculates 3816 J/(mol K) itself. Ethane at
  251.811827 K has 58.5348737 J/(mol K) twice: as a gas with 1795.80 mol/m3 at 2.0529 MPa, and with 3834.70 mol/m3 at 61.36 MPa.
  Between them, at 2200 and 2600 mol/m3, the pressure falls from 1.99978 to 1.87043 MPa, so the second state is no gas. The
  original returns it for a gas from 58 to 58.6 J/(mol K), and the first one from 58.8 on.
* **Liquid.** For o-xylene at 601.931155 K and 2.01035e6 Pa, imposed as a liquid, the original returns 2575 mol/m3. That
  is less than the critical density of 2684 mol/m3. A superheated liquid of this temperature cannot have less than
  2.0204e6 Pa, the lowest pressure of its equation of state between 4100 and 4250 mol/m3. For nitrogen at 116.99568 K and
  386017.84 Pa, imposed as a supercritical liquid, it returns 17052.32 mol/m3. By its own equation the heat capacity cv is
  -117.8 J/(mol K) there, so no fluid is stable, and no denser liquid has this pressure. As "liquid" it refuses the state.

A supercritical phase that is imposed below the critical temperature leads to the gas or liquid that exists there.

### 03-12.2 Pressure and density without a temperature

The original returns temperatures far below the range of the equation, in three cases:

* **There is a solution within the range.** R11 at 3466191.036 Pa and 1728.6233 kg/m3 is at 184.07 K. The original
  returns 141.47 K. For fluorine at 34073.657 Pa and 1700.7736 kg/m3 it returns 38.14 K instead of 54.39 K.
* **There is none.** Propylene glycol at 2.655e-8 Pa and 6.788e-8 mol/m3 gives 1.85 K, although the equation begins at
  213 K. CoolPropSharp refuses below half of the lowest temperature.
* **The fluid is not stable.** The density lies between those of the saturated vapour and liquid. CoolPropSharp refuses.

Below the pressure of the triple point there is only a thin gas or a very cold liquid. For a density in between, the original
returns a temperature at which the fluid would boil: 547.57 K for water at 100 Pa and 5000 mol/m3, or 444.32 K for benzene at
91.4232 Pa and 4513.237 mol/m3. CoolPropSharp refuses such a density. A gas must have more than half of the pressure of an ideal
gas, and a liquid colder than the triple point may be at most 1 % thinner than the liquid at the triple point.

### 03-12.3 Pressure and enthalpy close to the critical point

For R152A at 4596473.186 Pa and 492684.48 J/kg, the original returns 387.030 K and 6677.0 mol/m3. For this state it
gives an enthalpy of 461561.85 J/kg itself. The right state is at 387.482 K and 4827.1 mol/m3.

For SES36 at 2856813.2255 Pa and 456381.948 J/kg it returns 2781.595 mol/m3 at 450.693886 K, where it calculates
457064.33 J/kg. The right state has 2823.823 mol/m3.

### 03-12.4 Imposed phase together with pressure and h, s or u

At constant pressure, enthalpy, entropy and internal energy rise with temperature. So the two inputs lead to one state,
and an imposed phase adds nothing. Above the critical pressure the original refuses the state or returns a wrong one if
the phase is imposed as liquid, gas or two-phase. 1-Butene at 4406296.104 Pa and 15258.663 J/mol is at 377.3612 K and
8583.028 mol/m3. The original finds it without an imposed phase and refuses it as "liquid". CoolPropSharp ignores the
imposed phase here. Both libraries ignore it for density with h, s or u, for h with s, and for pressure with density.

### 03-12.5 Unstable density from temperature and pressure

A stable fluid has a positive (dp/drho). The original finds densities where it is negative by its own equation:

| Inputs | Original in mol/m3 | (dp/drho) there | CoolPropSharp |
|---|---|---|---|
| R134a, 152.865 K, 1e6 Pa | 13713.22 | -368262 | 16040.53 |
| Krypton, 104.193 K, 1e5 Pa | 24142.61 | negative | 30220.08 |
| Sulfur hexafluoride, 308.69947 K, 34236.3558 J/mol | 6793.42 | -6233 | 10184.24 |
| SES36, 450.40079 K, 84208.248 J/mol | 2847.25 | -4.9 | 7414.08 |
| R41, 281.76111 K, 9105.8696 J/mol, "liquid" | 14128.52 | negative, at -1.65 MPa | 25546.77 |

The enthalpy of a liquid falls when it is compressed, and rises again at a higher pressure. So the last three have a stable
state, which CoolPropSharp returns. That of R41 is at 115.3 MPa, above the validated 70 MPa. The entropy only falls. If it belongs to an unstable fluid, CoolPropSharp refuses.

With an imposed supercritical phase it also returns densities between those of the saturated phases: 6260.46 mol/m3 for
R134a at 242.5757 K and 5807872.93 Pa. Without an imposed phase it returns 13762.40 itself.

### 03-14.1 Quality of a single phase

It is -1 by convention. After some inputs the original returns 1000, -1000 or 10000. Steam of 24.225 mol/m3 and
138 J/(mol K): original 10000, but -1 for the same state from other inputs. CoolPropSharp always returns -1, and `null`
in the object-oriented interface.

### 03-15.4 Enthalpy and entropy that no state has

For nitrogen with h = 7113.868313715388 J/mol and s = 1.6771441124182047 J/(mol K), the original returns 75.340 K and
87016 mol/m3. With this temperature and density its own equation gives an enthalpy of 309891 J/mol. CoolPropSharp
refuses the input.

### 03-17.1 Enthalpy and entropy of a boiling blend

R404A at the bubble pressure of 280 K and quality 0.3 has h = 25136.70 J/mol and s = 117.6454 J/(mol K). From these two
the original returns 307.11 K and -1.823 MPa. A stable fluid has no negative pressure. The same happens for R407C, R507A
and SES36. CoolPropSharp returns the boiling state.

With density and enthalpy, entropy or internal energy the original can return a stretched pure liquid next to the triple point.
Ethanol with 19729.112822388182 mol/m3 and -19891.82690409618 J/mol gives 158.911 K and -438464 Pa. CoolPropSharp refuses a
liquid whose pressure is lower than that at which it boils.

### 03-17.2 Cold compressed liquids taken for saturated

From pressure and density of a cold liquid the original returns the wrong temperature, because it compares the vapour
quality with an absolute limit of 1e-9. Example: n-Dodecane at 274.789 K and 2.507 Pa gives 276.654 K. The test puts in
the density of a known state and expects its temperature.

Cold water has a greatest density at each pressure. For a larger one there is no solution, but the original may return a
temperature all the same: 1000 Pa and 999.95 kg/m3 give 280.120 K, where this density belongs to 192599 Pa. CoolPropSharp
refuses such a density.

### 03-17.3 Density and quality of blends, also in the splined density

From temperature and quality the original calculates only one of the two phases of a blend, so all properties that need
both fail. The splined density needs them, too, and fails for every blend. CoolPropSharp calculates both phases.

### 03-17.5 Saturation below the triple point and at extremely low pressures

Below the triple point the original extrapolates its tables without a warning. A little below it, the result is a
plausible supercooled liquid: water at 270 K has 484.69 Pa, nitrogen at 62 K 10086.9 Pa, carbon dioxide at 214 K
462025 Pa and ammonia at 194 K 5366 Pa. CoolPropSharp returns the same. Further away the result is nonsense: propane at
68 K gets -1.53e-6 Pa, but a vapour pressure cannot be negative.

The proof for each state is the Gibbs energy g, which must be equal in liquid and vapour. CoolPropSharp refuses a state
below the lowest temperature if the difference of g / (R T) is larger than 1e-4. This difference is also the relative
error of the vapour pressure.

From temperature and density, the original takes a very thin gas below the triple point for boiling and returns such a
negative pressure. The gas is ideal. MD3M at 174.835 K and 1.6968e-4 mol/m3, without checking the limits: original
-2.56e-10 Pa, here 0.24665 Pa, which is rho R T.

Three more errors come from the tables at extremely low pressures:

* **Gas taken for boiling.** Methyl oleate at 256.215 K has a vapour pressure of 8.02e-7 Pa, so it is a gas at
  4.762e-7 Pa. From this pressure and the density of the gas the original returns a boiling fluid of 253.507 K.
* **Temperature that does not fit.** The table for propylene glycol falls between 213 and 217 K. For 2.675e-8 Pa the
  original returns 216.539 K, where its own table has 2.652e-8 Pa. CoolPropSharp returns 218.650 K, which fits.
* **Two pressures.** A gas as thin as saturated propylene glycol at 221.68 K is ideal. Its density in the table gives
  3.95e-9 Pa, but the table for the pressure says 2.99e-8 Pa. From the density and h, s or u of exactly this state,
  rounding decides which of the two is returned, in both libraries.

### 03-17.6 States without a meaning

Some searches of the original end where its equation of state has no meaning: at a negative heat capacity cv, or at more
than ten times the highest pressure of the equation. Helium with 96894.376 mol/m3 and 24.562641 J/(mol K) is at 163.83 K.
The original returns 2.354 K, where cv is -229.9 J/(mol K). A stable fluid has a positive one.

The same happens with enthalpy and entropy far above the highest pressure. Fluorine with 10360.1817 J/mol and
0.1171978 J/(mol K) leads the original to 144.414 K and 42339.9 mol/m3, where cv is -9.76 J/(mol K). CoolPropSharp refuses.

A cold liquid may have the same enthalpy or entropy at two densities. The original sometimes returns the thinner one,
whose pressure is negative: R410A at 275.742525 K and 14827.80583 J/mol, imposed as liquid, gives 15614.37 mol/m3 and
-3.19 MPa. CoolPropSharp returns the stable liquid of 16339.74 mol/m3 and 6.11 MPa.

Some isotherms reach an internal energy twice, and the second time above the highest pressure of the equation. Air at
132.530586 K and u = 4020.764101 J/mol has 13146.419 mol/m3 and 3.8066 MPa. The original returns 50616.5 mol/m3 and
2085 MPa. The equation is valid up to 2000 MPa.

This also happens with ordinary cold water. At 277.327 K, liquid water of 75.96 MPa has u = 298.82398 J/mol. The original
returns 8169 MPa for this temperature and energy, although water would freeze long before. It fails in this way for all
pressures from about 50 MPa on, because the energy of cold water falls slowly at first and the search jumps too far. At
274 K the search goes the wrong way: water of 100 MPa has u = 54.770598 J/mol, and the original returns -23.9 MPa.

At about four times the critical density the equations of R21, R22 and fluorine also have a negative heat capacity, at 15
to 85 times their highest pressure. States there have enthalpies and entropies that no stable fluid has: R21 with
157963.4095 J/mol and 62.983226 J/(mol K). The original returns such a state, CoolPropSharp refuses the pair.

### 03-17.7 Two different saturation curves for one blend

From p,Q the original uses fitted bubble and dew curves, but from T,rho and s,Q it uses equal Gibbs energies of liquid
and vapour, which do not describe a blend. CoolPropSharp always uses the fitted curves. The consequences for the
original:

* **a. Boiling blends are taken for a single phase.** Air at 132.53057008 K and 10249.6638 mol/m3 boils at 3766931.1 Pa
  with a quality of 0.78458. The original returns a uniform fluid of 3767996 Pa.
* **b. A single phase is taken for boiling.** SES36 at 408.9606 K and 582.4228 mol/m3 is lighter than the saturated
  vapour, so it is a gas, but the original returns a boiling fluid.
* **c. A state is not found again from its own properties.** Boiling air at 663129 Pa gives 649887 Pa from temperature
  and density. The entropy of the saturated vapour of R404A at 280 K gives 277.40 K.
* **d. Pressures that the curves do not have.** The curves of air, R404A, R407C and SES36 have a maximum of the bubble
  pressure shortly before their end:

  | Blend | End of the curves | Highest bubble pressure |
  |---|---|---|
  | Air | 3785020 Pa at 132.6312 K | 3791945.6 Pa at 132.596 K |
  | R404A | 3734800 Pa at 345.27 K | 3734926.0 Pa at 345.2686 K |
  | R407C | 4631700 Pa at 359.345 K | 4642902.1 Pa at 359.2467 K |
  | SES36 | 2849000 Pa at 450.70 K | 2849089.7 Pa at 450.6990 K |

  Up to the maximum there are boiling liquids, and CoolPropSharp returns them. R407C at 4642313.694 Pa boils at
  359.2865 K with 5702.77 mol/m3 in both libraries. Of the two temperatures with the same pressure it takes the higher
  one like the original, but the lower one for SES36, whose fit ends before the maximum. Above the maximum it refuses,
  and above the end of the curves also for the vapour. There the original returns a liquid that is lighter than the
  vapour, or the temperature of another pressure: R404A at 3734903.119 Pa and quality 0 gives 345.25293 K, where its own
  curve has 3734163.50 Pa. The right temperature is 345.26951 K.
* **e. Mixed answers from enthalpy and entropy.** Temperature and density belong to one state, pressure and quality to
  another. R410A with 26860.379010 J/mol and 110.54862356 J/(mol K) gets 98.276 MPa with a quality of 0.202, although its critical
  pressure is 4.9 MPa, and 0.169 mol/m3, for which the original itself has 484 Pa. It is at 343.66269 K and 4814981.9 Pa with
  a quality of 0.59607, and there the original has both given values.
* **f. A gas close to the dew curve** gets the quality 1 of a saturated vapour. It is -1 for a gas. The same happens to
  SES36 at 450.678413 K and 2275.7 mol/m3, although the original itself calls this fluid a supercritical liquid.
* **g. Slopes from rounding errors.** Shortly before the end of its curves, SES36 has a single density for each pressure,
  so liquid and vapour are the same. The slope of the saturation curve is then 0/0. The original returns 2.178e-5,
  2.681e-5 and 2.453e-5 K/Pa at 2801477, 2801477.9 and 2801478 Pa. CoolPropSharp refuses these derivatives.
* **h. The critical density where the curves do not have it.** The data file of each blend has a highest temperature. Within 1e-6 K of it, a
  temperature with any quality returns the critical density. For R407C and SES36 this temperature is the critical one, and CoolPropSharp
  does the same. For the others this state is wrong. Air at 132.6312 K gets 11830.8 mol/m3 and 3802889.66 Pa, more than its highest bubble
  pressure. Here it has 10392.39 mol/m3 and 3785020 Pa, the end of its curves. For R404A, R410A and R507A the temperature (345.2714161,
  344.4943434 and 343.7658302 K) lies 0.3 to 1.4 mK above the end of the curves, and CoolPropSharp refuses it.

### 03-17.9 Saturation without superancillary functions

With the option `UseSuperancillaries = false` both libraries iterate. The original accepts results that are not in
equilibrium:

* **The trivial solution.** Acetone at 4692365.11 Pa gets 4772.557 mol/m3 for the liquid and for the vapour. That
  "solves" the equations, but two equal phases are no equilibrium. Here: 4756.024 and 4644.881 mol/m3.
* **The wrong phase next to saturation.** MD3M at 377.19490 K has a vapour pressure of 1429.37 Pa. At 1415.08 Pa it is a
  gas, but the original returns the liquid of 2059.97 mol/m3.
* **Different pressures or Gibbs energies** of liquid and vapour, close to the critical point.

### 03-20 A state without the properties that were asked for

A solution must have the two properties that were given. This can be checked with the original itself: calculate them
from the temperature and density that it returned. The following answers of the original fail this check:

| Inputs | Original | CoolPropSharp |
|---|---|---|
| Methyl linolenate, 771.74369 K, 207.3128705 J/(mol K) | 16040.96 mol/m3, 2.2e12 Pa | 748.7465 mol/m3, 1361762.57 Pa |
| Air, 132.5303187 K, 3858.28953 J/mol | 28190.28 mol/m3, 5.6e7 Pa | 16343.86 mol/m3, 4089901.02 Pa |
| R22, 31662.0658 J/kg, 93.7808914 J/(kg K) | 555.07 mol/m3 | 19848.186 mol/m3 |
| MD2M, -465636.0246 J/kg, -1409.36505 J/(kg K) | 11.86 mol/m3 | 3013.250 mol/m3 |
| R22, 34176.05685 J/kg, 0.99405 Pa | 19776.649 mol/m3 | 19777.146 mol/m3 |

Sometimes two states have the same temperature and enthalpy. Both libraries then return the thinner one. But for air
with 4310.317798 J/mol the original jumps: at 132.530586 K it returns 29554.51 mol/m3 and 78 MPa, at 132.531 K
13146.55 mol/m3 and 3.8 MPa. CoolPropSharp returns 13146.42 and 13146.55 mol/m3.

Other states are not found at all: see section 2.

### 04-1.3 Viscosity and conductivity of a liquid with a trace of vapour

If the density of a boiling liquid is given, the quality can be a rounding error above zero instead of zero. The original then
calculates viscosity and conductivity from a density that is not the one of the liquid. Ethanol at 164.4 K and 16475 mol/m3: the
original has a viscosity of 0.0208843 Pa s, but for the saturated liquid of this temperature 0.0829625 Pa s. Propane at 85.6 K and
15000 mol/m3: 0.000875 instead of 0.010711 Pa s. The vapour pressure is so low there that even a quality below 1e-9 can be a large part of
the volume. **CoolPropSharp** uses the saturated phase if the other one is a rounding error in quality and has no volume that
matters. Otherwise both properties are refused, as for every mixture of liquid and vapour. So viscosity, conductivity and Prandtl number of
all states with a quality between 0 and 1e-9 differ from the original, mostly only in the last digits. Tests:
`Transport/CorrectedTransportDefectTests.cs`.

### 04-16.1 Thermal conductivity of helium near the critical point

The correlation needs the isothermal compressibility. Near the critical point it takes it from a scaled equation, in
which the original has two wrong exponents: x = dT dRho^(-1/beta) is coded with +1/beta, and the inner exponent 2 beta
as 2/beta. The compressibility of a stable fluid is positive, and the equation of state of helium gives it, too:

| T in K | Density in kg/m3 | Equation of state, 1/Pa | Original | CoolPropSharp |
|---|---|---|---|---|
| 5.25 | 69.227 | 1.291e-4 | -5.886e-5 | 1.327e-4 |
| 5.30 | 69.227 | 6.262e-5 | -1.020e-6 | 6.515e-5 |
| 5.25 | 72 | 1.228e-4 | 1.152e-2 | 1.144e-4 |
| 5.30 | 60 | 4.619e-5 | 3.556e-4 | 5.441e-5 |

The conductivity in mW/(m K) changes only between 4.2 and 6.2 K at densities within 25 % of the critical one: at 5.25 K
and 72 kg/m3 from 96.68 to 23.43, and at 5.25 K and 69.227 kg/m3 from "not a number" to 23.71.

### 04-16.2 Viscosity of n-pentane

The viscosity follows the friction theory of Quinones-Cisneros and Deiters (2006). The data file has the coefficient `Ai[0]` with the
value -5.08307e-8. Its own note says that this sign is not the one of the paper. **CoolPropSharp** uses +5.08307e-8. We did not read the
paper itself. These are the proofs:

* Measured values of the liquid, in mPa s. The table of Kaye and Laby is quoted from a web page of Anton Paar:

  | Temperature in °C | Kaye and Laby | Original | CoolPropSharp |
  |---|---|---|---|
  | 0 | 0.273 | 0.2313 | 0.2668 |
  | 25 | 0.214 | 0.1797 | 0.2139 |
  | 50 | 0.173 | 0.1401 | 0.1728 |
  | 75 | 0.140 | 0.1092 | 0.1404 |
  | 100 | 0.115 | 0.0845 | 0.1141 |

* The newer model of NISTIR 8209 is independent. Compared with it, the saturated liquid of the original is 17 % too low at 270 K and
  43 % at 450 K. Now it is 5 and 2 %.
* In the free program pychemqt the same coefficient is positive for ethane, propane, n-butane and n-hexane with this theory. It has the
  same numbers as here for n-pentane, but this one with a positive sign.
* Vassiliou et al. (2015) print 71.300 mW/(m K) for the conductivity at 460 K and 377.687 kg/m3, and used 49.465 uPa s for it. The
  original has 74.687 and 27.152, CoolPropSharp 71.516 and 47.935.

The liquid becomes 12 % more viscous at 248 K, 19 % at 300 K and 72 % at 450 K. The conductivity near the critical point falls, because
its enhancement depends on the viscosity.

**The vapour near the critical point becomes worse.** Compared with the newer model, saturated vapour at 400 K was 9 % too low and is now
9 % too high. At 450 K it was 17 % too low and is now 24 % too high. This is a weakness of the theory: with the coefficients in pychemqt
it is also too high for the vapour of propane, by 10 to 16 %, and of n-hexane, by 5 to 11 %, from 0.95 to 0.99 times the critical
temperature. CoolPropSharp uses other equations for these two. We found no other sign whose change repairs liquid and vapour together.

Colder liquid is still too thin: by 14 % at 229 K, 31 % at 200 K and 63 % at 170 K. Below about 180 K the calculated viscosity even falls
when the liquid is cooled, so it is useless there. Use `UseNewerTransportModels` for these states.

### 04-16.4 Thermal conductivity of R22 and R124

The conductivity of a dilute gas is calculated from the size of the molecule and the depth of its potential. McLinden, Klein and Perkins (2000)
print fitted values for R22, 0.4666 nm and 284.72 K, and NISTIR 6650 for both fluids, with 0.5501 nm and 275.80 K for R124. The data file has them
too, but in a second model for the viscosity that is never read. So the original uses estimates from the critical point. **CoolPropSharp** uses the
published values for the conductivity. Saturated vapour in mW/(m K), compared with the NIST Chemistry WebBook:

| Fluid | T in K | NIST | With the estimates | CoolPropSharp |
|---|---|---|---|---|
| R22 | 180 | 4.7193 | 5.1338 | 4.7158 |
| R22 | 225 | 6.6797 | 7.2613 | 6.6753 |
| R22 | 270 | 9.1366 | 9.9636 | 9.1734 |
| R124 | 180 | 5.1166 | 5.6706 | 5.1166 |
| R124 | 230 | 7.6484 | 8.4606 | 7.6483 |
| R124 | 280 | 10.677 | 11.8201 | 10.6731 |

For R22 at 180 K and for R124 the original itself gives no number, because its search fails (04-16.5). The liquid changes by the same
amount, which is 1 to 2 % at 300 K. The viscosity is unchanged, because it comes from another, newer model: see section 4. R32 has the same
problem, but no proof: see section 5.

### 04-16.6 Thermal conductivity of methane very close to the critical point

The scaled equation contains (1 - 6.098 x)^0.71 and replaces it by 0 where the base is negative. The original tests this
with the wrong sign of an exponent, so it raises negative numbers to a power. At 1.02 times the critical density and an
imposed liquid it gives 3.3488 W/(m K) at 190.5495 K, but "not a number" at 190.549 K. CoolPropSharp continues the curve
with 4.7394. Closer to the unstable region, for example at 190.548 K, the equation itself has no value, and both
libraries refuse.

### 04-16.7 Viscosity of helium between 100 and 110 K

NIST Technical Note 1334, section 4.2.2, has one equation for the dilute gas below 100 K and another one above 110 K. Between both it takes
"a linear average". The original uses the second one from 100 K on, so the viscosity falls by 2 % there: at 101325 Pa from 9.7780 to 9.5812
uPa s. A gas that is heated becomes more viscous. **CoolPropSharp** takes the average. Its weights change linearly with the temperature. This is our
reading of the report, and the only linear one without a jump at either end. At 105 K the viscosity is now 9.9875 instead of 9.8911 uPa s.
Below 100 and above 110 K nothing changes. The table of the report has 9.778 at 100 K, 10.79 at 120 K and 11.94 at 140 K, as here.

### 04-16.10 Critical enhancement of toluene, ethylbenzene, the xylenes and ethanol

Near the critical point the conductivity has an additional part, which is proportional to a constant R0. The publications print 1.02 for these
six fluids, but the original uses 1.03. The publications also print conductivities in this region, and the viscosity that they used. With
the same viscosity the results in mW/(m K) are:

| Fluid | T in K | Density in kg/m3 | Printed | With 1.03 | With 1.02 |
|---|---|---|---|---|---|
| o-Xylene | 635 | 270 | 96.4 | 96.752 | 96.410 |
| m-Xylene | 616 | 220 | 82.8 | 83.031 | 82.760 |
| p-Xylene | 620 | 287 | 107.7 | 108.196 | 107.746 |
| Ethylbenzene | 617 | 316 | 140.2 | 141.054 | 140.221 |
| Toluene | 595 | 46.512 | 41.549 | 41.555 | 41.549 |

The sources are Mylona et al. (2014) for the first four and Assael et al. (2012) for toluene. For ethanol, Assael et al. (2013) print the constant
1.02 in section 3.3.1, but no conductivity that is close enough to the critical point to show it. The enhancement becomes 1 % smaller. In the
states above that is up to 0.6 % of the conductivity. Methanol, propane, both butanes and n-octane were published with 1.03, which is right in
the original.

### 04-16.11 Critical enhancement of ethane

Friend, Ingham and Ely (J. Phys. Chem. Ref. Data 20, 1991, 275) print two numbers for the enhancement of ethane: the constant R0 = 1.01, in
the text and in table 10, and twice the critical temperature, 610.66 K, as the end of the enhancement. The original uses 1.03 and, because its
file has no number for the end, 1.5 times the critical temperature. **CoolPropSharp** uses the printed numbers. Table A3 of the same article,
in mW/(m K):

| T in K | p in MPa | Printed | Original | CoolPropSharp |
|---|---|---|---|---|
| 330 | 5 | 34.7 | 34.47 | 34.71 |
| 360 | 10 | 53.4 | 53.04 | 53.36 |
| 370 | 10 | 50.9 | 50.40 | 50.82 |

The table proves the temperature. The constant 1.01 is only proven by the print. Close to the critical point, at 306 K and 6870 mol/m3, the
conductivity falls by 1.3 %.

### 05-B2 Derivatives along the saturation curve between liquid and vapour

Liquid and vapour in equilibrium have the same Gibbs energy, so its derivative along the curve cannot depend on the
quality. Water at 300 K, dg/dT: -392.88 J/(kg K) for quality 0 and 1, but the original returns -4129.58 for 0.5. For
dh/dT at quality 0.5 it returns 1909.15, while a finite difference of its own enthalpies gives 2994.99.

### 05-B3 (also 02-B7) Removing a reference state

The original documents "RESET" as "Remove the offset", but it changes nothing. Propane at 300 K and 1e5 Pa has
633496.262 J/kg, after "NBP" 533139.969, and after "RESET" still 533139.969. Here "RESET" does the same as "DEF". Test:
`Api/RealFluidTests.cs`, `A_changed_reference_state_holds_until_it_is_removed`.

### 05-B9 Units of the virial coefficients

The original describes them as numbers without a unit. But (Z - 1) / rho = -1.69590e-4 m3/mol for water at 500 K and
0.01 mol/m3 equals the second coefficient, so the units are m3/mol and m6/mol2.

### 05-B10 Properties of a uniform fluid for a mixture of liquid and vapour

For water at 300 K and quality 0.5 the original returns cp = 2069.6 J/(kg K). Liquid has 4180.9 and vapour 1914.1, and
the true value is infinite, because the temperature stays the same while the fluid boils. The number comes from putting
the mean density into the equation of a uniform fluid.

Between quality 0 and 1, CoolPropSharp refuses cp, the compressibility and expansion coefficients, the fundamental
derivative and the phase identification parameter. The original itself refuses the speed of sound. cv is the true
(du/dT) at constant volume, and Z is p / (rho R T).

For a mixture with two phases, cv, Z, the residual properties and partial derivatives are refused as well. The original puts
the mean density into the equation, which gives for example a negative cp.

### 06-BUG-4 Dew point of dry air

Air without water has no dew point. The original returns 149.395 K for dry air of 300 K and 101325 Pa, and 137.54 K at
10 MPa. This is the first point of its search where the partial pressure is wrong by less than 1e-5 Pa. CoolPropSharp
says that there is no dew point.

Air that is not completely dry is affected too, because the error of 1e-5 Pa can be larger than the partial pressure
itself. Saturated air of 131.947 K and 7897.1 Pa has this temperature as its dew point by definition. The original
returns 149.4565 K, where saturated air holds 220 times as much water, also in the original.

A search for the temperature from the dew point starts with this wrong value, and solutions below it are not found. With a
dew point of 146.0419 K, 387815.72 Pa and `Cha` = 1041.830436 J/(kg K) the original starts at 152.33 K and returns
553.38 K. CoolPropSharp returns 149.8866 K, which has the same heat capacity. The start also decides which one of two
solutions is found: with a dew point of 138.2295 K, 1981847.49 Pa and `CV` = 769.200411 J/(kg K) the original starts at
148.33 K and returns 148.465 K, but CoolPropSharp 618.016 K.

### 06-BUG-8 Wet-bulb temperature and the reference state of water

A new zero point for the enthalpy of water must not change the temperature of a wet thermometer. In the original it does:
air of 300 K, 101325 Pa and a relative humidity of 0.5 has 292.5550 K, but 292.1914 K if the reference state of water was
set to NBP before the first calculation of humid air. If it is set later, nothing changes. CoolPropSharp always returns
292.5550 K.

### 06-BUG-10 Volumes that are not those of a gas

The equation for the volume of humid air is made for gases. For cold or strongly supersaturated air of high pressure it
has further solutions, which are as dense as a liquid or negative, or it has no solution at all. The search of the
original does not notice this:

| T in K | p in MPa | Humidity ratio | Volume in m3/kg, original | CoolPropSharp |
|---|---|---|---|---|
| 135 | 5 | 0 | -4.686e-4 | 2.2271e-3 |
| 142 | 6 | 0 | 1.869e-4 | 2.70764e-3 |
| 473.15 | 10 | 1 | 9.77e-4 | refused: no gas |

A volume cannot be negative, and that of a gas falls steadily with rising pressure. The enthalpy of the last state is
-2.12e8 J/kg in the original. Without any solution, the original returns the last of 99 attempts. At 152.947 K with a
humidity ratio of 0.0953616, Z jumps from 0.699 to 0.662, 0.682 and 0.541 between 679.6 and 679.77 Pa.

CoolPropSharp starts from zero density and searches only as far as the pressure rises with the density. It returns the
gas or refuses the state.

Close to the greatest density of a gas, the original may also return the volume of an unstable state. At 130.7231 K,
3490540.7 Pa and a relative humidity of 0.864 it has 4.172e-3 m3/kg and a heat capacity of -252258 J/(kg K), which is
impossible. CoolPropSharp returns the gas with 4.270e-3 m3/kg and 223525 J/(kg K).

Three other results depend on these volumes:

* A temperature is searched between two ends. For compressed air the original often has no volume at the cold end, or a
  wrong one. At 130 K and 3386096.7 Pa its saturated air has a heat capacity of -27386 J/(kg K). So it can return another
  of two solutions than CoolPropSharp: 436.29 instead of 158.52 K for 1475.38665 J/(kg K).
* At 130.628 K, 4278686.4 Pa and a relative humidity of 0.844 the original returns a wet-bulb temperature of 132.845 K. A
  wet bulb is never warmer than the air. CoolPropSharp refuses this state, which is no gas.
* At 145.16365 K, 6741951.83 Pa and a relative humidity of 0.168 the original has a compressibility factor of -0.0030 and
  an enthalpy of 7.1e8 J/kg, and so finds no wet-bulb temperature. Here it is 1.7e-10 K below that of the air, which holds
  hardly any water.

### 06-10.4 Temperatures that do not have the property they were calculated from

When the search between two temperatures fails, the original follows the slope and accepts a point whose property is wrong
by up to 1e-4 of its value plus 1e-6 in SI units. For a viscosity of 1.9e-5 Pa s, 1e-6 is 5 %. The heat capacity, Z and
the isentropic exponent are affected too, but less.

Saturated air of 180926.155 Pa with 1.916063e-5 Pa s: the original returns 347.7416 K, but its own viscosity there is
1.914573e-5 Pa s. CoolPropSharp returns 347.3082 K, which has 1.916063e-5 Pa s in both libraries. A result of
CoolPropSharp has the wanted property within 1e-7 of its value, and nearly always within rounding errors.

From a temperature and another property, the original may return supersaturated air although ordinary air has the same
property. At 160.602 K and 1090030.88 Pa with `Uha` = -164287.79 J/kg it returns a humidity ratio of 1.83e-4. The original
itself gives 3.0e6 as the relative humidity of this state, and refuses it for that reason. CoolPropSharp returns 1.2e-8,
practically dry air, which has the same internal energy.

### 03-17.5 Humid air below 611 Pa

Viscosity and conductivity need water vapour that is saturated at the total pressure (see 06-BUG-7 in section 4). Below
the triple point the original gets a state that does not have this pressure. At 10.2079 Pa it finds 227.4274 K and
0.005336050 mol/m3, which is 10.09 Pa. The viscosity of humid air differs by up to 2e-4 of its value for this reason, the
conductivity by up to 3e-4. Above 100 Pa the difference is below 1e-7.

A temperature is searched up to 1 K below the boiling point, if the relative humidity is known. At 11.084619 Pa the original
takes 228.1735 K, where its own vapour pressure is only 10.97 Pa. So for saturated air with 1.0670706e-5 Pa s it misses the
solution next to the end of the range and returns 155.0549 K. CoolPropSharp returns 227.2190 K. Both have this viscosity.

### 07-A10.1 Freezing point of ExampleSecCool

The data file gives the freezing temperature as a polynomial in the concentration. The original evaluates it at the
pressure, returns NaN and therefore never refuses a frozen state. At a concentration of 0.1 the coefficients lead to
266.5 K, but the original calculates a density of 968.618 kg/m3 at 224 K. CoolPropSharp returns 266.5 K and says that the
liquid is frozen. Only this example is affected; all other liquids use another formula.

### 07-A10.4 Derivatives at constant enthalpy or entropy

The original returns 0 for `d(Dmass)/d(P)|Hmass` and `d(Dmass)/d(P)|Smass`. The density of this model depends on the
temperature alone, but the temperature changes with pressure when enthalpy or entropy stay constant. 40 % ethylene
glycol (`MEG[0.4]`) at 300 K and 1 MPa, in kg/(m3 Pa):

| Constant | Original | Finite difference of the original's own densities | CoolPropSharp |
|---|---|---|---|
| Enthalpy | 0 | 1.1741e-7 | 1.17421e-7 |
| Entropy | 0 | -2.0122e-8 | -2.01205e-8 |

The original refuses all other derivatives at constant enthalpy, entropy or density. CoolPropSharp calculates them, and
refuses only those that do not exist, such as the change of pressure with density at constant temperature. Derivatives
of the internal energy, for which the original also returns 0 at times, are refused.

### 07-A10.6 Zero point of the entropy

Enthalpy and entropy are zero at 293.15 K and 101325 Pa. The data of ten liquids do not reach that temperature. For the
entropy the original approximates c / T, heat capacity over temperature, by a polynomial of high degree within the range
of the data, and then uses it far outside of this range. So the entropy has a wrong constant. CoolPropSharp approximates
c / T on an interval that includes the reference state. In the middle of the temperature range at 1 MPa, in J/(kg K):

| Liquid | T in K | Enthalpy in J/kg, both | Entropy, original | Entropy, CoolPropSharp |
|---|---|---|---|---|
| NaK | 723.15 | 638239 | 52830.5 | 1334.289 |
| ExampleSolution[0.2] | 245.65 | -45495.5 | 3.135757e6 | -173.0148 |
| IceEA[0.2] | 252.5 | -6288670 | 7.8915e9 | -22443.44 |
| IceNA[0.2] | 262.5 | -1985041 | -2.2402e11 | -7168.962 |
| IcePG[0.2] | 247.5 | 5448299 | 2.6423e9 | 18047.72 |
| ExamplePure | 373.15 | 182336 | 544.427 | 544.4314 |

For LBE, LiqNa, PBB and VMA the error is below 1e-7 of the value.

Proof: at constant pressure ds = dh / T, so the entropy must lie between h / T and h / 293.15 K when the heat capacity
has one sign. For NaK at 600 K and 1e5 Pa, h is 451935.57 J/kg, which allows 753 to 1542 J/(kg K). The original returns
52548.9, and CoolPropSharp 1052.6666. Also, the heat capacity of NaK is linear in the temperature, so the integral can
be written down. And with `INCOMP_PREFER_CHEBYSHEV_CALORIC` switched off, which selects another form of the same line,
the original itself returns 1052.6666. Differences between two states of the same liquid are right in the original too.

### 07-A10.8 Vapour pressure of Therminol 72

The original has other vapour pressures for this oil than its maker, and already the table in its source has them. The maker's table
is in the technical bulletin TF7096 of Eastman, in kPa and a second time in psi. Both agree with each other.

| Temperature in C | Maker, in Pa | Original | CoolPropSharp |
|---|---|---|---|
| 20 | 1 | 1599 | 1.0 |
| 100 | 326 | 6124 | 326.5 |
| 200 | 16800 | 31881 | 16775 |
| 380 | 623000 | 573583 | 623146 |

Density, heat capacity and conductivity in the same table agree with the original within rounding, so it is the same liquid. It is
not known where the wrong values come from.

CoolPropSharp has a new fit of the form exp(A / (T + B) - C) to the values from 100 to 380 C. Its largest error there is 0.32 %. The
values from 20 to 90 C are printed with one to three digits. The fit was not made with them, but meets them within the last one.
Below 20 C the fit is an extrapolation.

Effect: the original refuses liquids that do not boil. At 100 C and 2000 Pa it says that the oil is not liquid. Above about 275 C
it is the other way round: the original accepts a liquid up to 8 % below its boiling pressure. Test:
`Incompressible/CorrectedVapourPressureDefectTests.cs`.

### 07-A10.9 Vapour pressure of Dynalene HC-40

The maker gives the vapour pressure from 20 to 210 C in steps of 10 C (technical data sheet of the HC series, May 2020). The list of
temperatures in the source of the original contains 165 C in addition. So the pressures of 170 to 210 C were fitted as those of 165,
170, 180, 190 and 200 C. Proof: a fit with this wrong list gives the coefficients in the file, in all digits that matter.
CoolPropSharp has the same fit with the right temperatures. In kPa:

| Temperature in C | Maker | Original | CoolPropSharp |
|---|---|---|---|
| 120 | 123.4 | 123.5 | 122.9 |
| 160 | 379.2 | 419.1 | 385.8 |
| 180 | 616.4 | 727.7 | 622.3 |
| 190 | 775.0 | 951.7 | 776.2 |
| 200 | 966.0 | 1241.7 | 958.6 |

Effect: from 120 C on the fit is now within 2 % of the table. Below, it is as inaccurate as before, see section 4. Test:
`Incompressible/CorrectedVapourPressureDefectTests.cs`.

### 07-B7a Single phases beside saturation, from enthalpy and entropy

The original first tests whether the state is a mixture. It takes a single phase close to saturation for one, calculates
a quality outside of the range from 0 to 1, limits the reported quality to -1, but mixes the phases with the wrong one.
A density cannot be negative. Steam at 571.472849 K and 8386245.52 Pa has 2752759.0743 J/kg and 5719.0619367 J/(kg K).
From these two values:

| | Original, from T and p | Original, from h and s | CoolPropSharp, from h and s |
|---|---|---|---|
| Density in kg/m3 | 44.894 | -51.335 | 44.89 |
| Internal energy in J/kg | 2565957 | 81380 | 2565957 |
| Phase | gas | two-phase, with quality -1 | gas |

Liquid at 407.849075 K and 310508.81 Pa gets -1.70 instead of 930.80 kg/m3. In a sample of 19979 random single phases,
4607 were affected.

### 07-B7b Mixtures at the triple point, from enthalpy and entropy

A mixture with 6000 J/(kg K) and 1638958.18 J/kg gets 999.79 kg/m3 and the quality 0, which is pure liquid. But the
liquid has an entropy of 0 there. With 0.9 J/kg more, the original returns 0.00741 kg/m3 and the quality 0.6553.
CoolPropSharp returns the latter for both.

### 07-B6 Temperatures out of range, from pressure with enthalpy or entropy

The equations for the temperature have errors up to 0.025 K. At an end of the range the result can be outside of it, and
the original then does not accept its own temperature:

| State | Original | CoolPropSharp |
|---|---|---|
| 273.15 K, 1e4 Pa, from h = -32.02255 J/kg | 273.12848 K, density refused, entropy -0.486 J/(kg K) | 273.15 K, density of the state, entropy -0.154 J/(kg K) |
| 1073.15 K, 6e7 Pa, from h = 3880153.937569128 J/kg | 1073.15136 K, density refused | 1073.15 K, density of the state |

For the first state, the original itself gives an entropy of -0.1539 J/(kg K) from temperature and pressure. In between,
at 1073.15 K and 2e7 Pa, it continues with the equation for hot gas above 1073.15 K. CoolPropSharp limits the
temperature to the range from 273.15 to 1073.15 K. The same limit applies to the temperatures that are used for the
entropy of a mixture (section 4 below) at less than about 650 Pa.

### 07-B8 Phase beside the saturation line and out of range

* Within 3.3e-5 of the vapour pressure, the phase should be an error unless the caller imposes one. This error never
  comes, because the variable for the imposed phase has no initial value. The original always answers "liquid": also for
  400 K and 0.99999 times the vapour pressure, where it returns 1.36924 kg/m3 itself. That is steam. CoolPropSharp
  returns the phase that belongs to the density. Exactly on the line, temperature and pressure do not tell the phase, so
  it refuses the state.
* The original reports a phase for states that do not exist, for example a supercritical gas at 2290 K and 1e5 Pa. The
  density of this state is refused, because the equations end at 2273.15 K. CoolPropSharp refuses the phase, too.

### 07-B10.1 Entropy and enthalpy of a mixture above 21.9 MPa

See section 4 for the same effect at lower pressures, which is kept. For mixtures, the original calculates the entropy
from pressure and enthalpy, and the enthalpy from pressure and entropy, at temperatures with an error of up to 0.025 K.
Close to the critical pressure of 22.064 MPa, density and enthalpy change so fast with temperature that the result
becomes useless. The error is the difference to the original's own value from pressure and quality:

| Pressure | Largest error of the entropy found |
|---|---|
| up to 21.8 MPa | 0.07 J/(kg K) |
| 21.9 MPa | 0.16 J/(kg K) |
| 22.06 MPa | 65 J/(kg K) |
| 22.0635 MPa | 1783 J/(kg K) |

The enthalpy is wrong by up to 1e9 J/kg, and above 22.055 MPa the original also fails with "Failed to converge!". Above
21.9 MPa, CoolPropSharp takes the values at the boiling temperature. They agree with those from pressure and quality.
The limit is the constant `HighestPressureOfOriginalMixture`.

### 08-5 Ideal part of a mixture

The ideal part of a pure equation is written for Tr/T and rho/rhor with the *reducing* constants. In a mixture, the
original evaluates it with the *critical* constants of the component. Where the two differ, as in R134a, helium, isobutane,
methanol or water, everything that contains the ideal part is wrong: h, s, u, g, cp, cv, speed of sound and chemical
potential. Pure fluids are not affected.

Proof: a trace of another substance must not change a fluid. With a mole fraction of 1e-12 of R32, R134a at 320 K and
10 mol/m3 changes by:

| Property | Original | CoolPropSharp |
|---|---|---|
| Enthalpy | +1.3555 J/mol | -0.0026 J/mol |
| Entropy | +0.0571 J/(mol K) | less than 1e-5 J/(mol K) |

What remains here is the gas constant, 8.314471 J/(mol K) for pure R134a and the value of 2018 for a mixture. The second
proof is that the effect is known exactly: if the critical constants are put into our equation, or if the pure fluids of the
original are evaluated at T Tr/Tc and rho rhor/rhoc, the values of the original for mixtures come out with a relative
difference below 1e-9.

The largest differences in 6720 states of 840 pairs were 0.034 R T in h, 0.029 R in cv and 1.5e-3 of the speed of sound.
Density, fugacity and all residual properties are not affected. The error of a chemical potential is the same in two
phases of the same temperature, so it cancels in phase equilibria. States that are asked for by enthalpy, entropy or
internal energy do change.

### 08-4.1 R1234yf with R1234ze(E)

The parameter gammaT of this pair is 0.999309 in the original. The publication has 0.993309: two digits are swapped. An exponent of
the same pair is 0.012645 instead of 0.012643, which has hardly any effect. Source: I. H. Bell, J. Phys. Chem. Ref. Data 51 (2022)
013103, table III, read in the manuscript of the author at NIST.

Proof 1: the check values of the publication, table XI, for 0.4 R1234yf and 0.6 R1234ze(E) at 469 K and 3399 mol/m3:

| | Original | CoolPropSharp | Publication |
|---|---|---|---|
| Reducing temperature in K | 376.4487831863266 | 375.3687082354176 | 375.3687082354176 |
| Residual Helmholtz energy, divided by R T | -0.46467899824 | -0.46059464454 | -0.46059464176 |

What remains, 3e-9 or 6e-9 of the value, comes from pure R1234yf. Its check value in the paper of 2022 (-0.46835369904) differs from ours in
the same digits. The one in Bell's paper of 2023 (-0.46835370596876 at 460 K and 3344 mol/m3) is met in all digits.

Proof 2: bubble pressures measured at NIST (S. L. Outcalt and A. J. Rowane, 2021), in kPa, with an uncertainty of 0.1 to 0.6 %:

| R1234yf | T in K | Measured | Original | CoolPropSharp |
|---|---|---|---|---|
| 0.3241 | 280 | 325.4 | 318.7 | 326.7 |
| 0.3241 | 340 | 1669.5 | 1642.4 | 1672.8 |
| 0.6382 | 280 | 363.5 | 355.0 | 362.6 |
| 0.6382 | 320 | 1128.8 | 1108.0 | 1128.6 |

Effect: bubble and dew pressure of this mixture rise by up to 2.3 %. These predefined blends contain the pair:

| Blend | Bubble pressure at 300 K | Dew pressure at 300 K | Dew temperature at 101325 Pa |
|---|---|---|---|
| R448A | +0.01 % | +0.17 % | -0.07 K |
| R448B | +0.02 % | +0.16 % | -0.06 K |
| R459A | +0.01 % | +0.13 % | -0.08 K |
| R459B | +0.08 % | +0.80 % | -0.31 K |
| R475A | +0.38 % | +0.53 % | -0.16 K |
| R488A | +0.95 % | +1.90 % | -0.56 K |
| R495A | +0.37 % | +0.87 % | -0.30 K |

R486A contains the pair, too, but the data have no parameters for R1234yf with R13I1. So it needs an estimate. R449A, R455A, R515A
and R515B do not contain the pair.

### 08-14.1 Chemical potential of a component

The chemical potentials, weighted with the mole fractions, add up to the Gibbs energy. In the original they do not, because
the ideal part of g has the factor Ri/R of each component, and that of the chemical potential has not. At 400 K and
0.5 mol/m3, (sum xi mui - g) / (R T) is:

| Mixture | Original | CoolPropSharp |
|---|---|---|
| Methane, ethane 0.5/0.5 | 4.817e-5 | below 1e-13 |
| Nitrogen, argon 0.4/0.6 | 1.374e-4 | below 1e-13 |

With GERG all components have the same gas constant, and the original is right.

### L1 Excess properties without one of the components

Excess properties contain x ln x of every component. For a component with a mole fraction of 0, the original calculates 0 times
the logarithm of 0, so entropy, Gibbs energy and Helmholtz energy are not a number. The limit of x ln x is 0, and
CoolPropSharp leaves such a component out.

The interface of the DLL does not contain excess properties. This is read from `HelmholtzEOSMixtureBackend.cpp`, lines 3912 to
3928, and so are L2 to L4 from the lines named there. The values are calculated with states of the DLL.

### L2 Excess properties with another equation than that of the mixture

The original always asks for the pure fluids of the accurate equations (`HelmholtzEOSBackend`), also if the mixture is
calculated with GERG, SRK or Peng-Robinson. CoolPropSharp takes the pure fluids of the same equation as the mixture.

* **GERG.** The original takes the difference between two equations for an effect of mixing. It asks for the names of GERG, and
  its library does not know 10 of the 21: carbonmonoxide, hydrogensulfide, isopentane, and n-butane to n-decane. With one of
  them it ends with an error.
* **SRK and Peng-Robinson.** The original always ends with the error "key [] was not found", because the components of a cubic
  mixture have no name in the place where it looks (`set_alpha0_from_components` in `CubicBackend.cpp`).

Proof: a mixture that is nearly pure has nearly no excess properties. With 1e-10 of ethane in methane at 300 K and 5 MPa:

| Equation of the mixture | Excess volume with the accurate pure fluids | With those of the same equation | CoolPropSharp |
|---|---|---|---|
| GERG-2008 | 0.002 cm3/mol, as in the original | 0.000 | 0.000 |
| Peng-Robinson | -8.844 cm3/mol, if the original found the names | 0.000 | 0.000 |
| SRK | 2.173 cm3/mol, if the original found the names | 0.000 | 0.000 |

The excess enthalpy with GERG-2008 is -14614 J/mol instead of 0, because the two equations have different reference states. With
the pure fluids of the same equation, the states of the original give the values of CoolPropSharp for 0.5/0.5, too:
3294.9323 J/mol with GERG-2008 and 2962.5066 J/mol with Peng-Robinson.

With the accurate equations both libraries agree within 1e-12 of R T: 1410 values of seven pairs were compared. An eighth
pair, R32 with R134a, differs by the error 08-5.

### L3 Ideal curves that begin nowhere

The original starts each ideal curve at 1 bar with a secant search from 800 K (`IdealCurves.h`). If the curve is far from
there, the search leaves for temperatures without a meaning. The curve then has a single point, or the original fails with an
error, as for the Joule-Thomson curve of nitrogen at -0.74 K. Of the 528 curves of pure fluids, 38 have a single point and 5
end with an error. Examples of the first kind:

| Curve | Start in the original | Start in CoolPropSharp |
|---|---|---|
| Nitrogen, ideal curve | 5.7e8 K | 326.0 K |
| Argon, Boyle curve | 6.5e6 K | 408.0 K |
| Hydrogen, Joule-Thomson | 44478 K | 200.5 K |
| Helium, Joule inversion | 21773 K | 174.3 K |

Proof: a thin gas has Z = 1 + B rho, so the curves start at B = 0, dB/dT = 0 and B = T dB/dT. All starts of
CoolPropSharp do (test `The_curves_start_where_the_second_virial_coefficient_says`). It goes up from the critical temperature
until the condition is met, or down if the gas already repels itself there. In a mixture the critical temperature is the highest
one of the components.

If a condition is never met, there is no curve, and this is an error. This is so for the ideal and the Boyle curve of
methanol, for three curves of cyclopropane and propyne, and for the Joule inversion of twelve fluids such as methane and R134a.
Their equations are extrapolated far beyond their range there. For these 20 curves the original returns a single point without
a meaning or, for the ideal curve of methanol, an error.

### L4 Start of the Joule inversion curve

The same search ends when the function is smaller than 1e-10. For the Joule inversion it is that small far from its zero. Carbon
dioxide: the original starts at 7864.8 K, but dB/dT = 0 at 8178 K. All its other points are right. In 41 curves of 15 fluids,
3292 points above the critical temperature were compared, and the largest difference in temperature was 1.5e-11.

### 09-2.7a Hot mixtures denser than close packing

The pressure of a cubic equation is infinite at the density 1 / (b - c). Roots of the polynomial beyond it have no meaning.
For pure fluids the original ignores them, for mixtures it does not. PR, n-octane and water 0.5/0.5, at 1100 K and 4e7 Pa,
imposed as a liquid: the original returns 102323.29 mol/m3, but close packing is at about 21115 mol/m3. The only possible
density is 3622.4842 mol/m3, which the original itself returns for an imposed gas.

### 09-2.9a Two names for the same liquid

Below the critical temperature and above the critical pressure, the original says "supercritical_liquid" if it is asked with
temperature and pressure, but "liquid" with temperature and density. SRK, water at 511.81494 K and 663.27743 kg/m3 is an
example. CoolPropSharp gives the first name for all inputs, as for all other fluids.

### 09-2.9b Temperatures with a negative heat capacity

The heat capacity of the ideal gas is often a polynomial that was fitted to a small range. At high temperatures it becomes
negative, which is impossible, and then two temperatures have the same enthalpy. The original may return the impossible one:

| Inputs | Original | CoolPropSharp |
|---|---|---|
| SRK, ammonia, 4747.977 Pa, 4186325.4 J/kg | 5923.09 K, above its own highest temperature of 4054 K | 1135.86 K |
| PR, R114, 12562.1 Pa, 2715.1065 J/(kg K) | 1238.25 K, cp = -80.9 J/(mol K) | 1084.5 K, cp = 62.8 J/(mol K) |

Both temperatures have the given property. CoolPropSharp searches only where the heat capacity cv of the ideal gas is
positive, and refuses if there is no such state. The same is true for mixtures. SRK, R152A, krypton, carbonyl sulfide and
R161, 0.311131/0.183801/0.056472/0.448596, with 51.322044 mol/m3 and 37.155125 J/(mol K): the original returns 2900.77 K,
where cv = -1049 J/(mol K). Here the mixture boils at 178.905 K.

The tables of the original contain the impossible temperatures as well. TTSE with PR, 375 x 80 points, ammonia at 284349.40763341764 Pa
and 3267856.5104616843 J/kg: 5990.23 K, as with its equation without a table. There cp is -238.7 J/(mol K). Here it is 882.556 K.

### 09-2.9c Negative pressure

The original accepts a negative pressure together with a density: PR, methyl palmitate, -2.34e-7 Pa and 720.284 kg/m3.
Together with a temperature it refuses it, which is right. No stable fluid has a negative pressure.

### 09-2.9e Boiling fluids that are treated as uniform

If a fluid is imposed as two-phase and temperature and density are given, the original returns the pressure of a uniform
fluid and the quality -1. SRK, 1-butene at 322.88698 K and 289.24647 mol/m3: 666495.948 Pa. Without an imposed phase the
original returns 596476.8575 Pa and the quality 0.87412, like CoolPropSharp in both cases. If the density does not belong to
a mixture of liquid and vapour, CoolPropSharp refuses.

### 09-2.9f Temperatures above the range

At very high temperatures Soave's attraction rises again, and the pressure falls when the fluid is heated at constant
density. So two temperatures can have the same pressure and density. PR, methyl oleate at 52750775.728 Pa and
282.39819 kg/m3: the original returns 8808.05 K, although its highest temperature is 7820 K. 7178.37 K has the same pressure,
also according to the original. CoolPropSharp returns this one.

### 09-2.10 Saturation of a fluid with `-SRK` or `-PengRobinson` in its name

`Propane-SRK` is propane with the residual part of its equation replaced by a cubic one. The original still takes the
saturation curve, the critical point and the estimates of the density from the accurate equation. At 300 K:

| Property | `Propane-SRK`, original | `SRK::Propane`, original | `Propane-SRK`, CoolPropSharp |
|---|---|---|---|
| Vapour pressure | 997682.62 Pa, that of `Propane` | 1008665.23 Pa | 1008666.71 Pa |
| Saturated liquid | 11099.68 mol/m3, that of `Propane` | 10165.73 mol/m3 | 10165.73 mol/m3 |
| Critical density | 5000.00 mol/m3, that of `Propane` | not available | 4146.92 mol/m3 |

So the liquid and the vapour of the original are not in equilibrium. Its density search can also end beyond close packing,
where the pressure is infinite: 703.5 kg/m3 at 5 MPa instead of 466.9, and for `Water-SRK[0.9]&CO2-SRK[0.1]` at 700 K and
5e7 Pa 1103.8 kg/m3 instead of 291.2. For the first density, 15954 mol/m3, it calculates a pressure of 4e12 Pa itself.
Where a density is given that is higher than that of close packing, CoolPropSharp refuses. Tests:
`Cubics/CubicVariantTests.cs`.

Blends are an exception. `Air-SRK` keeps the bubble and the dew line of `Air` as in the original, 1953403.89 and 1806752.54 Pa at
118.055 K, because the cubic equation has only one boiling pressure. In a program,
`Fluid.LoadPure("Air").WithEquation(GeneralisedEquation.SoaveRedlichKwong)` boils like a pure fluid: at 1892356.67 Pa, where
liquid and vapour are in equilibrium in the new equation.

### 09-2.11a Properties of VTPR that need a derivative by temperature

The original differentiates the activity coefficients numerically with steps of 1 %. Enthalpy, entropy and heat capacity
depend on this step. Acetone and n-pentane 0.3/0.7, 307 K, 8500 mol/m3, derivative of the residual Helmholtz energy by tau:

| Source | Value |
|---|---|
| Original | -2683.84483 |
| Finite difference of the original's own Helmholtz energy, with four steps from 1e-2 to 3e-4 | -2683.84415 |
| CoolPropSharp, exact derivative | -2683.8441517 |

Pressure and fugacities are not affected. They agree to 14 digits.

### 09-2.11b Ideal gas of VTPR

The original has no ideal gas for VTPR and calculates as if its Helmholtz energy were zero. Then h - h_residual is exactly
R T, and the cp of liquid acetone is -103.9 J/(mol K). CoolPropSharp says that enthalpy, entropy and heat capacities are not
available. They are, if the user adds the terms of the ideal gas to the file with the components.

### 09-2.11c Unknown groups in the UNIFAC data

If a component has a group that the parameters do not contain, the original ignores the group without a message, and the
activity coefficients belong to another molecule. CoolPropSharp names the missing group in an error. It also refuses
numbers and counts of groups that are not whole, negative surfaces and counts, a group that is listed twice in a molecule,
and parameters that are given twice with different values. Test: `Cubics/UnifacTests.cs`.

### 09-S2 Critical points of VTPR mixtures

At a critical point the determinant of the derivatives of ln f_i by the amounts of substance is zero. This determinant was
calculated from the fugacities that the original returns, for acetone and n-pentane at the critical points of the original:

| Mole fraction of acetone | VTPR: temperature | Determinant | PR: temperature | Determinant |
|---|---|---|---|---|
| 0.2 | 457.42 K | -0.031 | 476.19 K | 1e-8 |
| 0.5 | 497.74 K | 0.159 | 486.98 K | 1e-8 |
| 0.8 | 543.78 K | 0.292 | 499.15 K | 1e-8 |

So the points of VTPR are not critical. The last one is above the critical temperatures of both substances. The cause is in
the second derivative of the attraction by the mole fractions, which uses one component twice and lacks a term. In
CoolPropSharp the derivatives up to the third order agree with finite differences (`Cubics/CubicDerivativeTests.cs`).

### How PC-SAFT is checked (09-B and 09-P)

The original calculates the Helmholtz energy and the pressure correctly: at the same temperature, density and
composition both agree with CoolPropSharp to about 1e-14. All other properties follow from this energy by
differentiation. So finite differences of the energy that the original itself returns show which derivatives are wrong.
Before the comparison tool explains a difference in this way, it confirms our value with this energy and the pressure
alone.

### 09-B2 Water at ambient conditions is called a gas

At 280 K and 101325 Pa the original returns 50.675 mol/m3, a gas. But by its own calculation water boils at 997.459 Pa at
this temperature, so it must be a liquid: 55504.587 mol/m3.

### 09-B4 Enthalpy and entropy of a mixture of polar substances

The derivative of the dipole term with temperature is wrong for two different dipoles. Dimethyl ether and acetone 0.4/0.6
with kij = 0.022, 300 K, 14500 mol/m3:

| | Original | Finite differences of its energy | CoolPropSharp |
|---|---|---|---|
| Residual enthalpy in J/mol | -24344.88507 | -24347.65083 | -24347.65083 |
| Residual entropy in J/(mol K) | -44.559226 | -44.568445 | -44.568445 |

The data files have no interaction for such a pair, so this only concerns own interactions.

### 09-B5 Enthalpy and entropy with bonds between different molecules

Methanol and 1-octanol 0.4/0.6, 300 K, 9000 mol/m3: the original returns a residual enthalpy of -57993.31490 J/mol, but its
energy leads to -57843.95513 J/mol, as CoolPropSharp returns. With one bonding component only (methanol and cyclohexane)
both agree.

### 09-B6 Parameters of water that depend on temperature

The segment diameter of water, its permittivity and some interactions depend on temperature. The derivatives of the original
leave that out. Residual enthalpy in J/mol:

| State | Original | Finite differences and CoolPropSharp |
|---|---|---|
| Water, 325 K, 54794 mol/m3 | -42723.65909 | -42903.54574 |
| 0.02 Na+, 0.02 Cl-, 0.96 water, 380 K, 54500 mol/m3 | -40138.52680 | -38143.51091 |
| 0.0907 Na+, 0.0907 Cl-, 0.8186 water, 298.15 K, 62500 mol/m3 | -34918.60587 | -28075.25471 |

### 09-B7 Fugacity coefficients in a mixture of polar substances

For the mixture of 09-B4 at 14500 mol/m3 the original returns ln(phi) = -2.798432 and -5.855893. The change of its energy
with the amounts leads to -2.889931 and -5.794894. Only these fulfil sum of x ln(phi) = g/(R T) - ln Z.

### 09-B8 Boiling of a salt solution at a given pressure

If the temperature is searched, the original uses a permittivity of water that does not belong to it. 0.0907 Na+, 0.0907
Cl- and 0.8186 water at 298.15 K: the original returns a vapour pressure of 2930.86 Pa, and for this pressure a temperature
of 298.719 K. CoolPropSharp returns 2397.88957 Pa and 298.15 K. A test in the source code of the original expects
2387.42669687 Pa, but allows an error of 23 %.

### 09-P1 Wrong or missed phases from temperature and pressure

The original estimates from the boiling pressures whether a mixture separates, and does not check whether the result is
stable. Methane and n-butane 0.5/0.5 at 240 K and 5e5 Pa: it returns a uniform gas of 278.675 mol/m3. CoolPropSharp returns
liquid and vapour with the quality 0.5086375 and 493.92559 mol/m3 for both together. They have the same fugacities, and a
lower Gibbs energy than the gas. Where CoolPropSharp cannot calculate the right phases (see section 3), it refuses.

### 09-P2 Pressure from the density of two phases

For temperature and density between liquid and vapour, the original returns the bubble pressure of the mixture, whatever the
density. Methane and n-butane 0.5/0.5 at 240 K: always 6822434.7 Pa. But a mixture has this pressure only when all of it is
liquid. At 500 mol/m3 the pressure is 505646.969 Pa, and this pressure leads back to 500 mol/m3.

The original also contradicts itself. Propane and carbon dioxide 0.1329/0.8671, 158.2217 K, 2938.331 mol/m3: it returns
19058.16 Pa and the quality 0.80673. For this temperature and quality it returns 21584.43 Pa.

### 09-P3 Residual properties and Z of two phases

The original evaluates the equation at the density of liquid and vapour together, where no uniform phase can exist.
CoolPropSharp adds the values of both phases according to their amounts. Tests: also
`PcSaftMixtureFlashTests.The_properties_of_two_phases_add_up`.

### 09-P4 Mistyped molar masses

Four molar masses in `data/pcsaft/all_pcsaft_fluids.json` do not fit to the formula of the substance. The file still has them;
`PcSaftReader` corrects them. They concern densities in kg/m3 and mass qualities. In kg/mol:

| Substance | Formula | File | Corrected |
|---|---|---|---|
| n-Butane | C4H10 | 0.055123 | 0.058124 |
| 1-Hexene | C6H12 | 0.084616 | 0.084162 |
| 2-Octanone, 3-octanone | C8H16O | 0.12888 | 0.128215 |

### 09-P7 Wrong names of phases

If the search for the boiling pressure fails, the original calls the phase supercritical. 1-Butene at 423.3099 K and
59.86071 mol/m3 is an example: it boils at this temperature. Mixtures likewise; and if the wrong boiling pressure was found,
a gas is called a liquid. Example: propane and n-butane 0.4834/0.5166 at 383.8645 K and only 25.94 mol/m3. CoolPropSharp calls
both a gas. Test: `CorrectedPcSaftDefectTests.A_gas_below_the_critical_temperature_is_a_gas`.

### 09-P8 Ions that evaporate

In its calculation of liquid and vapour, the original assumes that ions stay in the liquid. Nevertheless it returns gases
that contain ions, and qualities larger than the share of all other molecules. Example: 0.0091 Li+, 0.0091 Cl- and 0.9818
water at 303.657 K with the quality 0.9828042. CoolPropSharp returns the right phases, or refuses if there are none. Tests:
`PcSaftMixtureFlashTests.Ions_stay_in_the_liquid`, `.More_vapour_than_water_is_refused` and
`.A_dry_salt_cannot_be_calculated`.

### 09-P9 A state with another mass quality than the given one

Methane and carbon dioxide 0.1362/0.8638 at 268.3305 K with the mass quality 0.1697548: the original returns 5339808.94 Pa
and the molar quality 0.187933. But for this molar quality the original itself calculates the mass quality 0.162365. For the
molar quality 0.196010538 it calculates the wanted mass quality and 5301583.475 Pa, as CoolPropSharp returns.

Methane and isobutane 0.3034/0.6966 at 350.086 K with the mass quality 0.7957314: the original returns the same number as
molar quality. That would only be right if liquid and vapour had the same molar mass, but at its pressure of 2294870.9 Pa they
have the mass quality 0.748095. CoolPropSharp returns 2227167.75 Pa and the molar quality 0.8347814.

### 09-P10 Ethyl propanoate with the parameters of another substance

The four numbers of `ETHYL PROPANOATE` are those of butyl ethanoate. The program FeOs has the parameters of J. Gross and J. Vrabec (2006)
in a file. There these four numbers belong to butyl ethanoate, and ethyl propanoate has others. We did not read the article itself.

| | Original | CoolPropSharp |
|---|---|---|
| Segment number | 3.9629 | 3.7954 |
| Segment diameter in angstrom | 3.5482 | 3.4169 |
| Energy in K | 242.27 | 233.09 |
| Dipole moment in debye | 1.87 | 1.74 |
| Boiling point at 101325 Pa | 399.47 K | 372.86 K |
| Density at 298.15 K and 101325 Pa | 758.6 kg/m3 | 871.4 kg/m3 |

Proof: the substance boils at 372.2 K, with an uncertainty of 0.5 K, according to the NIST Chemistry WebBook.

### 09-P11 CAS numbers with a zero too many

Methyl propanoate has the number 554-12-01 and furfural 98-01-01 in the data. But the last group of a CAS number is a single digit:
554-12-1 and 98-01-1, for which this check digit is right. The original only finds the wrong numbers. CoolPropSharp finds both, so
that older programs still work. No calculated value changes.

### 10-1.3 An imposed phase of a mixture that does not exist

As in 03-12.1, the original returns a density if a phase is imposed that cannot exist: that of the other phase, one at which
the mixture is mechanically unstable, or one far beyond the range of the equations. CoolPropSharp refuses. A gas is a state
that can be reached from zero density without becoming unstable, and a liquid one from which the mixture can be compressed
without becoming unstable.

| Mixture | State | Original | Proof |
|---|---|---|---|
| Acetone, benzene 0.619061/0.380939 | "liquid", 501.64 K, 2.0893 MPa | 647.1 mol/m3 | a gas: the pressure falls at higher densities, before it rises again |
| Carbon monoxide, cyclohexane 0.69166/0.30834 | "gas", 274.98 K, 32.199 MPa | 14917.8 mol/m3 | a liquid: the pressure has a maximum at a lower density |
| n-Pentane, propane 0.676499/0.323501 | "gas", 397.338 K, 20.887 MPa | 8232 mol/m3 | a liquid, in the same way |

Tests: `Mixtures/IsothermTests.cs`.

### 10-7.4 Mass quality of a cubic mixture

The original returns NaN. SRK, methane and ethane 0.5/0.5, at 200 K and 5e5 Pa, with a molar quality of 0.87559, is an
example. The composition of both phases is known, so the mass quality is, too.

### 10-7.5 Names of the phases of a cubic mixture

The original calls everything above 1 mol/m3 a liquid, because this number is the reducing density of cubic equations. It
says that nitrogen and methane 0.4/0.6 at 300 K and 1 bar is a liquid. CoolPropSharp puts the border at a typical critical
density of the mixture.

### 10-7.7 Mole fractions that do not add up to 1

`Methane[0.25]&Ethane[0.25]` is accepted by the original. It calculates with half a mole of substance in one mole, which
gives an equation that belongs to no mixture. CoolPropSharp refuses fractions whose sum differs from 1, and
`Composition.FromAmounts` divides amounts by their sum.

### 10-7.8 Phases that are not in equilibrium

The search for liquid and vapour can end where both phases are the same, or at a pressure or temperature of its first rough
scan. The original returns such results without a check.

| Inputs | Original | CoolPropSharp |
|---|---|---|
| Methane and n-butane 0.5/0.5, 5e5 Pa, Q = 0 | 800 K, a gas of 75.2 mol/m3 | 138.65643 K |
| n-Pentane and carbon dioxide 0.6131/0.3869, 782647.3 Pa, Q = 0 | 2.6036 K | 230.0705 K |
| Methane and n-hexane 0.8898/0.1102, 229.935 K, Q = 0 | 794328.23 Pa, which is 10^5.9 | 16747591.9 Pa |
| Propane and carbon dioxide 0.0306/0.9694, 229.0066 K, Q = 0.6646431 | Z = 0.8414 | Z = 0.5998 |
| Na+, H2PO4- and water 0.0243/0.0243/0.9514, 437.8887 K, Q = 0.2778634 | 9.16e-7 Pa, but 705272 Pa for Q = 0.28 | 655580.55 Pa |

In every case the values of CoolPropSharp fulfil the conditions of equilibrium with the equation of the original. The state
at 800 K does not boil at any pressure. That at 2.6 K would separate into its components, which the energy of the original
proves. Some other searches of the original only end too early, with errors of up to 0.4 % of the pressure.

### How two states are compared (M1 to M10)

Two phases are in equilibrium if they have the same pressure and the same fugacity of every component, if together they
contain exactly the mixture, and if no other phase lies below the common tangent plane of the Gibbs energy. All of this is
calculated with the equation of the original itself: it returns pressure and fugacities for any temperature, density and
composition. The tangent plane distance of a phase w is sum wi (ln fi(w) - ln fi), in units of R T. If it is negative, the
mixture forms this phase. CoolPropSharp tests its own result in this way before it returns it.

### M1 A more stable phase is overlooked

The original calls a mixture uniform, or returns two phases, although a third one has a lower Gibbs energy.

| Mixture | State | Original | CoolPropSharp |
|---|---|---|---|
| Methane, n-decane 0.94316/0.05684 | 145.51 K, 1.9016 MPa | one phase | two phases with a lower Gibbs energy |
| n-Propane, R134a 0.94369/0.05631 | 169.915 K, 2.276 MPa | one phase | two phases with a lower Gibbs energy |
| Hydrogen, methane, hydrogen sulfide 0.3/0.3/0.4 | 133.1 K, 2.22 MPa | two phases | refused: more than two phases |
| Methane, carbon dioxide of GERG-2008, 0.691713/0.308287 | 158.9 K, 1.3614 MPa | two liquids, Q = 0.769481 | liquid and gas, Q = 0.692337. The gas has the distance -0.005 from the two liquids |

A mixture of 20 components of natural gases at 280.25 K and 0.29256 MPa shows how large the error can be. The original
returns two phases without liquid water. The tangent plane distance of a phase with 86 % of water is -2.32.

States with three phases are refused with a message. This concerns many natural gases with water or with heavy components
in the cold, for which the original returns two phases. The names of the critical points are affected as well. The original
calls that of water and n-pentane, 0.741/0.259, at 608.8 K stable, but there is a phase with the distance -0.084.

### M2 A phase with a density that means nothing

Multi-fluid equations have artefacts between gas and liquid: more maxima and minima of the pressure. A gas can be compressed
from zero density to its state without becoming unstable, and a liquid can be compressed further. The original also returns
phases for which neither is true. R134a and R143a, 0.84047/0.15953, at 306.898 K and 14.392 MPa: a "vapour" of 6282 mol/m3.
Isobutane and helium of GERG-2008, 0.782906/0.217094, at 1.021 MPa and Q = 0.356: a "liquid" of 4037 mol/m3 at 306.03 K.
CoolPropSharp finds a liquid of 9374 mol/m3 at 304.12 K.

In the cold this also concerns heavy components that separate from helium. Helium with 2.7557e-5 of n-nonane at 61 K and
13862.68 Pa: the original returns a "liquid" of pure n-nonane with 5773.45 mol/m3. Its own derivative of the pressure by the
density is -3.5e6 J/mol there, so this liquid would collapse. The real liquid of the equation has 7332.57 mol/m3, which is 4.04 times the
reducing density. CoolPropSharp returns it. The same holds for helium and n-decane of GERG-2008, 0.759674/0.240326, at 73.6238 K
and 11359460 Pa: 5143.47 mol/m3 in the original, here 6622.57 mol/m3. Test: `Defect_M2_A_liquid_that_would_collapse_...`.

The slope of the phase boundary is wrong together with the pressure. SRK, helium and R123, 0.678873/0.321127, at 97.5689 K and Q = 1:
the original has -4.67e-5 Pa, 2068 mol/m3 and a slope of 2.07e-3 Pa/K. CoolPropSharp has 2.634e-7 Pa and 1.2207e-7 Pa/K, which is the
difference of its pressures. At 140 K, where both have 0.16020 Pa, this is the pressure of pure R123 divided by its share.

If there is little liquid, only the energies show this. Ethane and hydrogen, 0.027109/0.972891, at 61 K and 19595.512 Pa: density and
quality agree to 1e-6, but the enthalpy is 1494.786 J/mol in the original and 1496.924 here. The difference is that between two
densities of liquid ethane. At 22459.4 mol/m3 the pressure falls when the density rises, and the Gibbs energy is 4.7 J/mol higher than
at 22817.8 mol/m3, the stable one that CoolPropSharp uses. At 91 K the original has 2180.920 J/mol, here 2189.239. From 92 to 95 K both
agree, and rise by 24 J/mol per kelvin, which fits the value here.

### M3 Points that are not critical

A critical point has two conditions. The original tests the second one with a direction whose last element is set to one.
If this element should be zero, the condition seems to be satisfied. R41 and R14, 0.7112/0.2888: the original adds a second
stable critical point at 265.6287 K and 2.47924 MPa. But on the phase envelope at this temperature, the densities of both
phases differ by more than a factor of 1.6.

### M4 Critical point of a mixture with traces

The critical point of a natural gas with traces is not exact. Methane 0.95123 with nitrogen, carbon
dioxide and seven alkanes: the original has 200.0427 K, CoolPropSharp has 199.9484 K and 5.35435 MPa. On the phase envelope,
which does not use this condition, dew points and bubble points meet at our temperature within 0.01 %.

### M6 The names of liquid and vapour

With temperature and pressure, the original calls the phase with more molecules per volume the liquid. In methane and
n-decane, 0.6/0.4, at 300 K compressed methane has more molecules per volume than liquid decane, but less mass. So the
quality of the original rises with pressure, from 0.269 at 14.06 MPa to 0.9948 at 22.8 MPa, while the vapour disappears. At
22.94917 MPa it returns the same mixture for a quality of 0. In CoolPropSharp, the phase with the higher density in kg/m3 is
always the liquid, and the quality falls steadily to 0. The states are the same, only the names are exchanged.

A mixture can have the same quality twice, with a vapour and, in the cold, with a second liquid in its place. SRK, R152A and
nitrogen 0.8091/0.1909, at 2703881.09 Pa and Q = 0.06702157: the original returns 108.631 K with two liquids. But asked with
this temperature and pressure, it says that Q is 0.932978. CoolPropSharp returns the state with a vapour, 123.949 K.

### M7 Two phases that are not in equilibrium

If the search for a state with a quality between 0 and 1 fails, the original returns the result of another method, which does
not satisfy the equations (section 7 of `docs/behaviour/08-mixtures-gerg.md`). Ethane and water, 0.7342941/0.2657059, at
254.31307 K and Q = 0.99891: 523.607 Pa, here 523.307 Pa. The value of the original belongs to 254.3198 K. In other cases the
phases do not add up to the mixture.

Bubble points can be wrong for the same reason. Hydrogen and helium, 0.15315/0.84685, at 962073.587 Pa and Q = 0: 11.7375 K and
55.89 kg/m3 in the original. But with this temperature and pressure it calculates 47.39 kg/m3 and Q = 0.853 itself. At 0.8 and 2 MPa it
returns 59.7 and 93.5 K. CoolPropSharp returns 1.1987 K, and both programs find the first vapour there: a single phase at 1.1986 K, and
0.04 % of vapour at 1.1988 K. Both temperatures are far below the lowest one of the equations. Test:
`Defect_M7_The_first_vapour_appears_at_the_bubble_point`.

### M9 Two equal phases

Every phase is in equilibrium with itself, at any temperature. The original returns such solutions. Isopentane and helium,
0.136396/0.863604, at 3.0064 MPa and Q = 0: 796.318 K, where both phases have the composition of the mixture and
450.0098 mol/m3. n-Decane and hydrogen, 0.574593/0.425407, at 33079.4 Pa and Q = 0.1773: 3.4e24 K. CoolPropSharp refuses two
phases that differ by less than 0.1 %. If phases differ by d, their fugacities differ by about d^3, which is no longer
visible then.

### M10 A gas that is much too cold

Far below the freezing point, some equations have no liquid. That of water begins at 12 MPa at 230 K. So nothing
shows that a gas with much water is not stable there, and for a given enthalpy or entropy there are two states: this gas, and
a warmer one with liquid water. The original returns the first one that it finds. Helium and water of GERG-2008,
0.63346/0.36654, with the enthalpy -5300.2 J/mol at 25604.9 Pa: 89.9 K, here 312.0 K. Proof: condensation gives heat, so the
state with a liquid is the warmer one. At 240 K, where the equation has a liquid, the gas is not stable. If the *temperature*
is given, CoolPropSharp has no better answer than the original, see section 5.

### M13 A state with another enthalpy

To find a mixture from enthalpy and entropy, the original varies the temperature. For each one it searches the state with the
entropy, until the enthalpy is right. That state can jump from one temperature to the next. The original takes such a jump
for the solution and does not compare the enthalpy at the end. R433B.mix with 33.26292 J/(mol K) shows it: for 5700, 5772.5
and 5900 J/mol the original always returns 190.4327 K. With this temperature and pressure it calculates 4979.18 J/mol itself.
CoolPropSharp returns 243.4194 K for 5771.9745 J/mol, and the original confirms enthalpy and entropy there.

### 09-B1 Grids: cells with points of a liquid and of a gas

BICUBIC and TTSE interpolate between the points of a grid. If the saturation curve passes through a cell, some of its points
belong to the liquid and others to the gas, and a value in between means nothing. The original tries to avoid this for
temperature and pressure, but not everywhere:

| Inputs | Original | Equations |
|---|---|---|
| BICUBIC, water, 220184 Pa, 386.533 K | 52153 mol/m3 | 52643 mol/m3 |
| TTSE, water, 3530.34 Pa, 293.808 K | 1.448 mol/m3, a gas | 55399 mol/m3 |
| BICUBIC, n-propane, 1e6 Pa, 300.1023 K | -170.2 kg/m3 | 21.68 kg/m3 |

CoolPropSharp takes the nearest cell whose points all belong to the phase of the state, and refuses if there is none within
three steps of the grid. Above the critical pressure the points belong to both phases. In the same situation the original
sometimes leaves a point that TTSE could use, for the one before it, which makes the answer less exact: benzene at
9089.466 Pa and 284.8046 K with 100 x 80 points has 11363.4262 instead of 11363.4172 mol/m3, and here 11363.4169. Below the critical
pressure TTSE never uses the last row and column of its table either. R161, whose highest pressure is below the critical one, has
14077.7194 instead of 14078.439 mol/m3 at 4.9 MPa and 320 K, and here 14078.4287.

### 09-S1 Grids: the saturation temperature of blends

For blends the original does not even make the attempt described in 09-B1. BICUBIC, R410A at 1e5 Pa and 200 K: 42.99 mol/m3.
It is a liquid with 19511.5 mol/m3.

### 09-T1 Grids: the search from pressure with density, entropy or internal energy

The original looks for the cell along the row of the pressure, passing over holes, and does not check that the solution lies in
the cell. Its own table then has other properties at the state that it returns. Water at 35039.5 Pa from the entropy of
276.709 K gives -3042.8 K, and from the density -1.07e8 K. TTSE refuses many of these states with "Cannot find the x
solution". Often the search ends in the cell next to the right one. Then temperature and density are nearly right, but
derivatives and viscosity are not. Test: the state that was found is given back as pressure and enthalpy, and must have the
wanted property.

### 09-T2 Grids: the search from temperature with density or entropy

The same error along a column. The density of water at 280.685 K gives -1.3e9 Pa.

### 09-T3 and 09-B9 Grids: splined density

The curve for a small quality has the wrong slope at its end. Water at 1 MPa with the end quality 0.3: the derivative of the
density with respect to enthalpy is -0.1017 there, but that of the mixture that it has to join is -0.08462. The original also
returns the value of the state before, if it is asked again after an update (09-B9).

### 09-T4 Grids: ideal heat capacity and surface tension

Both belong to the state for which the source was used last, usually while the tables were calculated. Water vapour at 1e5 Pa
and 50000 J/mol: cp0 is 2390.33 J/(mol K). At its temperature the equation gives 34.46.

### 09-T6 TTSE: viscosity and conductivity

They are interpolated in the cell to the upper right of the nearest point, and the state may be outside of it. Water at
383.9894 K and 9.72227e8 Pa has no viscosity (NaN). Everywhere else the value is extrapolated. BICUBIC, which has the same
points, uses the right cell, and gives the values of CoolPropSharp.

### 09-T7 Grids: properties that depend on earlier questions

The expansion coefficients and the compressibility are right only if somebody has asked for the density of the state
before. Water with 51151.4215 J/mol at 41674073.97 Pa: 0, 0 and -infinity instead of 0.0063481 1/K, 4.0425e-8 1/Pa and 1.48292.
The comparison tool always asks for the density first.

### 09-T8 Grids: fluids without an equation for the conductivity

Propylene glycol and R1336mzz(E) have an equation for the viscosity only. In the original, dimethyl ether, hydrogen sulfide and krypton
are such fluids too, see section 6. The Prandtl number
of the original is then 0, and it refuses the viscosity of the saturated liquid and vapour, because it cannot calculate the
conductivity. CoolPropSharp returns the viscosity and refuses the Prandtl number, as both libraries do without tables.

### 09-T9 Grids: cubic fluids without tables

Tables begin at the saturated state of the lowest temperature. For SRK with methyl stearate, methyl oleate, methyl linoleate,
methyl linolenate and MD4M, and for PR with the first and the fourth of them, the curve of the vapour pressure ends before
that: at 254.3 instead of 232.5 K for methyl stearate. So neither library has tables. The original then does not even answer for
the critical temperature. CoolPropSharp calculates tables only when a state needs them, and refuses the states only.

### 09-T10 Grids: impossible properties next to the critical point

With small grids, the interpolated values there are too rough for derivatives. No stable fluid has a negative heat capacity,
but BICUBIC gives cp = -3320 J/(mol K) for 1-butene at 3755734 Pa and 415.43 K, with 100 x 80 points. TTSE of the same size gives 333.84
for carbon monoxide at 3069710 Pa and 131.833 K. 130.16 is right, and here it is 130.95. CoolPropSharp refuses heat capacities that are not positive
and everything calculated with them, also the expansion coefficient, a compressibility that is not positive, and also states
whose temperature or density would be negative. Even a positive value is often useless there: cp of paradeuterium at 1719543.7 Pa and 38.491 K, with 400 x 80 points, is
305.5 instead of 1856.8 J/(mol K) in both libraries.

### 09-T11 Grids: transport properties of fluids whose equation fails at some points

For a few refrigerants the search for the corresponding state fails now and then, for example for R22 at 196706 Pa and
428.5825 K ("Conformal state solver failed"). If this happens at a point of a table, the original stores infinity there. Everything
that is interpolated from it is lost: the conductivity is infinite and the Prandtl number 0. For the boiling liquid the original
refuses it with "kV is invalid". R22 as TTSE at 530.6131 Pa with Q = 0 should have 0.1506767 W/(m K), as its own equation says. Here it is 0.1503219, because the equation
is corrected (04-16.4).
CoolPropSharp solves these points (04-16.5), and its tables have no such holes.

### 09-T12 Grids: derivatives at the beginning of the saturation curve

Between the first two points of the saturation table the original refuses derivatives along the curve: "Invalid index (1) to
calc_first_saturation_deriv", or (0). R115 at 2208.1465 Pa with Q = 0: d(rho)/dT is -20.67813 mol/(m3 K) here and with the equation.

### 09-T13 Grids: derivatives of a boiling blend given with its temperature

The original remembers in which segment of the saturation table liquid and vapour were found. If the temperature of a blend is
given, these are the segments of two pressures, because bubble and dew point differ. But then it evaluates both at the mean
pressure, outside of the segments. So the same state has two different derivatives. R407C as BICUBIC with 100 x 80 points, at
339.1478832050574 K and 3604.9031464030295 mol/m3: the derivative of the density with respect to pressure at constant enthalpy is
0.00223350488 mol/(m3 Pa). If the pressure and the quality of this state are given instead, the original has 0.00223392201, as
CoolPropSharp has in both cases. Test: `SaturatedTableStateTests.The_derivative_of_a_boiling_blend_does_not_depend_on_the_inputs`.

### 05-S-1 Surfaces: the regions do not end at the saturation curve

SVDSBTL divides the range into regions. Their borders shall be the saturation curves, but the original replaces those by
splines through 64 points, or 96 for IAPWS-IF97. Next to the curve a state is then in the wrong region. Carbon dioxide at 6.6 MPa,
1 mK below the boiling temperature, with a grid of 80 x 240 x 16: the density is wrong by 64 %. CoolPropSharp uses the
saturation curves of the source, and the error is 0.013 %.

### 05-S-2 Surfaces: vapour at the pressure of the triple point

The original takes the coldest liquid for the border of the vapour there. IAPWS-IF97, water with 60 x 120 x 14, given by pressure and
temperature: at 796.68 Pa and 276.82 K, just before boiling, the density is 2438 instead of 999.92 kg/m3, and at 276.84 K it is 88.6. At
273.3 K there is none (NaN) from 620 to 634 Pa. With the usual size of the table the error is smaller, 0.2 % at 276.84 K.

### 05-S-3 Surfaces: thin vapour from temperature and density

These tables start at 1.01 times the vapour pressure of the lowest temperature, where no vapour exists. So water vapour from 275
to 310 K has NaN or -infinity, or a wrong pressure: 0.005 kg/m3 at 290 K has 668.93 Pa. CoolPropSharp starts at 0.99 times the
vapour pressure.

### 05-S-4 Surfaces: the vapour of blends

The original takes the vapour of a blend from the curve of the boiling liquid. R410A at 1e5 Pa with Q = 1: 221.4497 K and
4.10818 kg/m3. Its own equation gives 221.5276 K and 4.12358 kg/m3, as CoolPropSharp does. This concerns air, R404A, R407C, R410A
and R507A.

The same error changes answers from pressure with enthalpy. Air at 6362.0445 Pa and -866.67457 J/mol has the temperature 60.745657 K
here. The equation has the same one for this pressure and our quality of 0.02219, but its own search from these two inputs fails.

### 05-S-5 Surfaces: saturation above the critical point

The saturation curves are used beyond their end. n-Propane at 6e6 Pa with Q = 0.5 has a density of 5e203, although the critical
pressure is 4.25 MPa. Ethanol at 15682619 Pa with the entropy of 645 K gets -6.1e15 K. CoolPropSharp refuses the first and
finds the second.

### 05-S-7 Surfaces: air and IAPWS-IF97 from temperature and density

The original has no answer (NaN) for any state of air from temperature and density, not even at 300 K and 1.2 kg/m3, where its
equation gives 103304.775 Pa. CoolPropSharp has 103304.767 with a small table of 60 x 120 x 14. IAPWS-IF97 has no equation for
these two properties, so neither library has a table for a single phase. For a mixture of liquid and vapour none is needed, only the
saturation curve: CoolPropSharp answers, and the original refuses without a message.

### 05-S-8 Surfaces: SES36

The original calculates a density at 449.632 K and 2.79707 MPa, next to the critical point, and fails. After that it answers nothing
at all, not even for the critical temperature. CoolPropSharp has these tables, and they agree with the equation.

### 05-S-9 Surfaces: pressure of a liquid that almost boils

SVDSBTL contains the logarithm of the pressure. The first points of a table for temperature and density lie a thousandth of
its width inside the liquid. For a cold liquid the pressure there is already around 1e5 Pa, although it may boil at a few
pascal. The original continues the table to the saturation curve, and a finer table does not help. n-Undecane at 315.457346 K
and 723.215587 kg/m3 with 60 x 120 x 14: 93013 Pa instead of 199.48 Pa. With 723.2155854569 kg/m3 it still boils, at 197.94 Pa, in both
libraries. D6 at 277.276237 K and 991.1193813868 kg/m3: 12099 Pa
instead of 4.7 Pa. CoolPropSharp draws a straight line from the exact pressure of the boiling liquid to the first point.

## 2. States that the original does not find

In these cases the original gives an error. Each test takes a state, puts in two of its own properties and expects the
same state.

| Reference | Inputs | Example |
|---|---|---|
| 03-17.3 | Density and quality of a blend, and its splined density | Air, R404A, R407C, R410A, R507A, SES36 |
| 03-17.4 | Density with h, s or u of a boiling blend | the same |
| 03-17.8 | h,Q and s,Q as text, for example in `PropsSI` | Water, saturated vapour of 400 K |
| 03-20 | Saturated liquid of R410A from 344.11 to 344.15 K, and single states | R410A at 217.09 K and 27 MPa from density and enthalpy; n-decane at 685.09 K and fluorine at 151.635 K from enthalpy, next to its minimum; saturated liquid of SES36 at 449.64686504 K |
| 03-20 | Boiling points close to the critical one without superancillary functions | Cyclopropane at 5575954.36 Pa: 398.37396 K, the value with superancillary functions |
| 03-20 | Viscosity and conductivity of a mixture, which need every pure component at the same temperature and density. The original refuses with `p is not a valid number`, but finds the same component if the phase is imposed | Conductivity of argon and n-decane, 0.698503/0.301497, at 190.477 K and 5819.518 mol/m3 |
| 05-B1 | The output `rhomass_reducing`, which is listed but never works | Water: 322.0 kg/m3 |
| 05-B5 | T with h or u per kilogram, which works per mole | Water at 500 K |
| 07-B7c | Enthalpy and entropy at the ends of the range | 1073.1 K and 2e7 Pa; 273.16 K and 1e4 Pa; 273.155 K and 1e8 Pa |
| 07-B2 | Quality with the highest or lowest temperature. The original refuses the vapour pressures that it calculates itself, 22064000.0003 Pa and 611.21268 Pa | 647.096 K; 273.15 K |
| Critical point | Quality with the published critical temperature or pressure. For water and a few other fluids the saturation curve ends only a rounding error below the published critical point, for water at 647.0959999999873 K and 22063999.999997754 Pa. Up to 1e-12 of the value above the end, both mean the critical point here. For 55 other fluids, such as nitrogen, the curve ends further below. Their published critical temperature with a quality is still refused, as in the original. cp and the thermal conductivity are infinite at the critical point. The very large numbers that are returned for them have no meaning. The original does the same at the end of its curve. Test: `PureFluids/PublishedCriticalPointTests.cs` | Water at 647.096 K or 22.064 MPa with any quality: 322.000 kg/m3. IAPWS R2-83(1992) gives 322 kg/m3 |
| Ends of a liquid | Temperature at the end of the range of an incompressible liquid with a rounding error of up to 1e-9 K, and the vapour pressure at the first temperature of its data. Test: `Incompressible/LimitTests.cs` | HC50 at -50 + 273.15 K, which is 223.14999999999998: 1378.36 kg/m3, and the data sheet of Dynalene HC has 1378. T66 at 343.15 K: 10.8 Pa, and its manufacturer has 0.011 kPa at 70 degrees Celsius |

"R1233ZD(E)" is found like all other names in capital letters (01-B-4, `Data/FluidLibraryTests.cs`).

### 04-16.5 Viscosity and conductivity of dilute gases from corresponding states

For 18 fluids the original looks for a state of a reference fluid with the same compressibility factor and residual
Helmholtz energy. In a dilute gas these two conditions say the same, and often no state is found. The original then
refuses normal states, for example the saturated vapour of R141b between 0.50 and 0.76 times the critical temperature.

There, and only below 10 % of the critical density, CoolPropSharp uses the state at the same temperature and density
relative to the critical point, which is where the original starts its search. Proof: the viscosity must approach
that of zero density, which the original does give. For R141b at 0.7 times the critical temperature it differs from it
by 0.9 %. The density contributes less than 1 % in all these states.

Where the original finds a state, both libraries return the same value. Right beside the gap its solution can be
unrealistic: for the saturated vapour of R218 at 0.79 times the critical temperature the two ways differ by 12 %.

So the viscosity jumps where the gap ends. Vapour of R142b has 1.0455e-5 Pa s at 300.265 K and 15.942 kg/m3, in the gap, and
9.7996e-6 Pa s at 304.145 K and 17.834 kg/m3, where both libraries find a state. Tables of the kind SVDSBTL would spread such jumps
over the whole region. So the estimate is corrected there to meet the calculated values at the edge of the gap. The original draws
a straight line or repeats the last value, which is far off: for R141b at 1720.509 Pa and 293.725 K, with 60 x 120 points, its
conductivity is 0.01518 W/(m K). The equation gives 0.009594 and CoolPropSharp's table 0.009546.

In an extremely thin gas, several states fit equally well. For the saturated vapour of R12 at 0.5478194 Pa the
viscosities of the two libraries differ by 3e-6 for this reason. Neither is better, and at 0.5478 Pa the original finds
none.

The estimate for a mixture needs the values of the pure components, so it fails together with them. Example: conductivity of
R218 and R32, 0.639382/0.360618, at 625.98 K and 4.488 mol/m3. In the vapour of R457C at 597.8588601779303 K and
0.0015256598 mol/m3 the values of the original jump by 4e-9 when the temperature changes by 1e-13 of its value.

### 06-BUG-2 Pressures below 611.213 Pa

The model starts at 10 Pa. Above 273.16 K the original first asks IAPWS-IF97 for the density of liquid water, which is not
defined below 611.213 Pa, although the liquid is not needed there: the water boils. At 300 K, 300 Pa and a relative
humidity of 0.01 the humidity ratio is 0.0831172. The proof is the ideal gas: the mole fraction is 0.01 times the
saturation pressure of 3536.8 Pa, divided by 300 Pa. The same holds for the wet-bulb temperature, which the original does
not find at such pressures.

### 06-BUG-3 Entropy of cold compressed air

The original returns volume and enthalpy but no entropy, for example at 230 K and 10 MPa or 180 K and 5 MPa, for dry and
for moist air. The second point of its search for the volume of dry air is 1e-3 m3/mol away, which is several times
the volume itself. CoolPropSharp returns -1612.142 J/(kg K) for dry air at 230 K and 10 MPa. The proof is T ds = dh - v dp,
which the new values fulfil together with the enthalpy and volume of the same states.

### 06-BUG-6 Wet-bulb temperature at high pressure

The search of the original starts at 100 K, where the equation has no solution at these pressures. Its second search ends
1 K below the temperature of the air and misses all nearly saturated states. The expected values are solutions of the
equation of the original, found by bisection:

| T in K | p in MPa | Relative humidity | Original | CoolPropSharp |
|---|---|---|---|---|
| 300 | 10 | 0 | none | 299.422117 |
| 300 | 10 | 0.5 | none | 299.711385 |
| 260 | 2 | 0 | none | 259.825341 |
| 400 | 2 | 1 | none | 400 |
| 340 | 10 | 1 | none | 340 |

### 06-BUG-9 Relative humidity of saturated air

A rounding error can make the relative humidity larger than 1, and the original then refuses its own result. From 250 to
349.5 K at 101325 Pa in steps of 0.5 K, the humidity ratio of saturated air is refused in 43 of 200 cases. CoolPropSharp
returns 1 if the excess is smaller than 1e-9.

### 06-10.3 Endless search for dry air

The search of the original for the humidity ratio from temperature and entropy never ends for warm dry air, from about 400 K
upwards, and for some nearly dry air. It was stopped after 40 s. CoolPropSharp returns 0.

### 06-10.4 Solutions beyond the usual range, and several solutions

The original refuses many pairs that belong to a state, and that CoolPropSharp solves. In every case the result was
inserted, and it has both properties. The reasons:

* Between the ends of the range the property rises and falls again, such as the viscosity of saturated air, or the heat
  capacity of cold compressed air.
* The solution lies outside of the usual range: saturated air less than 1 K below the boiling temperature, or cold air at
  a pressure for which there is no gas at the lowest temperature.
* The humidity ratio of dry air from a property that has rounding errors.

### 07-A10.2 Temperature from density, enthalpy or entropy when the curve bends back

The original needs a change of sign between the lowest and the highest temperature of the data. Two things prevent it:

* Dilute brines and water are densest a little above their freezing point. With 6 % ethylene glycol (`MEG[0.06]`) at
  5 MPa, densities of 1000 and 1006 kg/m3 belong to 311.72 K and 289.51 K, but the original refuses them, because the
  density is lower at 373 K and also at 173 K, where the liquid would be frozen.
* The model corrects the enthalpy for pressure in a simple way. At very high pressure the enthalpy may therefore rise
  first and then fall. DowJ at 612.454 K and 137.47 MPa has 387962.56 J/kg, and the original refuses its own value. Air,
  which is in the list of liquids although it is a gas, does so already below 1 MPa.

Where the curve has one direction in the whole range of the liquid, and bends back at most where it would be frozen,
CoolPropSharp uses Newton's method, because there is only one solution. Otherwise it first searches the whole range of the
data in the same way as the original. If this gives no liquid, it searches from the freezing point up, on every part of the
curve that only rises or only falls. The proof for each state is
that the original returns the given value at the temperature that was found.

Sometimes two temperatures fit. If the original finds one of them, CoolPropSharp returns the same one. If the original
refuses, it returns the state that behaves as usual: its density falls when it is heated, or its enthalpy or entropy rises.

### 07-A10.3 Too few steps with the older fits

With `INCOMP_PREFER_CHEBYSHEV_CALORIC` switched off, the original stops the search for a density after ten steps. So
`MCA[0.15]` with 1135.735234 kg/m3 at 100 MPa fails, although the state exists. With the newer fits the same call returns
271.15 K. CoolPropSharp finds it with both.

### 08-14.2 Range of GERG-2004 and GERG-2008

The original also checks the temperature of states that are only tried on the way to a solution. Therefore, the search for
critical points stops with `Temperature [53.7931 K] is outside the GERG range`. CoolPropSharp checks the result only. (The
search itself belongs to the phase equilibria.) Test: `Mixtures/GergModelTests.cs`,
`Temperatures_outside_the_published_range_are_refused`.

### 09-2.4 An attraction that is almost zero

With the function of Twu, the attraction of a light gas far above its critical temperature becomes extremely small. The
original then returns NaN for h, s, u and heat capacities. SRK, helium (Twu, 0.4, 0.87, 1.9) and propane 0.5/0.5 at
100 mol/m3 has an enthalpy at 300 K, but none at 350, 400 and 450 K, although the pressure is right. CoolPropSharp gives a
smooth function.

### 09-2.7b No density where the attraction vanishes

Soave's function (1 + m (1 - sqrt(Tr)))^2 is zero at one temperature. Around it the polynomial for the density loses its
highest power, and rounding destroys the only root that has a meaning. SRK, oxygen at 1338.0292135723616 K and
110.11149 Pa: the original says "Cubic has 0 physical density roots". But the pressure rises from zero to infinity between
zero density and close packing, so a density always exists. The test checks all fluids around this temperature. SRK, R11 at
2485.9433 K and 42602.4075 Pa has 2.0608179 mol/m3. For this density the original returns the given pressure with 15 digits.

### 09-2.9d Density with enthalpy, entropy or internal energy

The original finds nearly no state below the critical temperature and ends with "calc_alpha0_deriv_nocache returned invalid
number". SRK, ammonia with 1736609.7225511349 J/kg and 0.002666768617667439 kg/m3 is at 317.505375 K. If the original is
asked with this temperature and the density, it returns the enthalpy.

### 09-2.9g Liquids from pressure and enthalpy, entropy or internal energy

The search of the original passes temperatures at which three densities have the pressure, and stops there: "Cubic has three
roots, but phase not imposed and guess density not provided". SRK, methyl stearate at 1460586.448 Pa and -3616.868 J/kg is at
630.8823 K. The original returns this temperature if a liquid is imposed.


### 09-B3 Uniform states without a boiling pressure

If the original finds no boiling pressure, it refuses temperature and pressure altogether, for example above the critical
temperature. Methane at 300 K and 1e5 Pa has 40.1646173 mol/m3, propane at 400 K and 1e6 Pa 322.2921 mol/m3. In both cases
the original returns the given pressure for this density.

### 09-P5 Liquid and vapour that exist

The original often reports "solution could not be found for TQ flash" for states that exist. This also happens for a
temperature with the density of a uniform gas, because it needs the boiling point first. Test:
`PcSaftMixtureFlashTests.Random_states_have_the_properties_that_were_asked_for`.

Sometimes it finds something that is no equilibrium. Bromobenzene at 4773795 Pa boils at 677.295 K. The original confirms it, because it
gives this pressure for this temperature. But from the pressure it returns 3.22 K with a quality of 0.8 and 8.04 K with a quality of 1.

### 10-1.3 The density of an imposed phase of a mixture

The original looks for a gas with a few steps from an estimate, and for a liquid with steps from three times the reducing
density. It often fails with `solver_rho_Tp was unable to find a solution` or `The molar density of -1873.388088 mol/m3 is
below the minimum`. Example: ethane and helium, 0.039818/0.960182, "liquid" at 60 K and 333395 Pa. Only one density exists,
665.155 mol/m3. The original confirms it: it gives this pressure for this temperature and density. Tests:
`Mixtures/IsothermTests.cs`.

### M5 Searches with two phases for GERG

With GERG, pressure or temperature together with an enthalpy or entropy fails in the original when the mixture has two phases,
because the triple pressure is infinite. All of these states are found here.

### M8 Existing states of two phases

The original refuses many states of two phases, for example with `solver_rho_Tp was unable to find a solution` or `HSU_P_flash
for mixture did not converge`. The states of CoolPropSharp have equal fugacities in the equation of the original, and no
better phase was found.

| Mixture | State | CoolPropSharp |
|---|---|---|
| Isohexane, methanol 0.108819/0.891181 | dew point at 397.0450 K | 781756.5 Pa |
| n-Nonane, water 0.684989/0.315011 | Q = 0.345525 at 399791.1 Pa | 473.7466 K |

### M15 The entropy of a mixture when a component is almost absent from one phase

In a cold liquid of heavy alkanes only 1e-18 of helium is dissolved. The original often returns a negative fraction instead,
probably the rounding error of a subtraction. The logarithm of a negative fraction does not exist, so `Smolar` fails with an
empty message, while density, enthalpy and quality are returned. Methane with helium, hydrogen, hydrogen sulfide and seven
alkanes at 10827.932 Pa (all fractions are in the test):

| Temperature | Fraction of helium in the liquid of the original | Its entropy |
|---|---|---|
| 258 K | -3.3e-15 | none |
| 258.5393 K | -5.4e-15 | none |
| 258.6 K | 8.2e-19 | 115.3423 J/(mol K) |
| 260 K | -2.2e-14 | none |
| 262 K | 8.7e-19 | 117.2154 J/(mol K) |

At 258.5393 K CoolPropSharp has 8.1e-19 and 115.2970 J/(mol K). Quality and density of both libraries agree there within
1e-12. The equation of the original gives the same entropy for the phases of CoolPropSharp, apart from its error 08-5, and
between two neighbouring temperatures the entropy rises by dh / T, as it must at constant pressure.

## 3. Decisions without influence on correct results

### Pure fluids and blends

* **Extreme densities.** More than 20 times the critical density is refused in every search. The densest known liquids
  have about 4 times. The original searches and ends with an error or an arbitrary number.
* **Extreme states from enthalpy and entropy.** A state with more than 100 times the highest pressure of the equation is
  refused. The original has no such limit: h = 1e6 J/mol with s = 10 J/(mol K) gives water of 130 GPa. This is not an
  error of the original, but the equation has no meaning there. The same limit holds for temperature with h, s or u.
* **Hot states from enthalpy and entropy** are accepted up to 1.01 times the highest temperature of the equation, as in the
  original. For water that is 2020 K. The message names this limit. Test: `PureFluids/PublishedCriticalPointTests.cs`.
* **Several solutions.** A cold liquid can have the same enthalpy and entropy, or density and pressure, at two
  temperatures; examples are water around 277 K and methanol far above its highest pressure. CoolPropSharp may then
  return the other solution. From pressure and density of cold water it returns the warmer one. The same holds for
  temperature with enthalpy or internal energy, which have a minimum on the way to high pressures. CoolPropSharp returns
  the solution with the lowest pressure: methanol at 966.4985 K and 81907.757 J/mol has 26.4 MPa here and 176.9 MPa in the
  original. Both have this enthalpy.
* **Simple saturation equations** (`SaturationAncillary`) are solved for the temperature. A pressure or density up to 1 %
  beyond the critical end of a fit belongs to the critical temperature here, because the published critical point seldom
  lies exactly on the fit. The original extrapolates the fit, mostly by a few hundredths of a kelvin.
* **Melting lines with gaps.** Where the parts of a melting line do not meet (heavy water, hydrogen), the nearest end is
  used instead of an error. Tests: `Saturation/MeltingLineTests.cs`.
* **Without superancillary functions**, saturation close to the critical point is found by the equal-area construction
  of Maxwell. The original fails or uses an approximation there. Within 0.02 K of the critical point an equation of state
  may have no equilibrium at all, because its own critical temperature is lower than the published one. There the two
  libraries differ by up to 3e-6 in pressure and 2 % in density, for example for 1,2-dichloroethane at 561.5967592 K.
  In a narrow band next to the critical point, within about 1e-7 of its temperature, CoolPropSharp refuses some states from
  pressure and an energy, for example MD2M at 1144024.0091 Pa and 100175.515227 J/mol. Within 2e-5 of the critical temperature
  enthalpy and density of a result may be wrong by about 3e-7: 1,2-dichloroethane at 5226827.30672257 Pa and
  9671.229059822437 J/mol gives a state with 9671.226912 J/mol and a density that is 2.3e-7 too high.
* **Fourth derivatives** of the association term (02-B5) and of one ideal-gas term (02-B6) are correct here. They
  only influence the path of an iteration. Tests: `Helmholtz/ResidualTermTests.cs` and `Helmholtz/IdealGasTermTests.cs`.
* **Fluids added by the user** are checked more strictly: a mistake in the data is an error with its place.
  A mistake in a formula for a transport property is reported when the property is first used.
* **Contributions to viscosity and conductivity.** Some fluids, such as water, have a model in one piece. The original
  then reports the total as one of the contributions, "critical" for the viscosity and "initial density" for the
  conductivity. CoolPropSharp says that there are no separate contributions.
* **Constants.** The conductivity of water and that of ammonia after Tufeu et al. use the exact pi. The original has it
  with ten digits, which changes the result by 1e-10.

### Humid air

* **Several solutions.** Viscosity, conductivity, Z, the heat capacities, the speed of sound and the isentropic exponent
  of humid air can have the same value at two temperatures or humidities. The searches go the same way as in the original
  and return the same solution, except in the cases of section 1 (06-BUG-4, 06-BUG-10, 06-10.4). For saturated air the
  solution can be the very end of the range that is searched. Then a rounding error decides which one the original
  returns: with a dew point of 197.47314623507103 K, 83135.16 Pa and a heat capacity of 1006.102144 J/(kg K) it is
  300.8332 K, but 197.475 K when the heat capacity is smaller by 1e-7 of its value. CoolPropSharp takes the end of the
  range. The wet bulb can have two temperatures close to 0 degrees Celsius, one with ice and one with water. Both
  libraries return the same one. The dry bulb of air with a known relative humidity can have two such temperatures, too,
  because saturated air contains suddenly less water when ice melts. They are about 0.01 K apart, and the libraries may
  return different ones: with 0.6241924915, 862577.766 Pa and `psi_w` = 4.5674610121e-4 the original returns 273.16268 K
  and CoolPropSharp 273.15242 K.
* **Supersaturated air from a search.** The humidity ratio is searched up to the largest possible one, as in the original.
  So the result can be air that contains more water than saturated air: at 298.15 K and 101325 Pa a wet-bulb temperature
  of 298.65 K leads to 0.0210178 in both libraries, while saturated air has 0.0201734. The original does not say so.
  `HumidAirState.IsSupersaturated` does, and the relative humidity of such a state is refused with a reason.
* **Exact derivatives.** Heat capacities, speed of sound and isentropic exponent of humid air are calculated from exact
  derivatives. The original takes finite differences, whose rounding errors grow with the volume: 1e-7 of the value at
  a few hundred pascal. Close to the greatest density of a gas its step of 0.001 K is too large: at 144.7304 K, 18.57895 Pa
  and a humidity ratio of 0.7982 the volumes agree within 1e-12, but `Cha` is 3191302 instead of 3122202 J/(kg K).
* **Enhancement factor.** Its equation is solved within rounding errors. The original stops when a step is smaller than
  1e-8, and does not take this step.
* **Influence of 02-7.3.** Humid air contains the third virial coefficients of air and water. Most of the remaining
  differences come from there. They are small at atmospheric pressure, around 1e-7 of the value at several MPa, and up to
  1e-4 for the heat capacity of cold air close to the greatest density of a gas (4.26 MPa and 136 K).
* **More inputs.** `psi_w` and `P_w` can be combined with every property that depends on the temperature, like `W` and
  `D`. The original refuses them without a known temperature, relative humidity, humidity ratio or dew point.
* **Dry air without a temperature.** A relative humidity of 0 together with `W`, `psi_w` or `P_w` of 0 says twice that the air is
  dry, and that is so at every temperature. Both libraries refuse it. The message here gives the reason. Test:
  `HumidAir/MessageTests.cs`.
* **Range of searches.** A temperature is always searched from 130 to 623.15 K. `CheckPropertyLimits` switches off only
  the check of given and returned values. The original also searches a wider range then.
* **Left out:** `HAProps`, which is deprecated and multiplies the isentropic exponent by 1000 (06-BUG-5); `HAHelp`;
  `cair_sat`; `HAProps_Aux`, whose compressibility of water is wrong (06-BUG-11); and the switches for other virial
  equations. `IceState` replaces `IceProps`.

### Incompressible liquids

* **Phase and quality.** The original refuses `Phase`, and returns infinity without an error for `Q`. CoolPropSharp
  says that the phase is liquid. The quality is 0 for a state that was given by temperature and `Q` = 0. Otherwise it is
  -1 in the text interface, as for every state of a single phase.
* **Missing concentration.** A brine without a concentration is refused in both libraries, with another message.
  `IncompressibleLiquid.CreateModel` refuses it at once, and `PropsSI` when a property of a state is asked for.

### Water with IAPWS-IF97

* **Imposed phase.** `T|liquid` or `T|gas` with IF97 selects the side within 3.3e-5 of the vapour pressure and has no
  effect elsewhere. In the original this works only in its low-level interface; `PropsSI` refuses it. For BOLLENGIER
  both libraries refuse it.
* **Density near the critical point (region 3).** The search takes one step more than that of the original, which stops
  when the pressure is right to 1e-14 times the square of the density in kg/m3. Closer than 0.1 K to the critical point
  the saturated densities of the original are right to about 1e-3 only. Properties that become infinite at this point
  magnify the difference:

  | State | Property | Original | CoolPropSharp |
  |---|---|---|---|
  | Saturated vapour, 647.0959 K | Conductivity in W/(m K) | 31.86 | 38.90 |
  | Saturated vapour, 647.0959 K | Heat capacity `Cpmass` in J/(kg K) | 3.65e9 | 5.50e9 |
  | 647.096 K, 22.064 MPa | Conductivity in W/(m K) | 36.9 | 54.9 |
  | 647.096 K, 22.064 MPa | Heat capacity `Cpmass` in J/(kg K) | 4.95e9 | 1.11e10 |

  The more exact density was found by bisection of the pressure, which needs no derivative. For the vapour at 647.0959 K
  it is 321.18816 kg/m3. The relative errors are:

  | State | Original | CoolPropSharp |
  |---|---|---|
  | Saturated vapour, 647.095 K | -4.2e-6 | -7.2e-9 |
  | Saturated vapour, 647.0959 K | -4.7e-4 | -1.0e-4 |
  | 647.0960014119 K, 22.064 MPa | -5.1e-5 | -4.7e-7 |
  | 647.0960021275 K, 22.064 MPa | -1.6e-5 | -4.1e-8 |
  | 647.096280032 K, 22.064 MPa | -3.1e-7 | 5e-12 |

  So closer than about 0.001 K the density of CoolPropSharp is not exact to all digits either, and conductivity and heat
  capacity there are only an order of magnitude in both libraries. At exactly 22.064 MPa the small error of the density
  also moves the borders of the mixture: with 4411 J/(kg K) the original has a mixture with a quality of 0.10, and
  CoolPropSharp a liquid 7e-5 K below the critical temperature. Tests: `Water97/RecordedWaterTests.cs`.
* **Mixtures from enthalpy and entropy** are found by a search instead of a table of 96 pressures. Both find the same
  mixtures, and the results agree better than 1e-9. Very close to the critical point the original stops a little
  earlier: its surface tension at 646.68 K differs by 3e-7.
* **Last digits.** A state with quality 0 or 1 has exactly the enthalpy and entropy of a saturated phase. When these
  numbers are given together with the pressure, their last digit decides between a mixture and a single phase beside it,
  whose temperature may differ by 0.02 K. This is so in both libraries.
* **Constants.** Both numbers for pi in the conductivity of water are the exact one. This changes nothing that can be
  seen in ten digits.

### Mixtures

* **Triple point with GERG.** The original reports a triple point of 0 K and an infinite triple pressure. The publication has
  none, and CoolPropSharp says so.
* **Absent component.** With a mole fraction of 0, the fugacity is 0 and the fugacity coefficient has its limit for an
  infinitely small amount. The chemical potential is minus infinity, and it is refused.
* **Fluid named twice.** `Methane[0.5]&CH4[0.5]` is refused with a message.
* **Values that are not finite.** At states where a mixture is extremely unstable, a fugacity can be larger than any number
  a computer can store. CoolPropSharp refuses it instead of returning infinity.
* **Name of an imposed phase.** With temperature and density, the original refuses the phases "supercritical",
  "supercritical_gas" and "critical_point" below a temperature that it does not calculate for mixtures. Here the imposed phase
  is only a name in this case, and the state is the same with every name.
* **Two phases imposed.** Together with a vapour quality, an imposed phase is ignored, as in the original. With other inputs,
  "twophase" is accepted where the mixture boils, and refused where it is uniform, as for pure fluids (03-12.1). The original
  refuses it with temperature and pressure, and finds only some of the other states.
* **Gas or liquid imposed** means a uniform mixture, even where it would rather split. With a density and an energy, the
  original usually finds no such state ("no T bracket found"). CoolPropSharp returns the one that has both properties.
* **Several states for the same input (M11).** A mixture can have the same enthalpy or internal energy at two pressures,
  because that of a liquid rises again when it is compressed. With one of them and a temperature, the state with the lowest
  pressure is returned. The original has one or the other. Methane and ethane 0.6/0.4 at 172.733 K and 7247.75 J/mol: 0.306
  MPa in both libraries, where the mixture boils. The liquid has this enthalpy again at 184.6 MPa. But for SRK, R12 and R125
  0.655356/0.344644, at 260.4029 K and 25830.739 J/mol the original returns 69.2 MPa, and CoolPropSharp 0.2745 MPa. Both pressures can be
  close to each other. R415B at 274.374212 K and 14088.42105 J/mol has just begun to boil at 313427.337 Pa, with
  Q = 5.8e-7, and is a liquid again at 313924.929 Pa, which the original returns.
* **Two temperatures in extreme cold.** Far below the freezing point of a component, its equation can have a liquid whose entropy
  falls when it is heated. Then a pressure and an entropy fit to two temperatures. CoolPropSharp returns the warmer one, because
  a negative heat capacity is impossible. Hydrogen with 0.074691 of carbon dioxide at 41765.4532 Pa and 64.2502868 J/(mol K) is at
  61 K in both libraries. At 27.958 K it has the same entropy, but at 40 K only 58.677. If there is no warmer state, the
  colder one is returned.
* **Two bubble points at one pressure (M14).** The pressure of the bubble points often has a maximum before the critical point.
  Just below it, a liquid that is heated boils, and behind the maximum the vapour condenses again. For a pressure and a quality
  below 0.5, the colder temperature is returned. The original mostly does the same, for example 560.649 K for SRK, R123 and D6
  0.57888/0.42112, at 2.909146 MPa and Q = 0, where the other one is 588.937 K. But for SRK, ethane and D6 0.1809/0.8191, at
  1.785689 MPa it returns 621.632 K, and CoolPropSharp 542.934 K.
* **Two dense phases (M12).** Two dense phases can satisfy the equations for a vapour quality. They are returned only if
  no real vapour with this quality is stable, and only up to the highest pressure of the mixture. The lighter phase then
  takes the place of the vapour. Ethane and argon of GERG-2008, 0.277829/0.722171, at 124.688 K and Q = 0.226684268 are
  two liquids at 1998790 Pa, and temperature and pressure lead to the same state in both libraries. For the temperature
  and the quality, the original returns 1385552 Pa, but there the quality of the stable phases is 0.706. The original
  has no limit of the pressure: a mixture of 19 gases of GERG-2008 at 300.952 K and Q = 0.16275 gets 368.8 MPa, although
  its highest pressure is 70 MPa. With temperature and pressure, both libraries return this state. Between the pressures of
  two such states, there can be a range with three phases, as for water, toluene and methanol with SRK,
  0.866684/0.071324/0.061992, at 347.7319 K. The search goes on behind it. Test:
  `Mixtures/Equilibrium/DifficultStatesTests.cs`.
* **Several stable critical points.** At one of them, liquid and vapour become identical. At others, two liquids do, often at
  a very high pressure or in the cold. Hydrogen sulfide and n-hexane, 0.4893/0.5107, have one at 475.3479 K and 6.53392 MPa,
  and one at 216.69 K. The critical temperature, pressure and density of CoolPropSharp are those of liquid and vapour: the
  first stable point on the spinodal, which begins at the limit of the gas. `FindCriticalPoints` returns all points. The
  original gives an error if it finds several stable ones. In this example it finds only the first, so its critical
  temperature is the same. Test: `Mixtures/Equilibrium/CriticalPointTests.cs`.
* **More than two phases** cannot be calculated. CoolPropSharp refuses such states, and the original usually returns two
  phases that are not stable (M1). This is not rare. Of random states between 80 and 400 K and between 0.01 and 20 MPa, it
  concerned 11 of 120 for methane, ethane and n-heptane, 44 of 120 for a gas of carbon dioxide, methane, nitrogen and
  hydrogen sulfide, and more than 100 of 120 for a mixture with water and n-decane.
* **Time of a search.** For two properties without temperature and pressure, for example density and enthalpy, the temperature
  is varied, and at each one a state is searched and tested for further phases. If there are more than two, this can take 1 to
  20 s for a single temperature of a mixture with more than ten components. So some searches take 10 to 30 s. For two gases
  of GERG-2008 with 17 components it takes 5 to 10 s, and the original gives an error after about 1 s.
* **No density at the given pressure.** Between two pressures, an equation may have neither a gas nor a liquid with the
  composition of the mixture. Its two phases still exist. The search starts them beside this gap and follows them into it.
* **A liquid that the equation does not have.** Far below its freezing point, a component can separate from a mixture as a
  liquid that its equation cannot describe. If the phases are not found, the message names this component. Methane, n-decane,
  argon, n-pentane and water, 0.9346636/0.0089124/0.0123967/0.0154424/0.0285849, at 135.3386 K and 1239517 Pa is refused. The
  two phases of the original are not stable there: a liquid with much water has the tangent plane distance -5.
  At some temperatures in this region the water-rich liquid barely exists, and small changes decide whether it is found.
  Then a state that was found from temperature and pressure may not be found again from other properties. Methane, water,
  argon, carbon dioxide and carbon monoxide, 0.838963/0.071107/0.050542/0.029977/0.009411, at 10465.0535 Pa has two phases
  at 183.6 K, but is refused at 183.9 K and for the entropy 102.447179 J/(mol K). The original returns a uniform gas of
  109.8917 K for it. That is not right either, because carbon dioxide and water have to separate from this gas.
* **Temperature of a boiling mixture in extreme cold.** For a given pressure and quality, a mixture can boil far below the lowest
  temperature of its equations, which is an average over the components. Such a state is returned if it passes all tests and no
  warmer one is found. n-Octane (SRK) and methane, 0.917782/0.082218, at 17676.7336 Pa and Q = 0: 94.279 K in both libraries,
  although the average is 206 K. Below a quarter of the average, stability cannot be tested any more: with the equation of the
  original, a thin gas of carbon dioxide and helium, 0.7203/0.2797, has an infinitely low Gibbs energy at 41.7 K. Such states
  are refused, and the message contains this limit.
* **Where the search for a temperature ends.** If neither the temperature nor the quality is given, states are searched down to
  0.7 times the lowest temperature of the mixture. The message of a refusal contains this limit. n-Octane, n-butane and
  n-decane, 0.94427/0.006956/0.048774, at 150.646 K can be found from temperature and pressure, but not from pressure and
  enthalpy, because the search ends at 151.99 K.
* **Two liquids with cold water.** Below about 277 K, water expands when it is cooled. So the density of two liquids has a maximum,
  and a given density can exist only in a few kelvins. The steps of the search are wider. n-Pentane and water of GERG-2008,
  0.157265/0.842735, at 234.0224 K and 611906 Pa is found from all pairs that contain temperature or pressure, but refused for
  density with enthalpy, density with entropy, and enthalpy with entropy.
* **Exactness of a state with a given quality.** The original sometimes ends the search a little too early. Helium and methane,
  0.629227/0.370773, with the Peng-Robinson variant of both fluids at 61 K and Q = 0.98564129952: it returns 94.326373 Pa, but
  for this pressure its own quality is 0.98564269. For our pressure, 94.326608 Pa, its quality is 0.98564129828. With the
  components in the other order it returns 94.326604 Pa.
* **Slope of the bubble or dew line.** The original ends its search when the fugacities are equal within about 1e-6. This
  hardly changes the pressure, but its slope. SRK, n-butane, nitrogen, isobutene and carbon dioxide,
  0.451789/0.317263/0.182737/0.048211, at 245.13509176 K and Q = 0: the original has 8232.4933 Pa/K. Its own pressures at two
  temperatures close to this one give 8232.5104 Pa/K, as CoolPropSharp does.
* **Points of a phase envelope.** They have other distances than those of the original, but lie on the same curve. The
  envelope tells whether it is closed. Between two points it does not interpolate, but solves the equations.
* **REFPROP mixture files.** They cannot be read. The original needs REFPROP for them.
* **Extreme densities.** More than 4.5 times the reducing density is refused, because the equations have no meaning there. Liquid
  alkanes far below their freezing points reach 4.05 times. With a limit of 5, the liquids of R404A and R507A at 86 K would be
  lost behind further artefacts of their equations.
  The original returns for example 36365 mol/m3 at 2880 MPa. Densities and pressures that are not positive are refused, too.
  With an imposed phase there is no limit for the density, as in the original.
* **Limits of temperature.** Like the original, GERG refuses a temperature because it is out of range (08-14.2). The DETAIL
  equation of AGA 8, which the original does not have, also refuses a pressure. For other mixtures, `MixtureOptions.CheckLimits`
  has no effect.

These defects of the original concern quantities that do not exist in CoolPropSharp:

* 08-14.3 (second derivative of n dTr/dni) and 08-14.5 (one derivative of fourth order): the derivatives by amounts are
  formed in another way, see `AmountDerivatives.cs`. All of them agree with finite differences
  (`Mixtures/PartialPropertiesTests.cs`).
* 08-14.4 (derivative of the reducing volume by beta): there is no such derivative. The reducing state does react to beta if
  two other components are absent (test `Defect_08_14_4_...`).
* 08-14.10 (terms with sinh and cosh in a mixture are scaled twice): each component keeps its own scale. GERG consists of such
  terms, and it agrees with the reference values of teqp.

### Low-level functions

* **Points of an ideal curve.** The original goes in equal steps in the diagram of temperature and pressure, and
  CoolPropSharp in that of temperature and density. The points are others, but lie on the same curve.
* **End of an ideal curve.** Both end at the boiling curve, at the lowest temperature and at 1000 times the critical pressure. The
  original also ends where the fluid freezes, or where its equation for freezing has no value, such as at 948 K for carbon
  dioxide. With a mixture it continues for some points as a liquid or gas that is not stable, and with Peng-Robinson down to 0 K.
  CoolPropSharp ends where a mixture separates, also above all critical temperatures: water and methane, 0.9/0.1, do not mix at
  666 K and 189 MPa. The curves of a pure GERG fluid are not limited to 60 K. They can go down to the lowest temperature of the
  saturation curve in the GERG data, about 0.3 times the critical temperature, or 0.37 times for water. The Joule inversion
  curve of R123 ends where it would turn by 90°, at 334 K and 782 MPa. The original stops shortly before, at 345 K,
  because it finds no density.
* **Replaced equations.** With `GeneralisedEquation`, liquid and vapour are in equilibrium in the new equation. In the original
  the vapour pressure remains that of the old one, see 09-2.10. For many fluids with an acentric factor above about 0.35, for
  example ethanol, R245fa and the long alkanes, the equation of Xiang and Deiters has two transitions one after the other, less
  than 1 % below its critical temperature. The stable liquid and vapour are returned, and their densities jump there. This belongs
  to the published equation. Pressure and temperature lead to the most stable of all phases, so the density jumps at both
  transitions, but only the one that goes on to the critical point counts as boiling. Helium has a negative heat capacity cv in
  this equation up to its critical temperature, so it is no stable fluid by the rule of 03-17.6. Pressure with temperature,
  enthalpy or entropy leads to these states all the same, and so does enthalpy with entropy if there is no stable state with the
  same values: 2.96447 K and 20141.65 Pa from -30.76892098915581 J/mol and -7.7668678267605 J/(mol K). Within 1e-9 of the critical
  temperature some of these inputs are refused. The original can replace the equation of
  a component in mixtures of the accurate equations. With SRK and Peng-Robinson the call has no effect, and GERG and PC-SAFT
  refuse it. CoolPropSharp can do it for `PureFluidModel` and `MultiFluidModel`. A `CubicModel` has `WithFluid` instead.

### Cubic equations

* **Saturation close to the critical point.** Pressure and density of a saturated phase come from two tables, which agree to
  about ten digits there. The original calculates Z from the pressure that belongs to the density, not from the pressure that
  it returns. Here, Z is always p / (rho R T). The largest difference that was seen is 1e-10.
* **Enthalpy with entropy** is found directly. The original needs seconds for a liquid.
* **Derivatives** of the Helmholtz energy by mole fractions treat all fractions as independent. The original has a second
  form in which the last one depends on the others. Properties do not depend on this choice.

### PC-SAFT

* **Two liquids.** A mixture can separate into two liquids. Like the original, CoolPropSharp then returns them as liquid and
  vapour. The lighter one takes the place of the vapour. If there is a real vapour too, it is preferred. Methane and
  n-heptane, 0.639421/0.360579, at 186.2045 K and Q = 0 have 5.740394 MPa in both libraries.
* **Substances without a liquid.** In the cold, the equation of some substances has no liquid at any pressure: 1-heptene at
  70 K, n-decane at 90 K, dimethyl sulfoxide at 131 K. There CoolPropSharp only calculates an imposed gas, and refuses
  to name the stable phase. So it does for a mixture in which such a component should condense. The original refuses 1-heptene
  at 70 K for a temperature and pressure, but returns the gas for a temperature and density. Tests:
  `PcSaft/PcSaftPureSubstanceTests.cs` and `PcSaftMixtureFlashTests.cs`.
* **Charge of a salt solution.** Neither library checks that the charges of the ions add up to zero.
* **More than two phases** cannot be calculated. CoolPropSharp refuses, and the original returns two that are not stable.
* **Close to the critical point of a mixture**, where densities and all ln(K) differ by less than 0.005, CoolPropSharp
  refuses liquid and vapour, because rounding errors would decide about them.
* **Range of water.** The correlation for the segment diameter holds up to 473.16 K, that for the permittivity up to
  443.15 K. The original applies the lower limit to all mixtures with water. CoolPropSharp applies it only if there are
  ions, because nothing else needs the permittivity.
* **Lowest temperature.** Without water, CoolPropSharp calculates from a tenth of the largest segment energy u/k on, for
  propane from 20.8 K. This is far below the freezing points. Still colder, the equation gives meaningless numbers.
* **Names of phases.** Like the original, CoolPropSharp calls a pure substance above its critical temperature supercritical,
  whatever the pressure. PC-SAFT has no critical point of a mixture at hand, so a uniform mixture is called a liquid if its
  molecules fill more than 13 % of the space, and otherwise a gas.
* **Names of substances** are found in any case, and also by CAS number. The original needs capital letters.
* **Range.** The original accepts a negative pressure and densities at which the molecules overlap. CoolPropSharp refuses
  both. Above the highest temperature of the original, CoolPropSharp still has values.
* **Mass quality** of a single phase is refused. The original returns 0.
* **Own substances** need positive parameters, a molar mass of up to 1 kg/mol for each segment and a segment diameter between 1 and
  100 angstrom. These limits only detect mistakes and wrong units. As in the original, a zero for the hydrogen bonds or the dipole
  means that there are none. An ion can have u = 0. The same substance twice in one text is an error, unless existing
  substances may be replaced. Tests: `PcSaft/PcSaftLibraryTests.cs`.

### Tables

**For all three kinds:**

* **Files.** The original writes every table below the home folder of the user, without being asked. CoolPropSharp keeps tables in
  memory, and writes them only if `Configuration.TableFolder` or an argument of `Create` names a folder. Its files have a format
  of their own with the version of the library, what the table was calculated from, and a checksum. If anything does not fit,
  the table is calculated again. A file that cannot be written does not matter, the table is only not kept. So the settings SAVE_RAW_TABLES, MAXIMUM_TABLE_DIRECTORY_SIZE_IN_GB, SVDSBTL_SAMPLING_THREADS
  and the two for the size of the cache of surfaces do not exist.
* **Refusals.** SVDSBTL of the original returns NaN where it has no value, and grids return infinite densities. CoolPropSharp
  refuses with a reason.
* **Constants and descriptions** are those of the source. The original refuses some of them for grids (acentric factor,
  reducing density, GWP and others), and the description of a fluid for BICUBIC, TTSE and `SVDSBTL&IF97`.
* **Vectorised calls** do not exist.

**Grids (BICUBIC, TTSE):**

* **Pressure from temperature and density or entropy next to the critical point.** The pressure hardly depends on the density there,
  so a cell can have a solution far from the right one. The search now compares with an estimate from the neighbouring columns. TTSE
  of 1-butene with 100 x 80 points at 419.973 K: 4.0277 MPa instead of 3.38 MPa; the equation has 4.0287 MPa and the original 4.73 MPa.
  The errors are not gone: see the table in `docs/GRID-SEARCH.md`. In 42000 random states of seven fluids within 3 % of the critical temperature
  and 40 % of the critical pressure, with 200 x 200 points and both methods, 1.7 % of the pressures changed. With BICUBIC nearly all of these became
  better. With TTSE 887 became better and 663 worse, by up to 4 %, and 291 instead of 311 are wrong by more than 5 %.
  With BICUBIC and 100 x 80 points a gas just below the critical pressure can still be wrong by 2 % in temperature, for example n-hexane at 3.01898 MPa and 2232.08 mol/m3 (517.8 K instead of 507.3 K). Use a finer grid there.
* **Next to the saturation curve and to the critical point** both libraries extrapolate from cells nearby, but not always from the
  same ones. CoolPropSharp takes the one that is best on average: for a gas a step in pressure counts 1.5 times as much as one in
  temperature or enthalpy, and for a cold liquid less. It refuses if none of the right phase is within three steps, one above the critical pressure, and 16 for a
  cold liquid whose pressure is lower than that of the cell. With pressure and temperature next to the critical point it refuses more
  often than the original, whose answer there has an error of 10 % and more. A finer grid helps.
* **Small tables less than a column from the critical temperature.** Which library is nearer to the equation there is chance. In
  random states of 14 fluids with 100 x 80 points, CoolPropSharp was clearly nearer in 1459 states of BICUBIC and the original
  in 24, for a gas at 80 to 93 % of the critical temperature. For TTSE and a gas at about 99 %, given by temperature and density, it was
  182 against 141. Three examples where the original is nearer, or as wrong:
  - TTSE, acetone at 503.717216 K and 2427.21888 mol/m3: 4.3739 MPa here, 4.3043 in the original, 4.2996 is right. But the table of the
    original has 2299 mol/m3 at its own answer, and the given density at ours. So its search did not find what it looked for.
  - BICUBIC, 1-butene at 3612895.93 Pa and 81.6752 J/(mol K). The curve passes through the cell of the state, and both libraries
    continue the formula of another cell. With 300 x 240 points our error is less than half as large.
  - BICUBIC, 1-butene at 4002479.93 Pa and 4509.846 mol/m3: 425.240 K here, 425.151 in the original, 419.242 is right.

  The pressure alone says little there. TTSE, air with 400 x 80 points at 132.5307 K and 10416.25 mol/m3: the original has 3768665 Pa,
  and 3770042 is right, but its state is a boiling fluid with 11078 mol/m3. CoolPropSharp has 4019429 Pa.
* **Derivatives in a cell with the saturation curve** can be wrong by 20 % and more, even if the state is right. BICUBIC, propane at
  358.8711 K and 2284.2993 mol/m3: 3477875 Pa is right to 0.03 %, but cp is 344.5 instead of 281.6 J/(mol K). The original has
  2966104 Pa and 496.2. Where both are right to 0.2 %, either can be nearer: BICUBIC with SRK, carbon dioxide with 375 x 80 points at
  5940458.34 Pa and 12145.8424 J/mol has a compressibility that is 0.17 % too large here and 0.07 % too small in the original.
* **Solutions outside the table** are refused. The density of a cold liquid hardly depends on its pressure. If a liquid is
  about to boil, and its density fits to 1e-4 or its entropy to 1e-3 J/(mol K), CoolPropSharp returns it at the boiling pressure.
* **Unstable solutions** are refused. From temperature with density or entropy, small tables sometimes lead to a liquid far below
  the pressure at which it boils, or to a gas far above it. If it is more than 10 %, CoolPropSharp looks for a formula that has the
  state on the right side of the curve, and refuses if there is none. TTSE for sulfur dioxide with 100 x 80 points at 430.1313 K and
  53.79624 J/(mol K) first led to 6.949 MPa, the original has 7.333, and 7.819 is right. The same holds for a gas whose pressure is
  more than 2 % too high if it is thinner than the saturated vapour. Below the critical temperature no gas exists above the critical
  pressure. Such a solution is never returned, no matter how close it is: BICUBIC for methane at 190.016279 K and 7611.25584 mol/m3 had
  4.611 MPa, the critical pressure is 4.599, and 4.516 is right. The grid has no better solution there, so it is refused. From
  pressure, CoolPropSharp refuses an enthalpy that is more than one step of the table beyond the curve, a liquid that is 2 % warmer
  than when it boils, and a gas that is 2 % colder. This makes the largest errors of saturated gases about five times smaller. Next to
  the curve the enthalpy must be near the saturated one, too: with SRK and 375 x 80 points a formula used far from its place had the
  density of boiling trans-2-butene at 427.304 K, but 4161 J/mol instead of 27177.
* **Cold liquids without points.** All liquid hydrogen lies in less than three columns of the usual table of enthalpy, and the first
  columns of carbon dioxide are frozen. CoolPropSharp then uses the table of temperature, and the saturation curve itself for a liquid that
  boils. Still, BICUBIC refuses about a quarter of the liquid states of hydrogen and 8 % of those of carbon dioxide that are given by
  pressure with density, entropy or energy. The original refuses 13 % and 9 %, but 97 % and 21 % of its answers are wrong by
  more than 1 %. A finer grid helps.
* **Hot gases beyond the table of enthalpy.** With some cubic equations this table ends at a much colder state than the table of
  temperature (09-2.9b). CoolPropSharp continues the search in the table of temperature. SRK, ammonia with the usual grid is found up to
  4054 K from every pair of inputs. The original refuses 239642.238 J/mol at 1196314.17 Pa with PR and TTSE, 375 x 80 points, but its own
  table has this enthalpy at our temperature, 3432.212 K.
* **Traces of vapour.** A quality below 1e-13 that follows from enthalpy, entropy or energy is taken as 0. The vapour of a cold heavy
  fluid is so thin that the rounding of the last digit would otherwise change the density. For PR and methyl palmitate at 226.6 K it
  was 10 %.
* **Formulas that bend back.** Next to the critical point, the temperature of some formulas falls with rising enthalpy. They have a
  wanted density or entropy twice, and the second solution can be far away. CoolPropSharp looks for another formula made for
  almost the same place, and refuses if there is none. TTSE of paradeuterium with 400 x 80 points at 1672965.25 Pa and
  24.8977814 J/(mol K) is such a state. The original answers with cp = -5697 J/(mol K).
* **Gas thinner than the table.** From temperature with density or entropy, a gas is refused if its pressure is below the lowest
  one of the table. The original gives -1.2e9 Pa for MD2M with PR and TTSE, 375 x 80 points, at 183.7725 K and -102.72559 J/(mol K).
  If it is less than 1 % below, the lowest pressure is returned: 6.1497e-7 Pa for BICUBIC and 1-butene, 100 x 80 points, at 89.0747 K
  and 8.2294e-10 mol/m3, where 6.0948e-7 is right. The original gives -6.46e8 Pa.
* **Viscosity and conductivity of a cold liquid** next to its boiling point. Where the curve passes through the cell, the original
  interpolates between a liquid and a gas. CoolPropSharp uses the liquid of the next higher pressure for the points that are gas.
  Where even that does not exist, because the liquid is almost frozen, it extrapolates by one step. For parahydrogen at 13.84 K, with
  400 x 80 points, the viscosity is then 14 % too low. If one step of the table is too large for that, it refuses: with 100 x 80 points
  the viscosity of hydrogen at 14 K would come from 22.6 and 29.3 K, and be 43 % wrong.
* **Impossible densities** are refused. Beside the saturation curve a liquid is warmer than the points of the formula that stands in
  for it, so its density must be lower. Next to the critical point some formulas swing to a much higher one: that of the next colder
  cell gives fluorine 34429 mol/m3 at 5230685 Pa and 144.33463 K, with 100 x 80 points, and 17986 is right. CoolPropSharp accepts up to
  10 % more than the highest density at these points, looks for another cell, and refuses if there is none.
* **Pressures without a saturated state** are left out of the saturation table. The vapour of air and R507A ends a few pascals below
  the critical pressure. There the liquid stands for both, because at the critical point they are the same.
* **Between the last two points of the saturation table** the values of both libraries are a few percent wrong. For air this begins at
  3.76 MPa and 132.27 K. BICUBIC, 132.36578 K and Q = 0: the libraries end the curve at different points, 132.6018 and 132.6125 K.
* **Blends colder than the first vapour of the table.** The table begins at one pressure, and the vapour of a blend has it at a higher
  temperature than the liquid. In between, CoolPropSharp returns liquids from temperature with density or entropy. The original
  refuses them: air with 400 x 80 points at 61.8333 K and 32768.87 mol/m3. A gas or a boiling fluid is refused by both.
* **Viscosity and conductivity** that are zero or negative are refused, and all properties of a uniform fluid for a mixture of
  liquid and vapour (05-B10).
* **Useless tables.** The heat capacity of some cubic fluids becomes enormous towards 15 times the critical temperature, where
  the table ends (09-2.9b). For SRK and D5 the last enthalpy is 6.3e8 J/mol. The usual 200 columns are 3.2e6 J/mol apart then, but
  the heat of vaporisation is below 1e5. All answers from enthalpy and pressure are nonsense in the original. CoolPropSharp
  refuses the table if one step is larger than 20 R Tc.
* **Size.** TABULAR_NX or TABULAR_NY of 1 or less means 200 in the original. CoolPropSharp refuses it.
* **Mixtures (09-T5)** are refused. Those of the original are not reliable: BICUBIC with methane and ethane, 0.6/0.4, gives
  usable gases, but it refuses 250 K and 1e7 Pa and all energies, and the first question with a quality ends the process. With PR
  the same mixture has 76.0 instead of 48.45 mol/m3 at 250 K and 1e5 Pa. Only R410A.mix worked where it was tried.

**Surfaces (SVDSBTL):**

* **05-S-6 Heat capacities.** The original never gives cp, cv or the Prandtl number. Next to the critical point no table is used,
  and there CoolPropSharp has them, together with everything else that the source knows.
* **Phases.** A uniform fluid has a phase and no quality. The original calls every phase "not imposed".
* **Thin gas from temperature and density.** Below the lowest pressure of the tables CoolPropSharp refuses it. Both libraries
  have no gas there if the pressure is given, but the original answers from the density: carbon dioxide at 221.6546 K and
  10.8564 kg/m3 has 446160 Pa instead of 427433.
* **On the saturation curve**, pressure and temperature do not determine the state. CoolPropSharp refuses them, as for the
  equations. An imposed phase is refused, too, and a critical box whose limits are in the wrong order.
* **Gaps between two regions.** At exactly the critical pressure no region applies, and the original returns NaN: carbon dioxide at
  7377298.373446752 Pa and 364.95384 K. For blends the regions beside the saturation curve do not touch each other close to the critical
  point: R410A at 4879410.864275727 Pa and 358694.9407622539 J/kg has 498.18 kg/m3 in the original, and 521.69 is right. CoolPropSharp
  uses the equations in these gaps.
* **IAPWS-IF97** has two more regions, from 0.9 to 0.999 times the critical pressure, because the saturation curve bends most there.
  The names "H2O" and "water" are accepted as well.

## 4. Errors of the original that are kept

These come from its data or are matters of judgement, so CoolPropSharp returns the same values.

### Pure fluids and blends

* The superancillary tables are inaccurate at extremely low vapour pressures. Compared with equal Gibbs energies, the
  pressure is wrong by a factor of 3000 to 8000 for propylene glycol at 213 K, by 24 to 31 % for methyl oleate at 253 K,
  9 % for methyl linoleate, 3 to 6 % for 1-butene, 0.14 % for isopentane at 112.65 K and 0.06 % for propane. Setting
  `PureFluidOptions.UseSuperancillaries` to false gives the values of the equation itself. For propylene glycol the
  pressure is still wrong by 0.8 % at 297 K, and its slope contradicts the equation of Clapeyron by 2.5 %.
* Without superancillaries the published triple-point pressure of methyl linoleate, 1.311e-6 Pa, belongs to 259.786 K by its
  equation, 0.21 K below the triple point.
* **Temperature with enthalpy, entropy or internal energy of a stretched liquid.** If only a stretched liquid has the two values, both
  libraries return it, although its pressure is below the boiling pressure or even negative: cyclohexane at 366.1635238589911 K and
  2179.922652477324 J/mol has -902927 Pa. With density and an energy such a state is refused (03-17.1).
* **Without superancillaries, just below the critical point.** Where the published critical pressure is lower than the boiling
  pressure of the equation, a gas between both is taken for a supercritical liquid: fluorine at 144.2696 K and 5.2058 MPa.
* **Derivatives of boiling blends** use the slope dp/dT of the equation of Clapeyron. That needs two phases of the same
  temperature and composition, which the six blends do not have. So the derivatives contradict the bubble and dew curves
  of the original itself. For boiling SES36 at 1e5 Pa, `d(P)/d(T)|sigma` is 3920 Pa/K, but between 100000 and 100010 Pa
  the temperature of the original rises by 0.0029094 K, which is 3437 Pa/K. The error of this slope at 1e6 Pa is 4 % for
  R407C, 2 to 3 % for air and less than 0.5 % for R404A, R410A and R507A. Other derivatives can be much worse: for the
  saturated vapour of SES36 at 279.325 K, `d(Smass)/d(T)|sigma` is 0.081 instead of 0.511 J/(kg K²). This concerns all
  derivatives along saturation, and those of a mixture of liquid and vapour including `Cvmass`. Properties that are not
  derivatives are not affected.
* **Blends just above the critical temperature of their equation.** Bubble and dew curves end a little higher, for air at
  132.6312 instead of 132.5306 K. In between, temperature with density, h, s or u gives a uniform fluid in both
  libraries, although it may boil there. All other inputs give the boiling fluid.
* **Blends just below the end of their curves.** Bubble and dew curve do not fit exactly to the equation there. A density
  outside of them can belong to an unstable fluid. With a temperature and this density, both libraries return it: SES36 at
  450.4008 K and 2847.25 mol/m3 has a negative (dp/drho). In CoolPropSharp the density with any other property and enthalpy with
  entropy lead to such a fluid, too. With temperature or pressure and an energy the original returns it, and CoolPropSharp
  refuses it (03-12.5): SES36 at 450.5552540618681 K and 320.4567152478105 J/(mol K), R410A at 344.424642593484 K and
  110.2321215813 J/(mol K). A little above the critical pressure two stable states can have the same values, and the libraries
  may choose differently: SES36 with 2853149.441583508 Pa and 84111.64221198893 J/mol has 2902.74 mol/m3 here and 2707.55
  mol/m3 in the original.
* Without a melting line, a liquid colder than the lowest temperature of the equation is accepted, from temperature or
  pressure with density down to half of the lowest temperature.
* The ideal-gas term of R123 uses a slightly different critical temperature than the rest of its equation (02-B9).
* **Viscosity of R22, R143a, cyclopentane and isopentane.** The models that the original chooses are much less accurate than others. Compared with the NIST Chemistry
  WebBook, the saturated liquid of R22 is 9 % too low at 180 K and 23 % at 315 K, and its vapour about 10 % too high. Liquid R143a is 44 % too low
  at 180 K and 9 % at 280 K. Compared with the newer models, the saturated liquid of cyclopentane is 52 % too low at 200 K and 21 % at 350 K,
  and that of isopentane 30 % at 200 K and 7 % at 350 K. `UseNewerTransportModels` has a better model for these three, but not for R22.
* **Small roundings in the data.** The reducing density of R507A is 4964.02965 instead of 4964 mol/m3, which makes the pressure of
  a liquid 1.6e-4 too low: at 250 K and 13000 mol/m3 it is 12.9139 MPa, and the check value of E. W. Lemmon (2003) is 12.916. We
  know that value from the program pychemqt. The molar mass of Air is 0.02896546 kg/mol. The publication of its equation (Lemmon
  et al., 2000) has 0.0289586, so that values per kilogram differ by 2.4e-4. For the conductivity next to the critical point,
  `q_D` is rounded: 1.35e9 instead of 1.3569e9 1/m (1 / 0.737 nm) for n-hexane, and 1.88e9 instead of 1.8868e9 for ethanol. This
  changes the peak of n-hexane by 0.5 % at most.

Settings of the original that have no meaning here do not exist: those for REFPROP, some for tables (see section 3), and
`HSU_D_TWOPHASE_EOS_POLISH` and `ENABLE_MELTING_CALORIC_HS`, which select calculation paths that the searches here do not
need.

### Humid air

* **06-BUG-1 Entropy of humid air.** The parts of an ideal gas are taken at the volume of dry air and at p / (R T) instead
  of the volume of the mixture. So T ds = dh - v dp does not hold. For a humidity ratio of 0.1 at 473.15 K the error in v
  is 0.015 % at atmospheric pressure and 1.9 % at 10 MPa. The published tables of ASHRAE RP-1485 have the same error:
  3630.2 J/(kg K) at 473.15 K, 1 MPa and a humidity ratio of 0.5, and both libraries return 3630.26.
* **06-BUG-7 Viscosity and conductivity of water vapour in the air** are taken at the boiling temperature and not at the
  temperature of the air. At 600 K, 1e5 Pa and a humidity ratio of 10 the viscosity is 1.307e-5 Pa s, less than that of
  both components (2.142e-5 for steam, 3.077e-5 for dry air). The effect is small for ordinary air. A better value would
  need another model, because water vapour of this pressure does not exist below the boiling temperature.
* **06-BUG-10, limits of the model.** Supersaturated air is accepted from temperature and humidity ratio, as long as it
  is a gas. The result is an extrapolation.

### Incompressible liquids

* **07-A10.5 Heat capacity of incompressible liquids.** It is the fitted value at every pressure. But the enthalpy of the
  same model contains a term -p T (d2v/dT2) in its slope. For `MEG[0.4]` at 300 K the heat capacity is 3546.73 J/(kg K),
  while the slope of the enthalpy is 3546.58 at 0.1 MPa, 3532.42 at 10 MPa and 3403.65 at 100 MPa. The project of the
  original knows this and prefers the fitted data. The derivatives of enthalpy and entropy with respect to temperature at
  constant pressure follow the heat capacity; all other derivatives agree with the enthalpy and entropy of the model.
* **Limits.** Outside of the range of the data a fit may be nonsense. The original extrapolates the heat capacity down or
  up to 293.15 K for the ten liquids in 07-A10.6. For the ice slurries this gives enthalpies such as -6.3e6 J/kg. Only
  differences between two states of the same liquid have a meaning there.
* **Accuracy of some fits.** A curve with three or four coefficients cannot follow every table of a maker. Density, heat capacity and
  conductivity of the liquids below agree well with these tables.
  * Viscosity of Therminol D-12 (`TD12`): 10 % too low at 80 C, 10 % too high at 200 C and 21 % at 230 C. A new fit of the same form
    is not better. The viscosity of Therminol 66, VP-1 and 72 differs by up to 8 %, that of Dynalene HC-40 and HC-50 by about
    9.5 %.
  * Vapour pressure of Dynalene HC-10 to HC-50 below 50 C: up to 21 % off. The printed values are irregular there, too.

### Water with IAPWS-IF97

* **07-B10.1** Up to 21.9 MPa, the entropy of a mixture from pressure and enthalpy, and the enthalpy from pressure and
  entropy, are not exactly those from pressure and quality. At 10 MPa and a quality of 0.5 the entropy is 4488.162
  instead of 4488.090 J/(kg K). The original is reproduced.
* **07-B10.2** The highest temperature is reported as 1073.15 K, although temperature and pressure are accepted up to
  2273.15 K and 50 MPa. In the same way, 611.657 Pa is reported as the lowest pressure, although 611.2126 Pa is
  accepted.
* From pressure or entropy with enthalpy, the state has the temperature of a published equation that is right to about
  0.025 K. So the enthalpy, reported in another unit, differs from the given one by up to that times cp. From enthalpy
  and entropy the largest difference found is equivalent to 0.032 K.

### Mixtures

* **Two gas constants.** The mixture has the gas constant of 2018, but the ideal part of each component has the older one it
  was published with. Therefore -s and (dg/dT)p differ by about 1e-6 of their value: -78.636625 and -78.636693 J/(mol K) for
  methane, ethane and propane, 0.7/0.2/0.1, at 300 K and 5 MPa. With `MixtureOptions.UseUniversalGasConstant = false` they
  agree. The default is that of the original.
  In a thin gas the excess volume shows mostly this difference, and it grows when the pressure falls. Nitrogen and oxygen,
  0.5/0.5, at 300 K have 11.114 cm3/mol at 1 kPa and -0.059 at 100 kPa. With `UseUniversalGasConstant = false` it is -0.171 and
  -0.172. GERG and cubic equations have only one gas constant.
* **Range of a mixture.** Its lowest and highest temperature and its highest pressure are averages over the components, which
  has no physical meaning.
* **Viscosity and thermal conductivity.** They are estimated from the pure components at the temperature and the density of
  the mixture, even where a component would be solid. The original calls this "highly approximate". At very low temperature
  some values are absurd: the original gives 1.5e13 Pa s for hydrogen sulfide and methane, 0.5/0.5, at 60 K and 15000 mol/m3.
  A better method is available with `MixtureOptions.UseNewerTransportModels`, see section 6.
  The estimate contains the corrections of the pure fluids (04-16). n-Pentane and n-hexane, 0.5/0.5, at 300 K and 1 MPa have 229.7
  instead of 196.0 uPa s, and R22 and R32, 0.5/0.5, at 300 K and 1e5 Pa have 12.22 instead of 12.69 mW/(m K). The better method has its own numbers
  for each fluid, so nothing changes there.
* **Data.** Four pairs with hydrogen are in the data file twice, with different parameters. The last record counts, as in the
  original. 31 of the 147 predefined mixtures of the original have no parameters for one of their pairs, and both libraries refuse them,
  unless an estimate is allowed. Section 6 lists more mixtures and estimates.

### Cubic equations

* **Triple point.** Cubic equations have none. The original gives 0 K, and 0.01 times the critical pressure as the triple
  point pressure. The latter has no meaning, but programs may read it.
* **Limits.** 0.3 times the lowest and 10 times the highest critical temperature, and 100 times the highest critical pressure,
  are conventions. The heat capacity of the ideal gas is often wrong long before 10 Tc, see 09-2.9b.
* **Soave's attraction above the temperature at which it vanishes** rises again, because it is a square. No real gas does this,
  but it belongs to the published equation.

### Tables

* **Grids are coarse.** They reach to 1.5 times the highest temperature of the equation. For helium there are 15 K between two
  columns at the usual size, so the whole liquid is between the first two. Next to the critical point the error can reach 30 %.
* **Pressure of a liquid just below the critical temperature,** from temperature with density or entropy. The density hardly depends on
  the pressure there, and the columns are up to a fifth of the critical temperature apart. For hydrogen with the usual grid, BICUBIC has
  pressures that are more than 10 % too high for 165 of 400 liquids from 0.93 to 0.9995 Tc and up to 50 % above the boiling pressure, at most
  by 59 %, and for neon for 88 of 400, at most by 27 %. They can even exceed the critical pressure. Without the correction beside the
  saturation curve (docs/GRID-SEARCH.md) that were 376 and 233. The original has errors of the same kind, but often smaller ones. Use the pressure
  instead of the temperature, or the equations.
* **Derivatives next to the saturation curve** follow from formulas that are used outside of their cell. With 200 x 200 points, half of
  the errors of BICUBIC for eight fluids are below 0.3 % and 90 % below 7 %, but next to the critical point some exceed 50 %, and in small tables they can be useless: for hydrogen with 400 x 80 points at
  1296658.33 Pa, 0.02 % above the critical pressure, and 492.38265 J/mol of internal energy, cp is 35 times too large. For
  liquid hydrogen with 400 x 80 points at 68955 Pa and -26.0824 J/mol of internal energy, the
  speed of sound is 2158 here and 1545 m/s in the original, but 1152 is right. Use the equations for such states, or a finer grid.
* **Frozen liquids.** Grids do not know the melting curve. From pressure and temperature, they continue the liquid a little below it.
  The equations refuse this: deuterium at 61280.66 Pa and 18.7961 K, 0.93 K below its melting point. Methane at 404391788.6 Pa and
  157.208 K melts at 171.302 K. TTSE with 122 x 80 points gives 33046.6 mol/m3 here and 33049.6 in the original, from another point.
* **Boiling blends from temperature** and quality, density or entropy. All tables mix the liquid and the vapour of this temperature,
  although the pressures of the two are not the same. The original equation refuses temperature with such a quality, and its
  answers from temperature and density are different. The error is small for R410A: at 250 K and 50 kg/m3 the quality is 0.26643
  instead of 0.26710. For air it is large at low temperatures: 0.194 instead of 0.263 at 73.096 K and 7.912 kg/m3. With the
  pressure instead of the temperature, there is no such error.
* **Vapour next to the saturation curve** has larger errors in surfaces, because there are no nodes within a thousandth of the
  width of a region. For carbon dioxide 1 mK above boiling, the density is wrong by 0.03 % at 1 MPa and 3.8 % at 6.6 MPa.
* **The conductivity next to the critical point** has a peak that no table of these sizes reproduces.
* **Viscosity and conductivity next to the critical point** can be wrong by more than 30 % in grids. Both are interpolated between the corners
  of a cell, and there one corner is almost a liquid and the next one almost a gas. BICUBIC, carbon dioxide with the usual grid at 305 K and
  7.5 MPa: the viscosity is 4.67e-5 Pa s in both libraries, and 2.716e-5 is right. The density is wrong there, too. From
  pressure and enthalpy the viscosity is 2.734e-5. CoolPropSharp does not refuse such values, because no simple rule finds them. In 19446 states of eleven
  fluids from 0.97 to 1.05 times the critical temperature, given by temperature and density, 1506 viscosities were wrong by more than 30 %. To refuse the viscosity
  wherever cp is refused would find 52 of them. To refuse it wherever the corners differ by more than a factor of 2 would find 1499, but would also refuse 6170 of the 15170
  values that are right to 10 %. Use pressure and enthalpy there, or the equations.

## 5. Suspected, not changed

These look like errors of the original, but the proof is incomplete. CoolPropSharp returns the same values as the
original. Each entry says what would prove it. Details are in the document and section of `docs/behaviour` that the
reference names.

* **04-16.3 Cut-off wave number `q_D`.** For fluids with corresponding states the original ignores this number in the
  data and uses 2e9 1/m. At 1.01 times the critical temperature and the critical density the number in the file would
  change the conductivity of R14 by +12.6 %, R13 by +4.9 %, R142b by -3.5 %, R218 by -14.6 % and RC318 by +6.5 %.
  The NIST Chemistry WebBook supports the number of the file for four of them. These are the deviations of saturated liquid and vapour:

  | Fluid | T in K | With 2e9 1/m | With the number of the file |
  |---|---|---|---|
  | R14 | 220 | -9.1 and -16.4 % | +1.4 and +2.7 % |
  | R142b | 390 | +1.5 and +6.0 % | +0.1 and +0.5 % |
  | R218 | 330 | +10.8 and +17.3 % | +6.1 and -1.3 % |
  | R13 | 300 | -8.3 and -13.1 % | -2.6 and -6.8 % |

  NISTIR 6650 also says that this number depends on the fluid. But RC318 is already 7.7 and 13.4 % too high, and the number of the file
  would make it higher. Proof: the table of Huber, Laesecke and Perkins (2003), which we did not read.
* **04-16.4 Molecule of R32.** As for R22 and R124 (section 1), the conductivity was published with fitted Lennard-Jones parameters, but
  estimates are used. Here the NIST Chemistry WebBook does not decide. With the estimates, saturated vapour deviates by -12.0, -1.0 and +5.4 % at
  180, 220 and 260 K, and with the fitted ones by -16.9, -6.6 and -0.3 %. So NIST seems to use another model. Proof: measured
  values of the dilute gas.
* **Conductivity of R152A.** The part that depends on the density is 3.6 % larger than that of the NIST Chemistry WebBook. Saturated liquid has
  164.57, 134.27, 109.27 and 87.35 mW/(m K) at 180, 230, 280 and 330 K, and NIST has 158.97, 129.99, 105.92 and 84.94. The ratio is
  that of 1.155 and 1.115, and 1.155 mW/(m K) is the reducing conductivity in the free program pychemqt. So one digit could be wrong,
  here or at NIST. Proof: the value in Krauss et al., Int. J. Thermophys. 17 (1996) 731, or measured values of the liquid.
* **04-16.8 Negative surface tension.** That of sulfur dioxide is -1.07e-3 N/m at 428 K, 2.6 K below its critical point.
  A few other fluids have the same problem about 100 times smaller. It can be a misprint in the data or a weakness of
  the fit. Proof: the table of Mulero et al. (2012).
* **06-OPEN-1 Factor 1.01325 in the Henry constant.** It looks like a conversion from atmosphere to bar that does not
  belong there. But the published table of the enhancement factor is only reproduced with it. The effect is about 3e-7 at
  atmospheric pressure. Proof: the release of IAPWS on Henry constants, or a measured solubility of air.
* **06-OPEN-2 Coefficient g00 of ice.** At the triple point the coefficients give a Gibbs energy of 0.61167 J/kg. The
  current release may have a slightly different one, with an effect of about 1e-4 J/kg. Proof: the check table of IAPWS
  R10-06.
* **07-A10.7 Conductivity of MMG.** With 30 % and below 186 K the fit gives negative values, -0.10 W/(m K) at 173.2 K. This is
  impossible, but the freezing curve in the data allows this state. CoolPropSharp refuses a viscosity or conductivity that is
  not positive, and the original returns it. Values just above this limit are doubtful too. Proof of the right values: the
  source, Melinder (2010). Test: `Incompressible/ConsistencyTests.cs`.
* **Mixtures with a component far below its triple point,** for example water below 235 K. The equation
  has no pure liquid water there (M10). It can still have a liquid of water with other dissolved components. CoolPropSharp looks for it, and then refuses a dew point at which it would separate.
  If there is no such liquid either, both libraries return a uniform gas at a given temperature, or ignore the water that
  would really separate as ice. The same happens with other components far below their triple point: ethane and hydrogen,
  0.199545/0.800455, at 44489.49279122409 Pa and 51.193 K is a uniform gas with 69.2957 J/(mol K) in both libraries. At 50 K and from 54 K
  on, both find two phases, with 38.9 J/(mol K) at 54 K. The entropy cannot fall when a stable mixture is heated, so this gas is not stable. From
  its entropy CoolPropSharp finds the warmer state, 125.091 K. What is missing is a condition that recognises such a gas and does not
  refuse a real one, for example by comparing the fugacity of the component with an estimated vapour pressure.
* **10-7.9 Start of the search for a supercritical liquid.** The original starts with an equation for the first component
  only. No wrong result was seen, and CoolPropSharp does not use a start value of this kind.
* **Conductivity of water at 60 K (M16).** In mixtures of helium and water, for example at 6446.45 mol/m3, the original has no value, because
  the equation of pure water divides zero by zero. Here water contributes 0. That is the limit: the original has 0 at
  100 K and 120 K, 7e-154 at 150 K and 1e-30 W/(m K) at 200 K. The equation has no meaning at these temperatures. The comparison
  accepts our value under the reference M16 only if the original fails for pure water at this temperature and density, has
  exactly 0 for it at 90 K, and the sum over the other components agrees.
* **PC-SAFT: 1,3-propylene oxide (503-30-0).** It boils at 285.65 K with the parameters in the data. Measured are 320.7 to 323.2
  K. Perhaps two digits are swapped: with an energy of 284.6 instead of 248.6 K it would boil at 320.97 K and have 880.7 kg/m3 at
  298.15 K. Proof: the table of Kleiner and Sadowski (2007).
* **PC-SAFT: ethyl methacrylate (97-63-2).** It boils at 356.51 K and has 1027 kg/m3 at 298.15 K. The boiling point is about 391.7
  K. The parameters of Esper et al. (2023) give 392.4 K and 908 kg/m3. No swap of two digits explains both errors. Proof: the
  publication that the parameters were taken from.
* **PC-SAFT: propyl formate and diethyl ether.** One number of each differs a little from the table in the program FeOs: 3.4269
  and 3.4296 angstrom for propyl formate, 219.15 and 219.53 K for diethyl ether. This changes the density of the first by 0.2 %
  and the boiling point of the second by 0.5 K. Measured values do not tell which one is a typing error. Proof: the table of Gross
  and Vrabec (2006).
* **Molar mass of acrylonitrile.** That of acrylonitrile in the data file is 0.053 kg/mol. The exact one is 0.05306
  kg/mol. It may have been rounded on purpose.

## 6. Additions

### Ammonia and water

The original has no parameters for ammonia with water and refuses the mixture. With its setting for unknown pairs it only
estimates. The bubble pressure is then typically wrong by 85 % with the linear rule, and by 150 % with that of Lorentz and
Berthelot. CoolPropSharp has two published equations. Which one is used depends on the other components:

| Mixture | Equation |
|---|---|
| Ammonia and water | `AmmoniaWaterModel`: R. Tillner-Roth and D. G. Friend (1998), recommended by IAPWS as G4-01(2001) |
| Ammonia, water and others | `MultiFluidModel` with the parameters of REFPROP 10, printed in EOS-CG-2021 (T. Neumann et al., 2023) |

Both were compared with measurements from the literature before the choice was made. These are the medians of the errors:

| Property | Points | Equation of 1998 | EOS-CG-2021 |
|---|---|---|---|
| Bubble pressure | 358 | 1.6 % | 5.9 % |
| Density of the liquid | 534 | 0.37 % | 0.20 % |
| Isobaric heat capacity | 48 | 3.5 % | 10.2 % |
| Speed of sound in the liquid | 49 | 6.8 % | 7.0 % |
| Heat of solution | 21 | 2.3 kJ/mol | 4.5 kJ/mol |

What to know when using them:

* **A third component changes the equation.** So the bubble pressure jumps even if there is almost nothing of it: by up to 9 %
  above 280 K, and by more in the cold, for example by 17 % at 250 K and by almost 50 % at 200 K. The third component needs
  parameters with ammonia and with water. Argon, nitrogen, hydrogen, carbon monoxide, methane, propane, butane, pentane, hexane
  and octane have both. All others, for example carbon dioxide, are refused as in the original, unless
  `MixtureOptions.EstimateForUnknownPairs` allows an estimate. A component with a fraction of exactly 0 in a fluid string is left out. In `Fluid.LoadMixture` it counts.
  `MultiFluidModel.Create` gives the second equation for ammonia and water alone, if results have to fit together.
* **A replaced fluid is respected.** With `Ammonia-SRK`, or after `CoolProp.AddFluids` has replaced one of the fluids, the first
  equation is not used, because it contains its own equations of ammonia and water. Another reference state makes no difference to
  the choice. The change of enthalpy and entropy that it causes in the pure fluid is added.
* **Pure ammonia differs a little.** The equation of 1998 was fitted together with an ammonia equation of 1993. Its vapour pressure
  is higher than that of the newer one, which is used for the fluid string `Ammonia`: by less than 0.1 % from 230 K to the
  critical point, and by 0.6 % at the triple point.
* **Range**: up to 40 MPa, and from the temperature at which the first solid forms to 700 K. `MinimumTemperature`,
  `MaximumTemperature` and `MaximumPressure` give these limits. As for other mixtures, a state outside is an extrapolation and
  not refused. The constants of the triple point are refused, because the average of the pure fluids would be up to 80 K too high.
* **Cold vapour**: below about 240 K, the first liquid to condense would be nearly pure water far below its freezing point. In
  reality this is ice, which the equation does not contain. Dew points and states with little liquid are mostly refused there. For
  the same reason a phase envelope starts at 1000 Pa or more.
* **Near the critical point** the density can be wrong by 7 to 17 %. In very dilute solutions of ammonia, the heat of solution is
  wrong by about 15 %.
* **Speed of sound and isochoric heat capacity** are less accurate than the rest. In the liquid, the speed of sound is too high by
  4 to 8 % with 27 % of ammonia, and too low by 6 to 17 % with 73 %. The only measurements of the isochoric heat capacity, for
  26 % of ammonia above 500 K, differ by typically 22 % from the equation of 1998 and by 28 % from the other one.
* **Viscosity and thermal conductivity** are described below under "Viscosity and thermal conductivity of mixtures". The surface
  tension of all mixtures with water is refused.

One exponent of EOS-CG-2021 is not certain: the seventh term has tau to the power of 4 in the publication, but 1 in a test of the
program teqp. The printed 4 fits measured bubble pressures above 500 K better. Below that the choice makes no visible difference.

Tests: `Mixtures/AmmoniaWater` contains all check values of G4-01(2001). `Mixtures/InteractionDataTests.cs` evaluates the printed
formula of EOS-CG-2021 independently.

### Viscosity, conductivity and surface tension of more pure fluids

The original has no viscosity for 50 fluids, no conductivity for 52 and no surface tension for 12 that CoolPropSharp now has. They
are used without any setting, because there is nothing that they replace.

| Source | What it adds |
|---|---|
| M. L. Huber, NISTIR 8209 (2018) | Viscosity of 48 fluids and conductivity of 47: hydrocarbons, siloxanes, refrigerants, perfluoroalkanes, methyl esters and small molecules, with neon for the viscosity only. Surface tension of vinyl chloride, dichloroethane, HFE143m, perfluorohexane, chlorine and methyl linolenate |
| S. G. Sotiriadou et al. (2025) | Acetone: viscosity and conductivity |
| M. J. Assael et al. (2026) | Neon: conductivity |
| R. A. Perkins and M. L. Huber (2011) | Methyl oleate and methyl linoleate: conductivity |
| R. A. Perkins and M. L. Huber (2020) | R1336mzz(Z): conductivity |
| R. Akasaka et al. (2023) | R1336mzz(E): viscosity |
| S. Iwasaki, C. Kondou and Y. Higashi (2020) | R1123, R1224yd(Z), R1233zd(E), R1243zf, R1336mzz(E), R1336mzz(Z): surface tension, fitted to measurements |

With `UseNewerTransportModels = true` these models also replace those of CoolProp:

* NISTIR 8209: viscosity of pentane, isopentane, cyclopentane and propylene; viscosity and conductivity of R143a, R218, R236ea,
  R236fa and RC318.
* Reference correlations: viscosity of ethanol (Sotiriadou et al., 2023), argon (Sotiriadou et al., 2025) and R134a (Velliadou et
  al., 2022). The conductivity of these fluids changes a little near the critical point, where it depends on the viscosity.

What to know when using them:

* **Accuracy.** Most models of the report predict the viscosity from that of nitrogen, propane or R134a, with a correction that was
  fitted to measurements. The report estimates the uncertainty of each fluid: 2 to 10 % for liquids with good measurements, 5 to 10 %
  for most gases, and 20 % or more where there were hardly any. The reference correlations are better. For methyl palmitate, methyl
  linolenate and methyl stearate, the conductivity is that of methyl oleate in relation to the critical point, as the report
  proposes. The surface tension of methyl linolenate is an estimate of the report. The authors call that of R1336mzz(E)
  provisional.
* **Another equation of state.** The method needs one, and for seven fluids the report used an equation that was not final: those of
  the siloxanes were only "for submission" in 2018, those of vinyl chloride and R1243zf unpublished, those of R1123 and R1224yd(Z)
  papers of conferences. CoolProp has the final ones of 2019 to 2025. The viscosity at the check state of the report then differs:
  MD3M by 2.8 %, D5 0.9 %, R1123 0.8 %, R1243zf 0.7 %, vinyl chloride 0.4 %, MD4M 0.3 %. The conductivity of R1224yd(Z) differs by
  0.9 %, because the heat capacity of the ideal gas is another one.
* **Gases.** The method compares a fluid with a state of the reference fluid that has the same compressibility factor and residual
  Helmholtz energy. In a gas these conditions say nearly the same, and their solution is arbitrary or does not exist. With it, the
  viscosity of isobutene vapour would be negative at 133 K, and that of diethyl ether would jump by 11 % at 365 K. The report says
  nothing about it. **Our rule**: up to 0.2 times the critical density the reference fluid is taken at the same distance from the
  critical point, from 0.5 times on the exact conditions count, and between both the results are blended. The two printed values for
  gaseous R1336mzz(E) are met exactly with this rule, and missed by 0.2 and 1.2 % with the exact conditions. The models of CoolProp
  do not follow this rule: see 04-16.5.
* **Vapour of MM and D5.** Their correction was fitted to liquids and is negative in the vapour. **Our rule**: below 0.1 times the
  critical density the viscosity is that of the dilute gas. That leaves out up to about 10 %, judged by MDM, MD2M, MD3M and MD4M. From
  there to the critical density, viscosity and conductivity are refused. Between the critical density and about twice that, the model
  of the report is used as it is, but the viscosity is probably too low, by up to a third: compared with the liquid, its part of the
  density falls much faster than that of MDM.
* **Close to the critical point.** The corresponding state of the reference fluid is often one where it would separate into liquid and
  vapour. It is accepted there, because the viscosity of the reference fluid is smooth in this narrow range. In cold liquids such a
  state is a wrong solution and is not accepted.
* **Very cold or compressed liquids.** The viscosity of the reference fluid becomes infinite at a certain density. **Our rule**: the
  viscosity is refused from 97 % of it, because beyond that it is arbitrary or negative. R134a reaches 96 % at its triple point.
  This concerns the boiling liquid of R1243zf (below 0.39 times the critical temperature), R245ca (0.50), R1224yd(Z) (0.42), R13I1
  (0.32), perfluorobutane (0.52), perfluoropentane (0.49), perfluorohexane (0.52) and 1-butene (0.25). Vinyl chloride, R143a,
  R1336mzz(Z), methyl oleate, isohexane, isopentane and propylene are refused only as cold liquids under high pressure. Above 100 MPa it
  also happens with other fluids. The conductivity is refused only where it needs the viscosity.
* **Values that are not positive.** An added model is refused where its formula gives zero or less, for example argon at the density
  of a solid. The models of CoolProp still return such values, as the original does.
* **Ethanol.** The published correlation divides by a number that is zero along a line through the vapour between about 0.96 times the
  critical temperature and the critical temperature. The density at which this happens is 0.29 times the critical one at 0.96 and falls
  to zero. The effect is below 0.3 % at a distance of 0.1 % from this density, 1 % at 0.01 %, and any value on the line itself.
* **Tables.** A table of the kind `SVDSBTL` contains viscosity and conductivity only if they are known in its whole range, so 17
  fluids have none for the viscosity and 4 none for the conductivity (MM, D5, perfluorobutane and perfluorohexane). With the newer
  models, pentane, isopentane and propylene also lose the viscosity, and R143a both. `BICUBIC` and `TTSE` refuse only the states
  concerned.
* **Neon next to the critical point.** The conductivity depends on the viscosity there. The authors used one that is not published.
  At 44.5 K and 450 kg/m3 we get 81.4 instead of 89.3 mW/(m K). Their other check values and tables are met.
* **Reference fluids** keep the models that the coefficients were fitted with: R134a that of 2003, nitrogen that of 2004. For the
  conductivity of propane the report used a reducing density of 220.478 kg/m3. The publication says 220.3, and that is still used
  for propane itself.
* **A fluid added or replaced with `CoolProp.AddFluids`** has only the models in its own data.

Krypton, dimethyl ether and hydrogen sulfide now have a conductivity, so 09-T8 shows with propylene glycol and R1336mzz(E) only.

Still without a model, because there is no free source with check values: conductivity of R1336mzz(E) and
propylene glycol, viscosity and conductivity of R113, R115, R21, R41, R1130(E), R1132(E), SES36, deuterium and the ortho and para
forms of hydrogen and deuterium other than parahydrogen. For R1233zd(E) the models of CoolProp remain in both cases: those of the report rest on
preliminary data, and their correction is negative in the vapour.

Tests: `Transport/AddedTransportTests.cs` with all check values, `AddedSurfaceTensionTests.cs`, `AddedModelsSweepTests.cs` (every
fluid along lines through vapour, liquid and supercritical states), `BlendedReferenceFluidTests.cs` (our rules, also next to the
critical point), `AddedCorrelationLimitsTests.cs` (states where a formula is delicate or has no meaning),
`ModelChoiceTests.cs` (which model is used), `Tables/Surfaces/SurfaceTransportTests.cs`.

### Viscosity and thermal conductivity of mixtures

For mixtures, the original only has a rough estimate from the pure fluids. CoolPropSharp also has a published method, which takes both
properties from the residual entropy: X. Yang et al., Int. J. Thermophys. 43 (2022) 183, for the viscosity, and Z. Li et al., Ind. Eng.
Chem. Res. 63 (2024) 18160, for the thermal conductivity.

| Mixture | Viscosity and conductivity |
|---|---|
| `MultiFluidModel` | the estimate of the original; the published method with `MixtureOptions.UseNewerTransportModels` |
| `GergModel` | the published method, because the original has nothing |
| `AmmoniaWaterModel` | the published method; for the conductivity of the liquid F. N. Shamsetdinov et al., Int. J. Refrig. 36 (2013) 1347 |
| cubic equations, PC-SAFT | refused as in the original: their densities and entropies of liquids are too rough for the method |

According to the publications, two thirds of the measured viscosities of mixtures are within 8 %, and of the conductivities within
4.6 %. For pairs of refrigerants the average deviation is mostly 2 to 5 %. The blends R410A, R407C, R404A and R507A also have correlations
of their own. These are the average deviations from them along the saturation curves, from 0.6 to 0.95 of the critical temperature, with
the largest in brackets:

| Property | Published method | Estimate of the original |
|---|---|---|
| Viscosity of the liquid | 4.2 % (12 %) | 6.5 % (22 %), and no value in 3 of 20 states |
| Viscosity of the vapour | 2.1 % (8 %) | 5.1 % (11 %) |
| Conductivity of the liquid | 3.3 % (8 %) | 19 % (130 %) |
| Conductivity of the vapour | 14 % (34 %) | 11 % (38 %) |

The last line says little, because the correlations of the blends have no enhancement near the critical point.

What to know when using them:

* **Boiling mixtures**: `Liquid` and `Vapour` of a state have both properties. The state as a whole has none, as in the original.
* **Nearly pure mixtures jump.** The method does not meet the correlations of the pure fluids. In saturated liquids the difference is 1 to
  10 % for most fluids, and up to 35 % for the viscosity of cold R143a. It was tried to scale each component to its own correlation at the
  same entropy. The liquid blends above then deviate by 29 % instead of 4 % for the viscosity and by 18 % instead of 3 % for the
  conductivity, because the correlations are used far outside their range. So this is not done.
* **Some mixtures are much worse**: 45 % on average for the viscosity of methanol with water, 41 % for acetone with water, 13 % for ethanol
  with water, 16 to 21 % for carbon dioxide or methane with decane. The viscosity of thin ammonia is 18 % too high, except in `AmmoniaWaterModel`.
* **Fluids without parameters are refused**, for example R1243zf, R1234ze(Z), R1336mzz(E), carbonyl sulfide and air. The message names the
  fluid. Many others work although the original has no correlation for them, for example carbon monoxide, neon and sulfur dioxide.
* **Dense states can be refused.** Beyond the measurements some of the published curves are wrong by a factor of 10. So a state is refused
  if a component was only measured at lower densities and contributes much. This concerns liquids with some percent of hydrogen or
  helium, and very cold liquids. For the viscosity, it also concerns liquids with oxygen, which was only fitted to gas, and with nitrous
  oxide, whose published curve falls in the liquid and becomes negative. So liquid air has a conductivity, but no viscosity. A negative
  value is never returned. The publications do not have these limits.
* **The enhancement near the critical point** uses the reducing point of the mixture instead of its critical point, whose search would
  take a thousand times longer. For a pure fluid both are the same.
* **Ammonia and water**: the viscosity of the liquid is right within 5 % up to a mole fraction of 0.1 of ammonia, but 9 to 15 % too low at
  0.21 (293 to 313 K, M. J. W. Frank et al., 1996). We know of no measurements with more ammonia. The conductivity of the liquid deviates
  by 2.8 % on average and by 10 % at most from the 320 measurements. It is refused outside their range, 278 to 356 K and up to 20.3 MPa,
  because the general method would be wrong by 43 % on average. That of the gas can be wrong by 15 %.

Three details of the conductivity are different from the publication:

* The authors took the conductivity of most dilute mixtures from REFPROP, and used a mixing rule only where that has no value. Here the rule
  of Mason and Saxena (1958) with the ratio of the viscosities is used for all. It meets the printed values of argon with neon, deuterium
  with helium and carbon dioxide with nitrogen within 0.8 %.
* Outside the stated range of a dilute gas, the relation of Eucken continues the polynomial, which can become negative there.
* The printed values of dense liquids have no enhancement, although the equations give up to 1.5 %, which are kept here.

All calculated viscosities in the publication are met with the printed density and entropy, and all conductivities of pure fluids inside
the stated ranges where they have no enhancement. With the equations of CoolProp at the printed pressure, small differences remain. Butane
with methane has a viscosity of 110.5 instead of 109.25 µPa·s, because the density is 510.2 instead of 506.2 kg/m³; GERG-2008 gives
510.3. Acetone with benzene, cyclohexane, heptane and sulfur dioxide differs by 0.2 to 1.5 %, because its parameters are others here.

Tests: `Mixtures/Transport`, and `Mixtures/AmmoniaWater/AmmoniaWaterTransportTests.cs`.

### Surface tension of mixtures

The original refuses the surface tension of every mixture. `MultiFluidModel` and `GergModel` now give it for a state of liquid and
vapour, also with a vapour quality of 0 or 1. It comes from the parachor model of A. Metallinou Log, V. Diky and M. L. Huber,
Int. J. Thermophys. 44 (2023) 110, with the fitted parameters of 154 pairs. Other pairs are predicted without a parameter.

* **Accuracy** as stated in the article: about 3 % for alkanes of similar size, naphthenes and aromatics, and mostly better than 5 %
  for halogenated hydrocarbons. It is much worse for molecules of very different size and near the critical point, even with a fitted
  parameter: 10 % on average for methane with pentane, 21 % for carbon dioxide with butane and 359 % for carbon dioxide with decane.
  A few parameters rest on very few measurements, for example those of hydrogen with argon, methane with butane and R22 with R115.
  Pairs without a parameter are a prediction that nobody tested.
* **Compared** with blends that also have a published curve of their own: the difference is less than 0.9 % (R410A), 1.4 % (R404A),
  1.3 % (R507A) and 2.8 % (R407C) up to 85 % of the critical temperature. Above, the relative difference grows, because the surface
  tension goes to zero: 9 % to 20 % at 97 %. The measured points of the article were not available for a comparison.
* **Parachor**: it is calculated from the surface tension and the densities of the pure component at the temperature of the mixture,
  at most 90 % of its critical temperature, and at least its triple point.
* **Refused**: a state of one phase; two liquids; a component without a surface tension curve, which the message names; and every
  mixture with water. The article found the model unsuitable for water with organic fluids and did not test water with others.
  So `AmmoniaWaterModel` has no surface tension either.
* `R410A` and the other blends that are treated as a pure fluid refuse a temperature with a quality between 0 and 1, as the original
  does. Only the critical temperature of R407C and SES36 is accepted. `R410A.mix` has no such limit.

Tests: `Mixtures/SurfaceTension/MixtureSurfaceTensionTests`.

### Newer refrigerant blends

`Fluid.PredefinedMixtureNames` has 36 blends of ASHRAE standard 34 in addition to the 147 of CoolProp: R427B, R457D, R477A/B, R478A to
R492A, R493A/B/C, R494A/B, R495A to R499A, R4101A, R4102A, R513B, R514A, R515A/B and R516A. The mass fractions are published by the
European FluoroCarbons Technical Committee (2025) and by ASHRAE (2023). They are converted to mole fractions with the molar masses of
the library. 11 of them need an estimate for a pair without parameters: R481A, R482A, R484A, R485A, R486A, R491A, R492A, R496A,
R497A, R498A and R4102A. R400 is missing because its composition is not fixed, R505 and R506 because R31 is not in the library.

All blends in the fact sheet of ASHRAE of August 2023 that can be calculated without an estimate were compared with its bubble and dew
temperatures at 101325 Pa. 56 of 74 agree within 0.65 K. The others are listed with their deviations in the test. The largest ones
concern the bubble temperature:

| Blend | Deviation | Contains |
|---|---|---|
| R480A | -10.3 K | CO2, R1234ze(E), R227ea |
| R445A | -8.7 K | CO2, R134a, R1234ze(E) |
| R470B, R470A | -5.6 K, -4.1 K | CO2 and five others |
| R479A, R474A | +3.7 K, +3.1 K | R1132(E), R1234yf |
| R478A, R463A | -2.1 K, -1.6 K | CO2 and others |

It is not known which side is right. ASHRAE gives calculated values as well. In its row of R466A the columns are mixed up.

Tests: `Mixtures/AshraeBlendTests`.

### An estimate for refrigerants with hydrocarbons

A mixture with a pair that has no parameters is still refused. The message now names `MixtureOptions.EstimateForUnknownPairs` and two of
its values. `InteractionEstimate.LemmonMcLinden` is new: E. W. Lemmon and M. O. McLinden (2001), printed as eq. (4) in
https://tsapps.nist.gov/publication/get_pdf.cfm?pub_id=831869. `MultiFluidModel.EstimatedPairs` and `BinaryInteraction.Estimate` tell
which parameters of a model are an estimate.

This is the average difference of the reducing temperature of equal amounts from that with fitted parameters:

| Kind of pair | Pairs | Lemmon and McLinden | Linear |
|---|---|---|---|
| Hydrocarbon and refrigerant | 79 | 1.7 % | 3.6 % |
| Two refrigerants | 103 | 0.9 % | 1.5 % |
| Carbon dioxide and any fluid | 41 | 2.0 % | 2.0 % |
| Two hydrocarbons | 115 | 1.8 % | 1.4 % |
| Others | 111 | 2.8 % | 2.6 % |

* **It needs dipole moments**, but only to decide which fluid is the first one in the formula. 93 fluids have one, from public sources
  that `data/mixtures/dipole-moments.json` names. Without one it is refused, for example for R218, R227EA, R236FA, R245fa and R1233zd(E).
  It is also refused if both moments are the same, such as those of two non-polar fluids. The publication does not say what to do then.
* **It is refused for very different fluids**, such as methane or nitrogen with most refrigerants. The formula is exponential in the
  ratio of the acentric factors and then gives a reducing temperature that is far too low, for example 0.54 times the mean critical
  temperature for nitrogen with R22. The limit is 0.9 times the mean for equal amounts. It is not in the publication. It excludes 98
  pairs that have fitted parameters, and the formula is wrong by more than 4 % for every one of them. The table is without them.
* **Blends**: for R446A and R482A the dew temperature is closer to that of ASHRAE (0.5 K and 0.0 K instead of 1.1 K and 0.5 K). For R484A
  the bubble temperature is worse (-5.1 K instead of -2.8 K). For R468A, B and C with R1132a it is 1 K to 3 K too low, and with the linear
  rule 2 K to 3 K too high.

Tests: `Mixtures/LemmonMcLindenRuleTests`, `Mixtures/AshraeBlendTests`.

### More pairs of fluids

These pairs are refused by the original and have published parameters here:

| Pairs | Source | Check |
|---|---|---|
| R1123 with R32, R1234yf and propane | R. Akasaka, S. Fukuda and Y. Higashi, ACS Omega 10 (2025) 4774 | printed pressures within 0.002 % |
| R1132a with R1234yf | M. O. McLinden et al., NIST IR 8570 (2025), table 4-3 | none printed |
| Ammonia with nitrogen, carbon monoxide, methane and hydrogen; sulfur dioxide with water, nitrogen and chlorine | T. Neumann et al., Int. J. Thermophys. 44 (2023) 178 (EOS-CG-2021) | none printed; same numbers in Clapeyron.jl |
| 139 pairs, most with methanol, ethanol, carbon dioxide, benzene or m-xylene | I. H. Bell and E. W. Lemmon, J. Chem. Eng. Data 61 (2016) 3752, second table of the supplement | 582 pairs that CoolProp has as well are the same there; for these none printed |

* Carbon monoxide with ammonia has three of the four parameters of nitrogen with ammonia. Both sources agree, but the second one was
  copied from the first, so a printing error in the article would not have been found.
* The article also lists 28 pairs with the linear rule or with 1 for all parameters. They are not in the data, because nobody fitted
  them. `EstimateForUnknownPairs` gives the same.
* With `MixtureOptions.UseNewerInteractions`, hydrogen with argon and with neon follows R. Beckmueller et al., Cryogenics 140 (2024)
  103817. All eight printed states are met within 0.0005 %. The default is still that of CoolProp, which has no fitted parameters for
  argon. Hydrogen with helium is left out: one of its four states is missed by 0.5 % in pressure, for an unknown reason.
* **The 139 pairs are less exact.** They belong to the second tier of the authors. The file has their median error for each pair
  (`median_error_percent`) and the number of measurements: it is at most 2 % for 41 pairs, 5 % for 59 and 10 % for all. 153 more pairs of
  known fluids are left out, because the error is larger than 10 % or there are less than five measurements. The new parameters also replace an estimate, if
  `EstimateForUnknownPairs` is set.
* None of the 26 pairs that 31 predefined blends lack is in this publication. They are still refused.
* With `MixtureOptions.UseNewerInteractions`, ten pairs follow EOS-CG-2021 (T. Neumann et al., Int. J. Thermophys. 44 (2023) 178): carbon
  dioxide with argon, carbon monoxide and sulfur dioxide; water with methane and hydrogen sulfide; sulfur dioxide with oxygen, methane
  and hydrogen chloride; argon with ammonia; chlorine with hydrogen chloride. The numbers are the same in Clapeyron.jl. They were not
  compared with measurements: the article has its test values only in a supplement that was not read.
* **Hydrogen with methane, nitrogen and carbon dioxide** has other parameters in R. Beckmueller et al., J. Phys. Chem. Ref. Data
  50 (2021) 013102, than in CoolProp. Each set belongs to other equations: the printed one belongs to the simple equations of GERG-2008 for the other gas, and
  gives all printed states within 5e-8 with these. CoolProp uses the reference equations, and EOS-CG-2021 prints CoolProp's parameters for
  them. So they are kept. At high density the two sets differ by up to 2.6 % in pressure and 5.6 % in speed of sound; they were not
  compared with measurements.

Tests: `Mixtures/AddedPairTests`, `Mixtures/NewerPairTests`, `Mixtures/HydrogenPairTests`.

### Mixtures: states next to the critical point

Between 0.95 and 0.9995 of the critical pressure, about 4 % of the bubble and dew points were refused although they exist (45 of
1200 with 15 blends, most often R455A, R454C and R407F). Two phases exist there in a range of a few millikelvin, and the usual
search ended at the other border or missed the range. If it finds nothing, two more ways are tried now: from the state on the
other border to the wanted quality, and from a state at 97 % or 85 % of the pressure or temperature along the line of constant
quality. All 1200 points are found, and so are the states with temperature and density, or density and enthalpy, that failed for
the same reason. In a second test with 5550 points of 37 mixtures, the only ones refused were 25 bubble points of hydrogen with
methane, which do not exist: the bubble line does not reach pressures that low. A result still has to fulfil the same conditions:
equal fugacities, densities that mean something, and no third phase that is more stable.

* Closer than 0.9995, about 4 to 10 % of the points up to a millionth below the critical point are still refused. Before, it was
  about a third.
* The ordinary way is unchanged. States of two phases at a given temperature and pressure are 1.1 to 1.6 times faster than before,
  and the bubble and dew points of R455A 1.5 to 1.8 times. Other times are the same within the scatter of the measurement.

Tests: `NearCriticalTests`, `DensityApproachTests`.

### Mixtures: more pairs of inputs

The original calculates a mixture only from temperature, pressure or density with some other properties. CoolPropSharp accepts any
two different ones of temperature, pressure, density, enthalpy, entropy, internal energy and one vapour quality. New are P+D, S+U,
H+U, and Q with D, H, S or U. For pure fluids only Q+U is new; S+U and H+U are still refused there. `CoolProp.PropsSI` takes the
pairs by name, for example `PropsSI("T", "D", 500, "Q", 0, "R454C.mix")`.

* **Several states.** Many saturated states share their quality and energy with a second or third one: of 529 random ones, 27 %
  with H, 24 % with U and 12 % with S, but below 1 % with D. As for pure fluids, this is an `AmbiguousStateException`. It names the
  temperature and pressure of each state. Give one of them instead.
* **P+D of cold mixtures with much water** can belong to two temperatures, because water is densest at 277 K. The warmer one is
  returned, as for pure water. S+U tells both apart.
* **S+U of a cold liquid hardly determines the pressure.** At constant internal energy, the entropy changes by (p/T)·dv, which is
  less than a rounding error there. Temperature and density are right, but a pressure of 1 bar can be wrong by some percent.
* **H+U is rarely unique**: 87 % of 849 random states had others with the same two energies, because p/rho = h - u says little
  about a liquid. An imposed phase selects among them, except for liquids. A gas above its critical temperature can be as dense as a
  liquid, and it is found with an imposed gas as well, from H+U and from S+U. If a thin gas has the same two values, the thin one is
  returned. Test: `DenseGasTests`. The search is slow, 0.4 s in the median and up to 17 s
  for a cold natural gas. In one of 849 cases, next to a critical point, a second state was not noticed; the returned one is right.
* **Time**: about 1 ms in the median for P+D and S+U. A quality with another property takes about 10 to 50 ms, because every solution is
  searched, and a mass quality up to twice as long. Some mixtures of a light gas with a heavy component take seconds, in the worst case
  found 17 s.
* **Mass quality.** It works with D, H, S and U also if the molar masses of liquid and vapour are very different, such as hydrogen with
  n-octane. Such a mixture with one mass quality can have a quite different molar one. In four random tests with 447 states of two or
  three components and mass qualities from 0.001 to 0.999, 8 of them were not found from D. This is seldom a weakness of the mass
  quality: in two more random tests with 988 states, 25 were not found from D, and 23 of these were not found with their molar quality
  either. Test: `MassQualityTests`.
* **States hidden behind one that cannot exist.** Two energies, or a temperature and an energy, often also belong to a density between gas and
  liquid. H+S with an imposed phase returned such states, some with a negative pressure, or found none, and T+H, T+S and T+U with a phase
  refused existing liquids. Now all solutions are looked at. H+S no longer calls a liquid a gas either, or a gas a liquid: if the state is of the
  other phase than the imposed one, it is refused, as T+H always did. 944 random states of several mixtures are all found again. The same
  holds for H+S of liquids that are mostly water below 277 K, and for boiling points of blends such as R507A with T+H.
  Still refused are a few states of H+S and S+U where a third phase is near, such as carbon dioxide with 10 % nitrogen from 193 to 217 K and
  7 to 9 MPa. H+S of cold water with a little of another fluid takes 3 to 19 s.

Round trips with random states of 28 mixtures (refrigerants, natural gases, mixtures with CO2, ammonia with water, GERG-2008
and cubic equations) had no wrong result and no refusal: 1083 states for P+D and S+U, and 529 for each pair with a quality.

Tests: `AdditionalInputsTests`, `InputPairTests`, `PureCubicStateTests`, `HiddenUniformStateTests`.

### Mixtures: reference states

`MixtureModel.WithReferenceState` returns the same mixture with another zero of enthalpy and entropy: `ReferenceState.Iir`,
`Ashrae`, `NormalBoilingPoint`, one of your own, or `Default`. It works for multi-fluid, GERG, cubic and ammonia-water models. For
the original, `set_reference_stateS` refuses mixtures with an error; only the zero of the pure fluids can be changed, which gives
the mixture no agreed value.

* **Every component gets the same change per kilogram.** So in J/kg the mixture, its liquid, its vapour and every other
  composition move by the same number, and all differences stay as they are. In J/mol the change is proportional to the molar mass,
  so it differs between liquid and vapour.
* **`WithComposition` keeps the change.** Balances between streams of different compositions stay right, but only the first
  composition has the agreed values. Do not mix models with different reference states in one balance.
* **`CoolProp.SetReferenceState("R454C.mix", "IIR")`** changes this one composition for the whole process, however it is written:
  by its name, or with its components in any order. "DEF" takes it back. A change of a pure fluid still acts on all mixtures that
  contain it. A pure fluid with the GERG equation, such as `GERG2008::Propane`, still cannot get another reference state.
* A mixture without a boiling liquid at the reference state is refused, for example natural gas at 0 °C. PC-SAFT models refuse it
  always, because they have no enthalpy.

Tests: `MixtureReferenceStateTests`.

### Spinodal of pure fluids

`PureFluidModel.SpinodalAt(temperature)` returns the two states at which a uniform vapour and a uniform liquid become unstable, like
LIQSPNDL and VAPSPNDL of REFPROP. For mixtures there is `MixtureModel.CalculateSpinodal`. The equations of state were not fitted to
such states, so different equations of a fluid can differ much there. Above the critical temperature there is no spinodal. Some
equations of blends that are treated like a pure fluid have no unstable range a few kelvin below it either, for example R407C at
357.75 K. That is refused with this reason.

Tests: `SpinodalTests`.

### Static dielectric constant

`Property.DielectricConstant`, or "dielectric_constant" in `CoolProp.PropsSI`, is the relative static permittivity. The original has none.

| Fluids | Source | Check |
|---|---|---|
| Helium, neon, argon, krypton, xenon, hydrogen, parahydrogen, nitrogen, oxygen, carbon dioxide, methane, ethylene, and the alkanes from ethane to decane with isobutane and isopentane | A. H. Harvey and E. W. Lemmon, Int. J. Thermophys. 26 (2005) 31 | none printed; the formulas were calculated a second time with another program |
| Water | IAPWS R8-97 | all ten values of its table 4 within 2e-5 from the printed density |

* **Mixtures** of the first group follow the rule of the same article. The authors made it for natural gas. A mixture with any other
  component is refused, also one with water: the authors expect further parameters for polar fluids.
* **Liquid and vapour** have one value each: ask for quality 0 or 1. In between it is refused. A quality that differs from 0 or 1 only by a
  rounding error counts as 0 or 1, as for the viscosity (04-1.3).
* **Range.** Water is refused below 238 K and above 1200 K. For the other fluids the range of their equation of state counts, except for
  helium below 50 K. One term of its equation was fitted to warm gas and grows with 1/T. For the saturated liquid it gives 1.057 at 4.2 K and
  1.078 at 2.2 K, but R. J. Donnelly and C. F. Barenghi (J. Phys. Chem. Ref. Data 27 (1998) 1217) recommend 1.0493 and 1.0576. The limit of 50 K is
  a choice of this library: above it, the term changes the dielectric constant by less than 0.001 up to 40000 mol/m3.
* Hydrogen sulfide, sulfur dioxide and sulfur hexafluoride (A. H. Harvey and R. D. Mountain, 2017) are missing, because the article could not be
  read. `CubicModel` ("SRK::", "PR::"), PC-SAFT, IF97, tables and incompressible liquids have no dielectric constant. A name such as "n-Propane-SRK"
  has one, from the density of the cubic equation, which is less exact: 1.527 instead of 1.590 at 330 K and 5 MPa.

Tests: `Dielectric/DielectricConstantTests`.

### Eleven more fluids

The original does not have these fluids. They are in the list of fluids and work like all others, also with the endings `-SRK` and
`-PengRobinson`, in tables, and with the reference states.

| Name | Other names | Publication | Range |
|---|---|---|---|
| `3-Methylpentane` | | K. Gao, J. Wu and E. W. Lemmon (2021) | 110 to 550 K, 1200 MPa |
| `22Dimethylbutane` | `2,2-Dimethylbutane`, `Neohexane` | the same | 174 to 575 K, 1000 MPa |
| `23Dimethylbutane` | `2,3-Dimethylbutane` | the same | 145 to 550 K, 1100 MPa |
| `n-Hexadecane` | `Hexadecane` | R. Romeo and E. W. Lemmon (2022) | 291 to 750 K, 50 MPa |
| `n-Docosane` | `Docosane` | the same | 317 to 800 K, 20 MPa |
| `1-Hexene` | `1Hexene` | B. Betken et al. (2023) | 133 to 535 K, 245 MPa |
| `Monoethanolamine` | `MEA`, `Ethanolamine` | supplement of EOS-CG-2021, T. Neumann et al. (2023) | 284 to 675 K, 9 MPa |
| `Diethanolamine` | `DEA` | the same | 302 to 740 K, 5 MPa |
| `Methyldiethanolamine` | `MDEA` | T. Neumann et al. (2022) | 252 to 750 K, 100 MPa |
| `NitrogenTrifluoride` | `NF3` | B. A. Younglove, NBS TN 1048 (1982) | 66 to 500 K, 50 MPa |
| `CarbonDioxide-2026` | `CO2-2026`, `R744-2026` | E. W. Lemmon, A. H. Harvey and R. Hellmann, NIST IR 8608 (2026) | 217 to 2000 K, 1000 MPa |

What to know when using them:

* **Check values.** The printed values are met within the last of five printed digits for the hexanes, within 2e-11 for methyl
  diethanolamine, and within 1.4e-6 for 1-hexene, whose coefficients are rounded. For nitrogen trifluoride the difference is at most
  4e-4. The boiling temperature at 1 atm is 0.03 K higher than in the report, which uses a separate equation for the vapour pressure.
  For n-hexadecane, n-docosane, monoethanolamine and diethanolamine no values are published. Their critical point and, for the two
  amines, the zero of enthalpy and entropy confirm the coefficients.
* **n-Hexadecane.** The manuscript of the authors prints two of the coefficients with a wrong digit. The right ones were found in the
  open source program pychemqt. Only with them does the equation have the critical point that the authors give. The version of the
  publisher was not available.
* **n-Docosane.** The publication prints a triple point of 587.6 K, which is a mistake. 317 K is the melting temperature in the NIST
  Chemistry WebBook, the average of many measurements, with an uncertainty of 1 K. The only triple-point temperature there is a single
  measurement of 315.2 K. The authors give an uncertainty of 5 % for the vapour pressure.
* **Nitrogen trifluoride.** Its equation loses its meaning at a lower density than others. In the liquid below 78 K it does not reach
  the 50 MPa that the report names as the limit, but for example 40 MPa at 74 K. Higher pressures are refused there.
* **Limits.** The highest temperature and pressure of n-hexadecane and n-docosane were chosen from the range of the measurements.
* **Carbon dioxide.** `CO2` still means the equation of R. Span and W. Wagner (1996). The two densities differ by less than 0.1 % up
  to 400 K and 200 MPa, and by up to 0.9 % at 1100 K. At 800 MPa and 1000 K it is 2 %. The new equation has no special
  terms for the critical region. It is a fluid of its own, so it cannot be a component of a mixture. Its CAS number has the ending
  `-2026`.
* **Mixtures** with these fluids are refused, because no parameters are known here.
* **Viscosity, conductivity and surface tension** of the three hexanes, n-docosane, monoethanolamine and diethanolamine are from
  NISTIR 8209. Viscosity and conductivity of the hexanes and of diethanolamine are refused in a part of the cold or strongly compressed
  liquid, for diethanolamine for example at 319 K and 3 MPa. There the reference fluid propane would be solid. The new equation of
  carbon dioxide uses the correlations of the old one. Its authors propose that for viscosity and conductivity. The other four fluids
  have none.

Tests: `PureFluids/AddedFluidValueTests.cs`, `PureFluids/AddedFluidConsistencyTests.cs` and `PureFluids/NitrogenTrifluorideTests.cs`,
which compares with the published form of the equation.

### Sublimation lines, more melting lines, and whether a substance is solid

The original has no sublimation lines. Here 17 fluids have one: ammonia, argon, carbon dioxide (both equations), carbon monoxide,
ethane, ethylene, heavy water, hydrogen sulfide, krypton, methane, methanol, neon, nitrogen, oxygen, water and xenon. Melting lines
were added for ammonia (up to 904 K), sulfur hexafluoride (up to 270 K) and xenon (up to 215 K).

```csharp
double dryIce = CoolProp.SublimationTemperature("CO2", 101325);   // 194.686 K
double pressure = CoolProp.SublimationPressure("Water", 260);     // 195.8 Pa
double melting = CoolProp.MeltingTemperature("Ammonia", 100e6);
bool solid = CoolProp.IsSolid("CO2", 190, 101325);                // true
```

`PureFluidModel` has the same questions as `SublimationTemperatureAt`, `SublimationPressureAt`, `HasSublimationLine` and `IsSolidAt`.

* **Sources.** Carbon dioxide: NIST IR 8608 (2026). Water: IAPWS R14-08(2011), as for ice in humid air. Heavy water: S. Herrig et al.
  (2018). All others: N. Fray and B. Schmitt (2009), from tables in later articles that repeat them. Where these tables differ, for
  xenon and nitrogen, the numbers that meet the triple point were taken. Melting: L. Haar and
  J. S. Gallagher (1977) and S. Ninet and F. Datchi (2008) for ammonia, A. H. Harvey (2017) for sulfur hexafluoride, R. D. Goodwin and
  L. A. Weber (1963) for xenon.
* **Step at the triple point.** The coefficients are those of the publications, so the lines do not end exactly at the triple-point
  pressure of the equation of state. The difference is below 0.003 % for carbon dioxide and water and for heavy water. It is -2.8 % for
  nitrogen, 1.8 % for ammonia, 1.6 % for methane, -0.7 % for methanol, 0.6 % for hydrogen sulfide, and below 0.5 % for the rest.
  Where a line ends just below the triple point of the fluid, its end is the answer for conditions in between.
* **Lowest temperature.** The lines of Fray and Schmitt are used down to about half of the triple-point temperature. This limit was
  chosen here.
* **The new melting lines do not limit states.** A liquid beyond them is still calculated, as in the original, with an equation that is
  not meant for it. `IsSolid` tells where that is so. The melting lines in the files of the original stay a limit, and those of
  nitrogen trifluoride and of the new equation of carbon dioxide are one too.
* **`IsSolid` refuses to guess.** If the line that decides is not known, it throws `PropertyNotAvailableException`, for example for
  R134a below its lowest temperature. Just above the triple point it assumes that a melting line rises by at least 1 MPa/K. The flattest
  known one has 1.6 MPa/K.

Tests: `Saturation/SublimationLineTests.cs` and `PureFluids/SolidLimitsTests.cs`.

### Standards for natural gas: AGA 8, EOS-LNG, heating values, supercompressibility

The original has none of these.

| Name | What it is | Source |
|---|---|---|
| `AGA8DETAIL::`, `Aga8DetailModel` | DETAIL equation of AGA Report No. 8, Part 1, from the composition; the 21 components of GERG-2008 | the programs of NIST, https://github.com/usnistgov/AGA8 |
| `AGA8GROSS::`, `Aga8GrossModel` | GROSS equation of the same report; also from heating value and relative density (method 1), or from relative density, nitrogen and carbon dioxide (method 2) | the same |
| `EOSLNG::`, `GergEdition.EosLng` | GERG-2008 with other parameters for methane with n-butane, isobutane, n-pentane and isopentane | M. Thol et al., J. Phys. Chem. Ref. Data 48 (2019) 033102 |
| `GasQuality`, `"HHVmolar"`, `"HHVmass"`, `"LHVmolar"`, `"LHVmass"` | Gross and net heating value, Wobbe index, relative density and compressibility factor at reference conditions, for the ideal and the real gas | enthalpies of formation in the files of the fluids, and of six more fluids from the NIST Chemistry WebBook |
| `Supercompressibility`, `"FPV"` | sqrt(Z_b / Z), where Z_b belongs to 60 °F and 14.73 psia | definition in the public documentation of REFPROP |

What to know when using them:

* **AGA 8 is only for gases.** Whether a mixture is a gas is found with GERG-2008. Liquids and states with two phases are refused.
  This takes most of the time: about 6 ms for 20 components, and once for each composition about 1.3 s for the critical point, if
  the gas is dense (a usual natural gas above about 8 MPa). For many natural gases, for example with traces of water, GERG-2008 finds
  no critical point. Then a dense state is expanded at the same temperature to see whether it boils. Cold gases with traces of water or
  heavy hydrocarbons can form a third phase; they are refused with the advice to impose the phase. Whoever knows that there is a gas imposes the phase, for example with
  `"T|gas"`. Then DETAIL is as fast as GERG-2008, and GROSS takes less than a microsecond.
* **Accuracy of DETAIL.** It gives the check values of NIST to 14 digits. The density of 200 natural gases from 270 to 350 K and 1 to
  10 MPa differs from GERG-2008 by a median of 0.02 %. Of these gases, those within the pipeline quality of AGA 8 have 99 % of the
  states within 0.1 % and all within 0.2 %. Random mixtures that fill the whole range of pipeline quality, from 263 to 338 K and up to
  12 MPa, have 94 % of the states within 0.1 %; the worst was 1.1 % away. For unusual gases it can be several percent (at most 4.7 %). `UncertaintyOfDensity` gives the published
  uncertainty: 0.1 % at usual conditions, up to 1 % at the highest pressures. `LimitsExceeded` tells which published range of
  compositions is left. A composition outside of them is not refused, as in AGA 8.
* **DETAIL refuses densities that are more than 10 % away from GERG-2008**, unless the phase is imposed or the limits are switched off.
  With 4 % of octane at 229.5 K and 19.5 MPa, for example, the equation has only two thirds of the density. Near a critical point, where
  the density is very sensitive, the state is accepted if the pressures agree within 1 %. The 10 % are a choice of this library, not
  part of AGA 8.
* **Accuracy of GROSS.** It has only density and compressibility factor, from 263.15 to 338.15 K and up to 12 MPa. For those
  of the 200 natural gases that have pipeline quality, 92 % of the states are within 0.1 % of GERG-2008, the worst 0.5 % away (270 K,
  10 MPa). Random mixtures of the whole accepted range are worse: without hydrogen 82 % are within 0.1 % and the worst 2.0 % away
  (267 K, 10.6 MPa, 14 % of carbon dioxide); with 10 % of hydrogen only 40 %, and the worst 2.4 %. Other compositions
  are refused, because hydrogen sulfide counts as a hydrocarbon: with 13 % of it, the density is wrong by 17 %.
* **Heating values are not the exact numbers of ISO 6976.** The enthalpies of formation are newer. Methane has 890.60 kJ/mol at
  25 °C; ISO 6976:1995 has 890.63 and newer tables 890.58. The natural gas in the example of the standard differs by 0.005 %. The 33
  fluids of the standard that were compared differ by less than 0.05 %, but ammonia by 0.1 % and carbonyl sulfide by 0.4 %. The
  influence of the combustion temperature is the same within 0.13 kJ/mol. The exception is n-butane at 0 °C, where the value
  of the standard does not fit to its own values at 15, 20 and 25 °C.
* **Heating values per mole and mass are those of the ideal gas**, as in the standard. The real gas differs by about 0.01 % or less.
  The names for `PropsSI` belong to 25 °C. Everything else, also values per volume, needs reference conditions and so `GasQuality`.
* **No heating value** is given where the products are not agreed (fluorine, chlorine, bromine, iodine, silicon, deuterium), where the
  library does not have a formula (orthohydrogen, parahydrogen, blends with one name), and where no enthalpy of formation was found:
  methyl esters, and propylene glycol, for which the WebBook lists three values that contradict each other.
* **FPV of dense mixtures.** The phase of a mixture is "liquid" whenever it is denser than about its critical point, also for natural gas
  in a pipeline. So FPV and the values of the real gas do not rely on this word: they expand the mixture at the same temperature and
  refuse it only if it boils. This takes 10 to 80 ms, but is skipped for thin gases.
* The five new names are not in `PropertyNames`, which lists the properties of a state.
* For EOS-LNG, the first density of table 16 is printed as 18.002169 mol/m³. It is in mol/dm³.

Tests: `Mixtures/Aga8` (the check values of NIST, all 210 pairs of components, 23 natural gases), `Mixtures/EosLngTests.cs` (the 12
states of the publication), `Combustion/GasQualityTests.cs` (table 3 and the example of ISO 6976:1995).

### Properties that follow from the equations of state

REFPROP and other programs have outputs that CoolProp lacks although its equations contain them. They are now properties like all others:
`state[Property.JouleThomsonCoefficient]`, or `CoolProp.PropsSI("joule_thomson_coefficient", ...)`. `PropertyNames` lists them
too, so it is longer than the list of the original. There are no new coefficients. Where
CoolProp has no name, the name follows its pattern.

| Names in `PropsSI` | Meaning |
| --- | --- |
| `heat_capacity_ratio`, `joule_thomson_coefficient` | cp/cv; (dT/dp) at constant enthalpy |
| `isothermal_throttling_coefficient`, `..._molar` | (dh/dp) at constant temperature |
| `isentropic_compressibility`, `isentropic_bulk_modulus`, `isothermal_bulk_modulus` | (drho/dp)/rho at constant entropy; rho·(dp/drho) |
| `internal_pressure` | (du/dv) at constant temperature = T·(dp/dT) - p |
| `kinematic_viscosity`, `thermal_diffusivity` | viscosity/rho; conductivity/(rho·cp) |
| `Umolar_residual`, `Helmholtzmolar_residual`, `Cvmolar_residual`, `Cpmolar_residual`, `P_residual`, and all residual parts with `mass` | the fluid minus the ideal gas |
| `Cv0molar`, `Gmolar_idealgas`, `Helmholtzmolar_idealgas`, also with `mass`, `speed_of_sound_idealgas` | the ideal gas |
| `Hmolar_vaporization`, `Hmass_vaporization` | heat of vaporisation at constant pressure |
| `Hmolar_vaporization_constT`, `Hmass_vaporization_constT` | the same at constant temperature |
| `dPsat_dT`, `Csatmolar`, `Csatmass` | slope of the vapour pressure; T·(ds/dT) along the saturation curve |
| `d2Bvirial_dT2`, `d2Cvirial_dT2`, `Dvirial`, `Evirial` | more of the virial series Z = 1 + B·rho + C·rho² + D·rho³ + E·rho⁴ |
| `Bvirial_acoustic`, `Cvirial_acoustic` | acoustic virial coefficients |
| `B12virial` | second virial coefficient of the two different molecules of a binary mixture |

`MixtureState` also has `KValueOf(component)` and `RelativeVolatilityOf(component, other)`.

* **Residual and ideal part** belong to the same temperature and density, not to the same pressure, as for the residual enthalpy that
  existed before.
* **Two phases.** What describes the reaction of one phase is refused for liquid and vapour together, as for the speed of sound. That includes
  the residual heat capacities, although cv itself exists for a boiling pure fluid. Residual energies and the residual pressure exist.
* **Heat of vaporisation of a mixture.** Both numbers are the enthalpy of the dew point minus that of the bubble point, with the composition
  of the whole mixture. At constant pressure the temperature differs between them, at constant temperature the pressure. For methane with
  30 % butane at 250 K they are 11.1 and 9.9 kJ/mol at the bubble point. This is not the difference between the two phases of one state. It
  costs the calculation of one or two saturated states. It is refused where one of the two points does not exist, or where the liquid cannot
  evaporate completely, which happens near the highest pressure of the bubble line.
* **Slope and heat capacity along the saturation curve** of a mixture belong to the bubble line or dew line, so they need a quality of 0 or 1.
  For a pure fluid the slope exists at every quality, the heat capacity only at 0 and 1.
* **Blends that are treated like one fluid** (air, R404A, R407C, R410A, R507A, SES36). The slope is the derivative of their own fitted
  curves of
  bubble and dew pressure. `SaturationDerivative` still uses the equation of Clapeyron, as the original does. Between 0.5 and 0.98 times the
  critical temperature that differs from the slope of the curves by up to 52 % for SES36, 9 % for R407C, 7 % for air, and about 1 % or less
  for the others. Next to the critical point the fitted bubble pressures of air, R404A and R407C fall, for R407C in the last 0.1 K. That is
  refused. Just before, the slope is that of the curve, but not realistic. A boiling liquid whose pressure no dew has (R407C: last 0.4 K,
  air: last 0.14 K) has no heat of vaporisation at constant pressure. All these properties are refused where the liquid is less than 4 %
  denser than the vapour. This concerns the last 1.1 K of SES36, 0.1 K of R507A and 0.08 K of R410A, where the equation has only one
  density for
  the pressure, and less than 0.1 K of the others.
* **Acoustic virial coefficients** belong to the series in density: w² = w0²·(1 + b·rho + c·rho²), where w0 is the speed of sound of the ideal
  gas. Many publications use a series in pressure, w² = w0²·(1 + b·p/(RT) + c'·(p/(RT))²). It has the same b, but c' = c - b·B. Check which
  one a table uses.
* **B12** is (B - x1²·B11 - x2²·B22)/(2·x1·x2), where B11 and B22 come from the same model for the pure components. In the multi-fluid
  models B
  is not a quadratic function of the composition, so this B12 depends on it: for CO2 with water at 500 K it goes from -86 to -47 cm³/mol
  between the two pure ends. With cubic equations it does not depend on it. A mixture with one or with three present components is
  refused, and
  one with less than 1e-8 mol/mol of a component, where rounding would become visible.
* **CO2 with water.** The published equation of this pair has a term that does not contain the density. So a thin gas of it is not quite
  an ideal
  gas: at 800 K, cv differs by 0.003 J/(mol·K), and its acoustic series does not start exactly at the ideal gas. This is a property of the
  model.
* **Other models.** IAPWS-IF97, and the tables that work like those of CoolProp, have what can be combined from other properties: cp/cv,
  isentropic modulus and compressibility, kinematic viscosity, thermal diffusivity. They also have the heat of vaporisation (tables only
  that at
  constant pressure, calculated by the equations behind the table), but no Joule-Thomson coefficient. The equation for water at high
  pressures (`BOLLENGIER::Water`) has only cp/cv, isentropic
  modulus and compressibility, because it has no transport properties. PC-SAFT has the residual parts except the heat capacities, and the
  heat of
  vaporisation, for mixtures only that at constant temperature. Incompressible liquids have kinematic viscosity and thermal diffusivity.
  SVDSBTL tables have the kinematic viscosity. Everything else is refused.

**How it was checked.** No published values were looked up. Everything is compared with derivatives and identities of the own equations: the
coefficients of one phase within 1e-6 in 560 random states of 14 models (pure fluids, mixtures, GERG-2008, cubic equations); slopes along the
saturation curve within 2e-6 of the differences between neighbouring states; D and E of every fluid within 1e-6 at four temperatures; b within
1e-6 and c within 1e-4 of the expansion of the own speed of sound at low density. The entropy of a mixture is only consistent with its
pressure to
about 5e-6, because the published equations of the components have slightly different gas constants.

Tests: `SinglePhasePropertyTests`, `SaturationPropertyTests`, `VirialCoefficientTests`, `OtherModelsTests`, all in the folder
`DerivedProperties`, and `PropertyCatalogueTests`, `AncillaryCurveTests`.

### Phase diagram of two components

`MixtureModel.CalculatePhaseDiagram(Property.Pressure, 101_325)` gives the bubble curve and the dew curve over all compositions (T-x), and
with
`Property.Temperature` the p-x diagram. The original only has envelopes of one composition. The composition of the model has no influence.

* **What it contains.** Every point has both phases with their densities. Azeotropes, critical points and the points at which a fraction turns
  back are among the points. `FindPoints`, `FindBubblePoints` and `FindDewPoints` calculate exact points between them.
* **No new equations.** The points are the states that `StateAt` finds with quality 0 and 1: mostly within 1e-9, and within 3e-7 next to a
  critical point. All have passed the same checks. The critical points at the ends are extrapolated from the last two points. Of 70 random
  ones, 68 agree with `FindCriticalPoints` within 2e-5 in pressure, half of them within 1e-8. The other two, of argon with n-propane above
  500 MPa, are not found by `FindCriticalPoints`.
* **Gaps are not filled.** A curve can end where a third phase appears, at the limit of the equations, or where the calculation fails.
  `Start` and `End` of each curve say which, and `IsComplete` is false. Of 847 random diagrams, 620 were complete, 180 had a gap or
  a limit, and in 47 no two phases were found. Within about 1e-5 of the critical temperature of a component, a diagram can be refused.
* **What can be missing.** Two liquids below the bubble curve, and other regions that no curve is connected with, are not searched, also if
  `IsComplete` is true. Where three phases meet, the two liquids are a curve like the others. Of 1349 random states in these diagrams that
  split into two phases according to `StateAt`, 1274 had the same phases in the diagram. The other 75 all were in diagrams with a gap. If
  both components have the same equation, as deuterium and orthodeuterium with a cubic one, there are only a few single points with gaps
  between them.
* **Accuracy** is that of the equations. The azeotrope of ethanol and water at 101325 Pa is at 0.8918 and 351.44 K. That of R22 and R115 is
  a little away from the composition of R502, which has a glide of 0.47 K at 101325 Pa. R507A has less than 0.01 K.
* **Kinds of mixtures.** All except PC-SAFT and AGA8, which have no envelope either. Mixtures with three or more components are refused.
* **Time.** With four diagrams at once, half of them needed less than about 40 ms, 90 % less than 0.2 s, and the slowest one 1.9 s. Cubic
  equations need about twice as long.

Tests: `Mixtures/Equilibrium/PhaseDiagramTests`, `Mixtures/Equilibrium/PhaseDiagramShapeTests`.

### Critical flow through a nozzle

`CriticalFlow.From(state)` calculates the largest flow from a vessel through an ideal nozzle: the state in the throat, speed, mass flux
and the
critical flow factor C*. It works with every model that has entropy and speed of sound and finds states from pressure and entropy, also
with mixtures.

* **Check.** The formula of an ideal gas is met within 1e-6 for thin argon, helium and neon, and the integrated equations of an ideal gas
  within 1e-5 for
  carbon dioxide, methane, propane and nitrogen. In 2566 random states of all fluids no other pressure on the line of constant entropy
  gave a larger flow.
  C* was not compared with published values, because none were at hand.
* **Two phases.** If the fluid condenses or boils before it is as fast as sound, it is refused with `OutOfRangeException`. The message has the
  pressure at which this begins. A vessel with a saturated liquid or vapour is refused too. Droplets behind the throat do not matter.
* The expansion is followed in steps of 5 % of the pressure. A few droplets that appear and disappear again within one step, which is only
  possible in
  heavy vapours next to the critical point, are not noticed. This happened in 4 of 1095 states that were chosen for it. The result is still
  right if the droplets stay in equilibrium.
* A pure fluid needs about 0.2 ms, a mixture 0.03 to 0.5 s. `CoolProp.PropsSI` has no name for these values.

Tests: `Processes/CriticalFlowTests`.

### Exergy

`new DeadState(state)` takes the state of the environment. `MassFlowExergyOf` gives h - h0 - T0 (s - s0) and `MassClosedExergyOf`
u - u0 + p0 (v - v0) - T0 (s - s0) of any other state, `MolarFlowExergyOf` and `MolarClosedExergyOf` the same per mole. All are zero in
the dead state.

* **REFPROP has other definitions**: h - T0 s for a flow, which differs by a constant, and h - p0 v - T0 s for a closed system. The latter
  begins
  with the enthalpy instead of u + p0 v, so the difference is not constant.
* Both states must come from the same model object. Another fluid, composition or reference state is refused with `ArgumentException`, because
  its enthalpy can have another zero. This also refuses two objects of the same fluid.
* Chemical, kinetic and potential exergy are not included.

Tests: `Processes/DeadStateTests`.
