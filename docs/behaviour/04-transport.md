# 04 Transport properties: viscosity, thermal conductivity, surface tension

Behaviour specification of CoolProp 8.1.0 for a freshly designed C# library that must give the same numbers.
It says what is computed and why. It does not prescribe a class structure.

Path abbreviations used in references (all relative to the CoolProp source root):

| Short | File |
|---|---|
| TR | `src/Backends/Helmholtz/TransportRoutines.cpp` |
| HB | `src/Backends/Helmholtz/HelmholtzEOSMixtureBackend.cpp` |
| FL | `src/Backends/Helmholtz/Fluids/FluidLibrary.h` |
| CF | `include/CoolProp/CoolPropFluid.h` |
| EX | `src/expression/Expression.cpp` |
| TESTS | `src/Tests/CoolProp-Tests.cpp` |
| BIB | `CoolPropBibTeXLibrary.bib` |

"DLL" means the official 8.1.0 `CoolProp.dll`, called as a black box. Statements marked "checked with the DLL" were run while writing this document.

## Contents

1. Outputs, inputs and rules common to all models
2. How a model is chosen
3. Data format in the fluid files
4. Viscosity: generic terms
5. Viscosity: fluid-specific correlations
6. Viscosity: predictive models (Chung, residual entropy scaling, extended corresponding states)
7. Thermal conductivity: generic terms
8. Thermal conductivity: critical enhancement
9. Thermal conductivity: fluid-specific correlations
10. Extended corresponding states: conformal-state solver and conductivity
11. Surface tension
12. The expression language
13. Which fluid uses which model
14. Validation material
15. Parity risks
16. Suspected bugs, with proof
17. Not covered

---

## 1. Outputs, inputs and rules common to all models

### 1.1 Outputs

| Quantity | Symbol | Unit | Names accepted by the high-level interface (`src/DataStructures.cpp:90-93,140-155`) |
|---|---|---|---|
| Dynamic viscosity | eta | Pa s | `V`, `VISCOSITY`, `viscosity` |
| Thermal conductivity | lambda | W/(m K) | `L`, `CONDUCTIVITY`, `conductivity` |
| Surface tension | sigma | N/m | `I`, `SURFACE_TENSION`, `surface_tension` |
| Prandtl number | Pr = cp_mass eta / lambda | 1 | `PRANDTL`, `Prandtl` |

Viscosity, conductivity and surface tension are calculated once per state and cached until the next state update (`src/AbstractState.cpp:835-855`).
There is also a public way to get the parts separately: (dilute, initial density, residual, critical) for both viscosity and conductivity, and the conformal state against a chosen reference fluid (`include/CoolProp/AbstractState.h:1613-1636`).

### 1.2 What the transport models need from the equation of state (EOS)

For one component at a given state:

* T, rho (molar), rho (mass), p, molar mass M, gas constant R of that fluid's EOS;
* tau = T_red/T and delta = rho/rho_red with the EOS reducing point, and the EOS reducing pressure p_red;
* residual Helmholtz energy alpha^r and its derivatives alpha^r_tau, alpha^r_delta, alpha^r_deltadelta, alpha^r_deltatau, at the state **and** at an arbitrary other tau with the same delta (without disturbing the state);
* alpha0_tautau (ideal part), cp0, cp, cv (molar and mass), isothermal compressibility;
* (dp/dT) at constant rho;
* critical T and rho (see 10.1 for which definition), triple-point temperature;
* second virial coefficient B and dB/dT, residual molar entropy (only for expression blocks);
* saturated-vapour density ancillary (only methane conductivity).

Two derived forms occur again and again:

* (dp/drho)_T = R T (1 + 2 delta alpha^r_delta + delta^2 alpha^r_deltadelta)
* (drho/dp)_T = 1 / (dp/drho)_T

R is the constant stored with the EOS of the pure fluid, not the CODATA value (`HB:665-680`). Exceptions are listed per correlation.

### 1.3 Two-phase rule

Transport properties are only defined for one phase. If the state is labelled two-phase and its vapour quality Q is neither <= 1e-9 nor >= 1 - 1e-9, viscosity and conductivity raise a value error (`HB:905-911`). A NaN quality also raises. Message pattern:

> `<Viscosity|Thermal conductivity> is not defined for two-phase states (Q = <Q>); evaluate the saturated liquid (Q = 0) or vapor (Q = 1) instead`

Consequences:

* Q = 0 and Q = 1 give the saturated liquid and vapour values.
* A state inside the dome can still be evaluated if the user imposes a homogeneous phase first. The correlation is then evaluated at the metastable (T, rho) with p from the EOS.
* Values of Q slightly outside [0, 1], produced by round-off in a flash, are accepted.
* Tabular backends apply the same rule.

Tests: `TESTS:1257-1389`.

### 1.4 Validity ranges

No transport routine checks a temperature, pressure or density range. Outside the range of a paper the formula is extrapolated. Only the EOS limits in the flash routines apply. At exactly rho = 0 the flash itself fails ("p is not a valid number"), so 0/0 in the formulas (Chung, krypton, helium) is never reached through the normal interface (checked with the DLL).

### 1.5 Mixtures

`HB:913-935` and `HB:1182-1204`. The rule is deliberately crude and a warning text is set ("Mixture model for viscosity is highly approximate" / "Mixture model for conductivity is highly approximate"):

* ln eta_mix = sum_i x_i ln eta_i
* lambda_mix = sum_i x_i lambda_i

Each eta_i, lambda_i is the property of **pure** component i at the mixture's T and the mixture's **molar density**. Order of operations matters:

1. Do a normal density-temperature flash of the pure component. If (T, rho) lies inside its dome, the pressure of that state becomes the saturation pressure.
2. Only then relabel the phase as gas, so that rule 1.3 does not refuse it.

Doing it the other way round (impose the phase, then flash) changes p from p_sat to the EOS pressure and moves friction-theory viscosities by up to 7 % (`TESTS:1363-1377` pins three methane + hydrogen sulfide values to 1e-9).

Missing component models raise the same errors as for the pure fluid. Surface tension, the separate dilute term and the separate contributions are not available for mixtures (error).

DLL values for equimolar methane + ethane at 300 K, 1e5 Pa: eta = 1.0235565022963463e-05 Pa s, lambda = 0.027805881665806186 W/(m K).

### 1.6 Backends that differ

* GERG backends refuse viscosity, conductivity and surface tension (`src/Backends/GERG/GERGBackend.h:122-132`).
* Tabular backends interpolate eta and lambda from their tables and delegate surface tension (`src/Backends/Tabular/TabularBackends.cpp:633-686`).
* IF97, incompressible and cubic backends are specified in their own documents.

---

## 2. How a model is chosen

### 2.1 Viscosity of a pure or pseudo-pure fluid (`HB:936-1035`)

First match wins:

1. The fluid file has no viscosity block: error `Viscosity model is not available for this fluid`.
2. Extended corresponding states (ECS), section 6.3.
3. Chung, section 6.1.
4. Residual entropy scaling (`rhosr-CS`), section 6.2.
5. A complete hard-coded correlation, section 5.
6. Otherwise the sum
   eta = eta_dilute(T) + eta_initial(T, rho) + eta_residual(T, rho).
   A critical part exists in the interface but is always 0.

When a complete correlation is used (cases 2-5) the total is reported in the "critical" slot of the contributions call and the other three slots are 0.

For case 6: the dilute term is compulsory; the initial-density term may be missing (contributes 0); the higher-order term is compulsory (`HB:780-895`).

The **viscosity background**, needed when the fluid serves as an ECS reference, is eta_initial + eta_residual (without the dilute part) and is only defined for case 6.

### 2.2 Thermal conductivity (`HB:1036-1181`)

1. No conductivity block: error `Thermal conductivity model is not available for this fluid`.
2. ECS, section 10.
3. A complete hard-coded correlation, section 9.
4. Otherwise lambda = lambda_dilute(T) + lambda_residual(T, rho) + lambda_critical(T, rho). All three must be specified; "none" is an explicit choice.

For cases 2 and 3 the total is reported in the "initial density" slot of the contributions call.

The **conductivity background** (for ECS) is lambda_residual only.

---

## 3. Data format in the fluid files

Transport data live in `dev/fluids/<Fluid>.json` under `TRANSPORT.viscosity`, `TRANSPORT.conductivity` and `ANCILLARIES.surface_tension`. All coefficient tables that are not printed in this document are in those files.

### 3.1 General rules (`FL:785-1107`)

* `viscosity` and `conductivity` may be an array. **Only the first element is read.** The others are older models kept for reference. An empty array is an error.
* `BibTeX` is compulsory in each block and is exposed as metadata.
* Lennard-Jones parameters `sigma_eta` [m] and `epsilon_over_k` [K] are read from the active viscosity block. If either of them is missing, **both** are replaced by the Chung estimate from the EOS reducing point (`FL:1099-1107`):
  * sigma = 0.809e-9 / (rho_red[mol/L])^(1/3) m
  * eps/k = T_red / 1.2593
  
  The conductivity ECS model uses the same two numbers. See bug 16.4 for a consequence.
* If a fluid had a conductivity block but no viscosity block, sigma and eps/k would stay unset (infinite). No shipped fluid does this.
* Any unknown `type` or `hardcoded` name raises an error naming the string and the fluid.
* Units keys (`..._units`), notes and unknown keys are ignored.

### 3.2 Viscosity blocks

| Where | Selector | Keys read | Section |
|---|---|---|---|
| whole block | `type: ECS` | `reference_fluid`, `psi{a,t,rhomolar_reducing}` | 6.3 |
| whole block | `type: rhosr-CS` | `C`, `c_liq[4]`, `c_vap[4]`, `rhosr_critical`, `x_crossover` (must be finite and > 0) | 6.2 |
| whole block | `type: Chung` | `rhomolar_critical`, `T_critical`, `molar_mass`, `dipole_moment_D`, `acentric` | 6.1 |
| whole block | `hardcoded` | `Water`, `HeavyWater`, `HeavyWater-IAPWS-2020`, `Helium`, `R23`, `Methanol`, `m-Xylene`, `o-Xylene`, `p-Xylene` | 5 |
| `dilute` | `hardcoded` | `Ethane`, `Cyclohexane`, `CarbonDioxideLaeseckeJPCRD2017` | 5 |
| `dilute` | `type` | `kinetic_theory`: none; `collision_integral`: `a,t,C,molar_mass`; `powers_of_T`: `a,t`; `powers_of_Tr`: `a,t,T_reducing`; `collision_integral_powers_of_Tstar`: `a,t,C,T_reducing`; `expression` | 4.1, 12 |
| `initial_density` | `type` | `Rainwater-Friend`: `b,t`; `empirical`: `n,d,t,T_reducing,rhomolar_reducing`; `expression` | 4.2, 12 |
| `higher_order` | `hardcoded` | `Hydrogen`, `n-Hexane`, `n-Heptane`, `Toluene`, `Ethane`, `Benzene`, `CarbonDioxideLaeseckeJPCRD2017` | 5 |
| `higher_order` | `type` | `modified_Batschinski_Hildebrand`: `a,t1,d1,gamma,l,f,t2,d2,g,h,p,q,T_reduce,rhomolar_reduce`; `friction_theory`: see 4.4; `expression` | 4.3, 4.4, 12 |

If a sub-block has `hardcoded`, that key is used and `type` is ignored.

### 3.3 Conductivity blocks

| Where | Selector | Keys read | Section |
|---|---|---|---|
| whole block | `type: ECS` | `reference_fluid`, `psi{a,t,rhomolar_reducing}`, `f_int{a,t,T_reducing}`; the key `q_D` is present in the data but **not read** (bug 16.3) | 10 |
| whole block | `hardcoded` | `Water`, `HeavyWater`, `HeavyWater-IAPWS-2021`, `Methane`, `R23`, `Helium` | 9 |
| `dilute` | `hardcoded` | `CO2`, `CarbonDioxideHuberJPCRD2016`, `Ethane`, `none` (lower case) | 9 |
| `dilute` | `type` | `ratio_of_polynomials`: `A,n,B,m,T_reducing`; `eta0_and_poly`: `A,t`; `expression` | 7.1 |
| `residual` | `type` | `polynomial`: `B,d,t,T_reducing,rhomass_reducing`; `polynomial_and_exponential`: `A,d,t,gamma,l`; `expression` | 7.2 |
| `residual` | `hardcoded: CO2` | accepted by the reader but has no evaluator, so evaluation always fails. No shipped fluid uses it | - |
| `critical` | `hardcoded` | `R123`, `Ammonia`, `CarbonDioxideScalabrinJPCRD2006`, `None` (capital N) | 8.3 |
| `critical` | `type: simplified_Olchowy_Sengers` | all optional: `qD,zeta0,GAMMA,gamma,R0,T_ref`; `nu` is present in the CO2 file but not read (it equals the default) | 8.1 |

---

## 4. Viscosity: generic terms

### 4.1 Dilute-gas term, eta0(T)

**Kinetic theory** (`TR:9-26`), with the Neufeld collision integral (Neufeld, Janzen, Aziz, J. Chem. Phys. 57 (1972) 1100):

* T* = T / (eps/k)
* Omega = 1.16145 T*^(-0.14874) + 0.52487 exp(-0.77320 T*) + 2.16178 exp(-2.43787 T*)
* eta0 = 26.692e-9 sqrt(M[kg/kmol] T) / (sigma[nm]^2 Omega) Pa s

M is the molar mass of the EOS. The small sine term of Neufeld is left out here but included in Chung's model (6.1).

**Collision integral** (`TR:28-55`):

* S = exp( sum_i a_i (ln T*)^(t_i) )
* eta0 = C sqrt(M[kg/kmol] T) / (sigma[nm]^2 S) Pa s

M is here the `molar_mass` of the **transport block**, not of the EOS. ln T* may be negative; the exponents in the data are whole numbers stored as real numbers.

**Powers of T** (`TR:57`): eta0 = sum a_i T^(t_i).

**Powers of reduced T** (`TR:72`): eta0 = sum a_i (T/T_reducing)^(t_i), with T over T_reducing, not the inverse.

**Collision integral as powers of T*** (`TR:87`): eta0 = C sqrt(T) / sum a_i (T/T_reducing)^(t_i). Here T_reducing plays the role of eps/k and is read from the sub-block (276 K for hydrogen sulfide, while the block's `epsilon_over_k` of 355.8 K is used only in the initial-density term).

### 4.2 Initial-density term

**Rainwater-Friend** (`TR:140-160`, applied in `HB:829-834`):

* B* = sum b_i T*^(t_i)
* B_eta = N_A sigma^3 B*, with N_A = 6.02214129e23 1/mol and sigma in m
* eta_initial = eta0 B_eta rho[mol/m3]

**Empirical** (`TR:162-180`): eta_initial = sum n_i delta^(d_i) tau^(t_i) in Pa s, with tau = T_reducing/T and delta = rho/rhomolar_reducing. This is already a viscosity. It is not multiplied by eta0.

### 4.3 Modified Batschinski-Hildebrand term (`TR:103-138`)

With tau = T_reduce/T and delta = rho/rhomolar_reduce, both from the block:

* S = sum_i a_i delta^(d1_i) tau^(t1_i) exp( gamma_i delta^(l_i) )   (note the **plus** sign; damping coefficients are stored negative)
* F = sum_i f_i delta^(d2_i) tau^(t2_i)
* delta0 = [ sum g_i tau^(h_i) ] / [ sum p_i tau^(q_i) ]
* eta_residual = S + F ( 1/(delta0 - delta) - 1/delta0 ) Pa s

Fluids without a free-volume part have f = {0} with non-zero delta0. There is no guard against delta >= delta0.

### 4.4 Friction theory (`TR:425-468`)

Quinones-Cisneros and Deiters, J. Phys. Chem. B 110 (2006) 12820. Every coefficient set A_x has three numbers. With tau = T_reduce/T:

* psi1 = exp(tau) - c1, psi2 = exp(tau^2) - c2
* k_x = (A_x0 + A_x1 psi1 + A_x2 psi2) tau^(N_x)

| Coefficient set | Power of tau | Multiplies |
|---|---|---|
| Ai | 1, fixed | p_id |
| Aa | Na | p_a |
| Ar | Nr | Delta p_r |
| Aaa | Naa | p_a^2 |
| Adrdr (used only if Arr is absent) | Nrr | (Delta p_r)^2 |
| Arr (used only if Adrdr is absent) | Nrr | p_r^2 |
| Aii (optional) | Nii | p_id^2 |
| Arrr (optional, only with Aaaa) | Nrrr | p_r^3 |
| Aaaa (optional, only with Arrr) | Naaa | p_a^3 |

Exactly one of Arr and Adrdr must be given, otherwise the file is rejected (`FL:705-713`).

Pressures, all in **bar** (divide Pa by 1e5):

* p = pressure of the state
* p_r = T (dp/dT)_rho
* p_a = p - p_r
* p_id = rho R T
* Delta p_r = p_r - p_id

eta_residual is the sum of all rows, in Pa s.

"Pressure of the state" matters: for a saturated state it is the saturation pressure from the flash, not the EOS pressure at (T, rho). See 1.5 and 15.

---

## 5. Viscosity: fluid-specific correlations

In this section Tr and rhor always use the constants given for that correlation, never the EOS reducing point. A bare rho in an expression means the density in the stated unit.

### 5.1 Water (`TR:252-304`, `TR:182-234`)

Huber et al., J. Phys. Chem. Ref. Data 38 (2009) 101; IAPWS R12-08.

* T* = 647.096 K, rho* = 322 kg/m3, p* = 22.064e6 Pa; Tb = T/T*, rb = rho/rho*
* mu0 = 100 sqrt(Tb) / (1.67752 + 2.20462/Tb + 0.6366564/Tb^2 - 0.241605/Tb^3)
* mu1 = exp( rb sum_{i=0..5} sum_{j=0..6} H_ij (1/Tb - 1)^i (rb - 1)^j )
* mu2 = exp(x_mu Y), x_mu = 0.068
* eta = mu0 mu1 mu2 1e-6 Pa s

H_ij (missing entries are zero):

| i\j | 0 | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|---|
| 0 | 5.20094e-1 | 2.22531e-1 | -2.81378e-1 | 1.61913e-1 | -3.25372e-2 | | |
| 1 | 8.50895e-2 | 9.99115e-1 | -9.06851e-1 | 2.57399e-1 | | | |
| 2 | -1.08374 | 1.88797 | -7.72479e-1 | | | | |
| 3 | -2.89555e-1 | 1.26613 | -4.89837e-1 | | 6.98452e-2 | | -4.35673e-3 |
| 4 | | | -2.57040e-1 | | | 8.72102e-3 | |
| 5 | | 1.20573e-1 | | | | | -5.93264e-4 |

Critical factor. Always applied, there is no region test:

* zeta(T) = (p*/rho*) (drho/dp)_T with R = R_EOS / M_EOS and with rb used as delta
* zeta_R = the same at T_R = 1.5 T*, using alpha^r derivatives at tau = 1/1.5 and the same delta
* Dchi = rb [ zeta(T) - zeta_R 1.5/Tb ], and 0 if negative
* xi = 0.13 (Dchi/0.06)^(0.630/1.239), in nm
* q_C = 1/1.9, q_D = 1/1.1 (1/nm). Let a = q_C xi and b = q_D xi

The crossover function Y(a, b) is shared with heavy water:

* If xi is below the switch value: Y = (1/5) a b^5 ( 1 - a + a^2 - (765/504) b^2 )
* otherwise
  * psi = arccos( (1 + b^2)^(-1/2) )
  * w = sqrt( |(a - 1)/(a + 1)| ) tan(psi/2)
  * L = ln((1 + w)/(1 - w)) if a > 1, else 2 arctan |w|
  * Y = sin(3 psi)/12 - sin(2 psi)/(4a) + (1 - (5/4) a^2) sin(psi)/a^2 - [ (1 - (3/2) a^2) psi - |a^2 - 1|^(3/2) L ] / a^3

Switch value for water: small branch if xi < 0.3817016416 nm. At xi = 0 the result is Y = 0, mu2 = 1.

### 5.2 Heavy water, 2020 formulation, the active one (`TR:305-371`)

IAPWS R17-20; Assael et al., J. Phys. Chem. Ref. Data 50 (2021) 033102.

* T* = 643.847 K, rho* = 356.0 kg/m3, p* = 21.6618e6 Pa
* mu0 = sqrt(Tb) (0.889754 + 61.22217 Tb - 44.8866 Tb^2 + 111.5812 Tb^3 + 3.547412 Tb^4) / (0.79637 + 2.38127 Tb - 0.33463 Tb^2 + 2.669 Tb^3 + 0.000211366 Tb^4)
* mu1 = exp( rb sum_{i=0..6} (1/Tb - 1)^i sum_{j=0..6} H_ij (rb - 1)^j )
* eta = mu0 mu1 mu2 1e-6 Pa s

| i\j | 0 | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|---|
| 0 | 0.510953 | 0.275847 | -0.228148 | 0.0661035 | -0.00481265 | 0 | 0 |
| 1 | 0 | 0.762957 | -0.321497 | 0.0449393 | 0 | 0 | 0 |
| 2 | -0.558947 | 0 | 0 | 1.466670 | -1.545710 | 0.553080 | -0.0650201 |
| 3 | -2.718820 | 1.760340 | 0 | 0 | -0.0570938 | 0 | 0 |
| 4 | 0.480990 | 0.0819086 | 0 | 0 | 0 | 0 | 0 |
| 5 | 2.404510 | 0 | -2.302500 | 0.938984 | -0.0753783 | 0 | 0 |
| 6 | -1.824320 | 1.417750 | 0 | -0.108354 | 0 | 0 | 0 |

Correlation length (shared with the conductivity, 9.2):

* (drho/dp)_T uses R = R_EOS/M_EOS and the **EOS** delta (rho/rho_red of the EOS, not rb)
* reference temperature T_R = 1.5 T* = 965.7705 K, evaluated at tau_R = T_red,EOS / T_R
* Dchi = rb (p*/rho*) [ (drho/dp)_T - (drho/dp)_{T_R} 1.5/Tb ], set to 0 if negative; a NaN stays NaN
* xi = 0.13e-9 (Dchi/0.06)^(0.630/1.239) m

Critical factor mu2 = exp(0.068 Y) with the function Y of 5.1, q_C = 1/1.9 and q_D = 1/0.4 (1/nm), and the small branch if xi <= 0.03021806692 nm.

### 5.3 Heavy water, 2007 formulation (`TR:235-251`), selectable as `HeavyWater`, not active in shipped data

T* = 643.847 K, rho* = 358 kg/m3. mu0 = sqrt(Tb)/(1 + 0.940695/Tb + 0.578377/Tb^2 - 0.202044/Tb^3); mu1 = exp(rb sum_k B_k (1/Tb - 1)^(I_k) (rb - 1)^(J_k)) with 26 terms (`TR:238-242`); eta = 55.2651e-6 mu0 mu1. No critical factor.

### 5.4 Helium (`TR:470-505`)

Arp, McCarty, Friend, NIST TN 1334 (1998). A source comment says the report is unclear and that REFPROP was followed.

* rho in g/cm3; x = ln T for T <= 300 K, else x = ln 300
* B = -47.5295259/x + 87.6799309 - 42.0741589 x + 8.33128289 x^2 - 0.589252385 x^3
* C = 547.309267/x - 904.870586 + 431.404928 x - 81.4504854 x^2 + 5.37008433 x^3
* D = -1684.39324/x + 3331.08630 - 1632.19172 x + 308.804413 x^2 - 20.2936367 x^3
* e0 = -0.135311743/x + 1.00347841 + 1.20654649 x - 0.149564551 x^2 + 0.012520841 x^3
* eE = rho B + rho^2 C + rho^3 D
* T <= 100 K: eta = exp(e0 + eE) 1e-7 Pa s
* T > 100 K: eta = [ exp(e0 + eE) + 196 T^0.71938 exp(12.451/T - 295.67/T^2 - 4.1249) - exp(e0) ] 1e-7 Pa s

The two branches do not meet: at 1e5 Pa the DLL gives 9.77776e-6 just below 100 K and 9.58107e-6 just above (-2.0 %). CoolPropSharp corrects this: see 16.7.

### 5.5 Methanol (`TR:507-563`)

Xiang, Laesecke, Huber, J. Phys. Chem. Ref. Data 35 (2006) 1597.

Constants: eps/k = 577.87 K, sigma0 = 0.3408e-9 m, polarity delta = 0.4575, N_A = 6.02214129e23, M = 32.04216 kg/kmol, sigma_c = 0.7193422e-9 m, Tr = T/512.6, rhor = rho_mass/273, T* = T/577.87.

* Gas part: eta_g = 1 + B rho + C rho^2 (rho molar)
  * B = N_A sigma0^3 sum b_i T*^(t_i), with b = {-19.572881, 219.73999, -1015.3226, 2471.01251, -3375.1717, 2491.6597, -787.26086, 14.085455, -0.34664158}, t = {0, -0.25, -0.5, -0.75, -1, -1.25, -1.5, -2.5, -5.5}
  * C = (N_A sigma0^3)^2 1.86222085e-3 T*^3 exp(9.990338 T*^(-0.5))
* Dilute gas: eta0 = 2.66957e-26 sqrt(M T) / (sigma0^2 Omega) Pa s with
  * Omega_LJ = Neufeld form of 4.1
  * Omega_d = 0.10225 T*^(-0.97346) + 0.10657 exp(-0.34528 T*) - 0.44557 exp(-2.58055 T*)
  * Omega = Omega_LJ [ 1 + delta^2 Omega_d / (1 + 0.95976e-3 delta^6) ]
* Dense part (Enskog hard sphere):
  * sigma_HS = sigma_c [ sum_{i=0..6} d_i / Tr^i + sum_{j=1..9} e_j rhor^j ]
  * d = {-1.181909, 0.5031030, -0.6268461, 0.5169312, -0.2351349, 5.3980235e-2, -4.9069617e-3}
  * e_1..e_9 = {4.018368, -4.239180, 2.245110, -0.5750698, 2.3021026e-2, 2.5696775e-2, -6.8372749e-3, 7.2707189e-4, -2.9255711e-5}
  * b = (2 pi/3) N_A sigma_HS^3, z = b rho/4, g = (1 - z/2)/(1 - z)^3
  * eta_E = 1/g + 0.8 b rho + 0.761 g (b rho)^2
* Blend: f = 1/(1 + exp(5 (rhor - 1))); eta = eta0 [ f eta_g + (1 - f) eta_E ]

### 5.6 R23 (`TR:565-585`)

Shan, Penoncello, Jacobsen, ASHRAE Trans. 106 (2000) 757. c = rho in mol/L, result in uPa s before the final 1e-6.

* c_L = 32.174, c_c = 7.5114, T_c = 299.2793 K, C1 = 1.3163, C2 = 0.1832, DG = 771.23 J/mol, Ru = 8.31451, M = 70.014
* Omega = exp( 0.4425728 - 0.5138403 u + 0.1547566 u^2 - 0.02821844 u^3 + 0.001578286 u^4 ), u = ln(T/243.91)
* eta_DG = 1.25 0.021357 sqrt(M T) / (0.4278^2 Omega)
* eta_L = C2 c_L^2/(c_L - c) sqrt(T) exp( c/(c_L - c) DG/(Ru T) )
* Dc = 4 3.967 / [ (e^X + e^-X)(e^Y + e^-Y) ], X = c - c_c, Y = T - T_c (not reduced, in mol/L and K)
* eta = [ ((c_L - c)/c_L)^C1 eta_DG + (c/c_L)^C1 eta_L + Dc ] 1e-6

For |Y| > 710 or so the exponentials overflow to infinity and Dc becomes 0. That is harmless with IEEE arithmetic.

### 5.7 Xylenes (`TR:587-646`)

o- and m-xylene: Cao et al., J. Phys. Chem. Ref. Data 45 (2016). p-xylene: Balogun et al., J. Phys. Chem. Ref. Data 44 (2015). c = rho in mol/L, results in uPa s before 1e-6.

Common to all three:

* ln S = -1.4933 + 473.2/T - 57033/T^2; eta0 = K sqrt(T)/S
* eta1 = (13.2814 - 10862.4/T + 1664060/T^2) c

| | o-xylene | m-xylene | p-xylene |
|---|---|---|---|
| K | 0.22225 | 0.22115 | 0.22005 |
| T_c [K] | 630.259 | 616.89 | 616.168 |
| c_c [mol/L] | 2.6845 | 2.665 | 2.69392 |

o- and m-xylene, with r = c/c_c, Tr = T/T_c:

f = (D0 + E0 Tr^(-k0)) r^(n0) + D1 r^(n1) + E2 r^(n2)/Tr^(k2) + (D3 r + E3 Tr) r^(n3) + D4 r^(n4), residual = r^(2/3) sqrt(Tr) f

| | D0 | D1 | D3 | D4 | E0 | E2 | E3 | n0 | n1 | n2 | n3 | n4 | k0 | k2 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| o | -2.05581e-3 | 2.38762 | 10.4497 | 15.9587 | 2.65651e-3 | 1.77616e-12 | -18.2446 | 10.3 | 3.3 | 25 | 0.7 | 0.4 | 0.8 | 4.4 |
| m | -0.268950 | -0.0290018 | 14.7728 | 17.1128 | 0.320971 | 1.72866e-10 | -18.9852 | 6.8 | 3.3 | 22 | 0.6 | 0.4 | 0.3 | 3.2 |

p-xylene: residual = r^(2/3) (s1 + s2/sqrt(Tr)) with

* s1 = 122.919 r^1.5 - 282.329 r^2 + 279.348 r^3 - 146.776 r^4 + 28.361 r^5 - 0.004585 r^11
* s2 = 15.337 r^1.5 - 0.0004382 r^11 + 0.00002307 r^15

### 5.8 Fluid-specific dilute terms

| Fluid | Formula (Pa s) | Source |
|---|---|---|
| Ethane (`TR:648`) | T* = T/245; eta0 = 12.0085e-6 sqrt(T*) sum_{i=1..9} C_i T*^((i-1)/3 - 1), C = {-3.0328138281, 16.918880086, -37.189364917, 41.288861858, -24.615921140, 8.9488430959, -1.8739245042, 0.20966101390, -9.6570437074e-3} | Friend et al., JPCRD 20 (1991) |
| Cyclohexane (`TR:660`) | S = exp(-1.5093 + 364.87/T - 39537/T^2); eta0 = 0.19592e-6 sqrt(T)/S | Tariq et al., JPCRD 43 (2014) |
| Carbon dioxide (`TR:667`) | u = T^(1/3); den = 1749.354893188350 - 369.069300007128 T^(1/6) + 5423856.34887691 exp(-2.21283852168356 u) + (-269503.247933569 + 73145.021531826 u) exp(-u) + 5.34368649509278 sqrt(T); eta0 = 0.0010055 sqrt(T)/den | Laesecke and Muzny, JPCRD 46 (2017), Eq. 4 |

### 5.9 Fluid-specific higher-order terms (Pa s)

rhor uses mass density unless stated.

| Fluid | Reducing | Formula | Source |
|---|---|---|---|
| Hydrogen, parahydrogen (`TR:379`) | T/33.145 K, rhor = 0.011 rho | 6.43449673e-6 rhor^2 exp( 4.56334068e-2 Tr + 2.32797868e-1/Tr + 9.58326120e-1 rhor^2/(1.27941189e-1 + Tr) + 3.63576595e-1 rhor^6 ) | Muzny et al., JCED 58 (2013) |
| Toluene (`TR:372`) | 591.75 K, 291.987 kg/m3 | 1e-6 rhor^(2/3) sqrt(Tr) [ (19.919216 rhor - 2.6557905 rhor^4)/Tr - 135.904211 rhor^3/(rhor^2 - 7.9962719 - 11.014795 Tr) - 10.113817 rhor ] | Avgeri et al., JPCRD 44 (2015) |
| Benzene (`TR:384`) | 562.02 K, 304.792 kg/m3 | 1e-6 rhor^(2/3) sqrt(Tr) [ -9.98945 rhor^2 + 86.06260 rhor/(2.74872 + 1.11130 Tr - rhor) + (-134.1330 rhor - 352.473 rhor^2)/(6.60989 + 88.4174 rhor^2) ] | Avgeri et al., JPCRD 43 (2014) |
| n-Hexane (`TR:391`) | 507.82 K, 233.182 kg/m3 | 1e-6 rhor^(2/3) sqrt(Tr) [ 2.53402335/Tr - 9.724061002/(0.469437316 + Tr + 158.5571631 rhor^2) + 72.42916856 (1 + rhor)/(10.60751253 + 8.628373915 Tr - 6.61346441 rhor + rhor^2 - 2.212724566 rhor Tr) ] | Michailidou et al., JPCRD 42 (2013) |
| n-Heptane (`TR:403`) | 540.13 K, 232 kg/m3 | 1e-6 rhor^(2/3) sqrt(Tr) [ 22.15000 rhor - 15.00870 rhor^2 + 3.71791 rhor^3 + 77.72818 rhor/(9.73449 + 9.51900 Tr - 6.34076 rhor + rhor^2 - 2.51909 rhor Tr) ] | Michailidou et al., JPCRD 43 (2014) |
| Ethane (`TR:681`) | tau = 305.33/T, delta = rho_molar/6870 | 15.977e-6 [ sum_{i=1..9} g_i delta^(r_i) tau^(s_i) ] / [ 1 + sum_{i=10,11} g_i delta^(r_i) tau^(s_i) ]; table below | Friend et al., JPCRD 20 (1991) |
| Carbon dioxide (`TR:414`) | T_t = EOS triple-point temperature, rho_tL = 1178.53 kg/m3 | see below | Laesecke and Muzny (2017), Eqs. 8-9 |

Ethane coefficients:

| i | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| r | 1 | 1 | 2 | 2 | 2 | 3 | 3 | 4 | 4 | 1 | 1 |
| s | 0 | 1 | 0 | 1 | 1.5 | 0 | 2 | 0 | 1 | 0 | 1 |
| g | 0.47177003 | -0.23950311 | 0.39808301 | -0.27343335 | 0.35192260 | -0.21101308 | -0.00478579 | 0.07378129 | -0.030435255 | -0.30435286 | 0.001215675 |

Carbon dioxide: Tr = T/T_t, r = rho/1178.53,

* eta_tL = 1178.53^(2/3) sqrt(R T_t) / ( M^(1/6) 84446887.43579945 ), R and M[kg/mol] from the EOS
* eta_residual = eta_tL [ 0.360603235428487 Tr r^3 + (r^2 + r^8.06282737481277)/(Tr - 0.121550806591497) ]

Carbon dioxide has no critical enhancement of the viscosity.

---

## 6. Viscosity: predictive models

### 6.1 Chung (`TR:697-742`)

Chung et al., Ind. Eng. Chem. Res. 27 (1988) 671. Used for cyclopentane and isopentane. All parameters come from the block, not from the EOS. The association parameter kappa is fixed at 0.

* Vc = 1e6 / rhomolar_critical [cm3/mol], M in g/mol, w = acentric factor, mu_D = dipole moment [debye]
* mu_r = 131.3 mu_D / sqrt(Vc Tc)
* A_i = a0_i + a1_i w + a2_i mu_r^4 (+ a3_i kappa), i = 1..10
* F_c = 1 - 0.2756 w + 0.059035 mu_r^4 (+ kappa)
* T* = 1.2593 T/Tc
* Omega = Neufeld form of 4.1 - 6.435e-4 T*^0.14874 sin( 18.0323 T*^(-0.76830) - 7.27371 )
* eta0 = 4.0785e-5 sqrt(M T) F_c / (Vc^(2/3) Omega) [poise]
* Y = rho[mol/cm3] Vc/6, G1 = (1 - Y/2)/(1 - Y)^3
* G2 = [ A1 (1 - exp(-A4 Y))/Y + A2 G1 exp(A5 Y) + A3 G1 ] / (A1 A4 + A2 + A3)
* eta_k = eta0 (1/G2 + A6 Y)
* eta_p = 36.344e-6 sqrt(M Tc)/Vc^(2/3) A7 Y^2 G2 exp( A8 + A9/T* + A10/T*^2 )
* eta = (eta_k + eta_p)/10 Pa s

| i | a0 | a1 | a2 | a3 (unused) |
|---|---|---|---|---|
| 1 | 6.32402 | 50.41190 | -51.68010 | 1189.02 |
| 2 | 0.12102e-2 | -0.11536e-2 | -0.62571e-2 | 0.37283e-1 |
| 3 | 5.28346 | 254.209 | -168.481 | 3898.27 |
| 4 | 6.62263 | 38.0957 | -8.46414 | 31.4178 |
| 5 | 19.7454 | 7.63034 | -14.3544 | 31.5267 |
| 6 | -1.89992 | -12.5367 | 4.98529 | -18.1507 |
| 7 | 24.2745 | 3.44945 | -11.2913 | 69.3466 |
| 8 | 0.79716 | 1.11764 | 0.12348e-1 | -4.11661 |
| 9 | -0.23816 | 0.67695e-1 | -0.81630 | 4.02528 |
| 10 | 0.68629e-1 | 0.34793 | 0.59256 | -0.72663 |

### 6.2 Residual entropy scaling, `rhosr-CS` (`TR:1376-1406`)

Bell, 16th Int. Refrigeration and Air Conditioning Conference at Purdue (2016). Used for R1233zd(E), R124, R152A, R22.

* eta0 = kinetic theory (4.1) with the block's sigma and eps/k. These blocks have none, so the Chung estimate of 3.1 is used
* x = rho R (tau alpha^r_tau - alpha^r) / rhosr_critical   (residual entropy density over its critical value; positive)
* w = 1/(1 + exp(-100 (x - x_crossover)))   (100 is a fixed constant)
* f_liq, f_vap = cubic polynomials c0 + c1 x + c2 x^2 + c3 x^3
* eta_ref* = exp( w f_liq + (1 - w) f_vap )
* eta = eta0 [ 1 + C (eta_ref* - 1) ]

Pinned values for R1233zd(E): `TESTS:1414-1419`. The source notes that C was refitted for this fluid (`TESTS:1237-1256`), so the shipped constant intentionally differs from the paper.

### 6.3 Extended corresponding states (`TR:1313-1374`)

Klein, McLinden, Laesecke, Int. J. Refrig. 20 (1997) 208; Huber, Laesecke, Perkins, Ind. Eng. Chem. Res. 42 (2003) 3163. Subscript 0 denotes the reference fluid.

1. psi = sum a_i (rho/rhomolar_reducing)^(t_i)
2. eta0 = kinetic theory of the fluid itself (4.1)
3. Find the conformal state (T0, rho0) with the solver of section 10.1.
4. f = T/T0, h = rho0/rho (molar)
5. eta_bg,0 = viscosity background (initial-density + higher-order part) of the reference fluid at (T0, rho0 psi), evaluated as a homogeneous state
6. eta = eta0 + eta_bg,0 sqrt(f) h^(-2/3) sqrt(M/M0)

Only the density passed to the reference correlation is multiplied by psi; h is not.

The reference fluid uses its currently active correlation. For R14 this is the 2024 nitrogen correlation, although psi was fitted against an older one.

---

## 7. Thermal conductivity: generic terms

### 7.1 Dilute term, W/(m K)

* **Ratio of polynomials** (`TR:744`): Tr = T/T_reducing; lambda0 = sum A_i Tr^(n_i) / sum B_i Tr^(m_i).
* **eta0 and polynomial** (`TR:917`): lambda0 = A_0 eta0[uPa s] + sum_{i>=1} A_i tau^(t_i), tau = T_red/T of the EOS. eta0 is the dilute viscosity of the fluid. The first exponent t_0 is not used. Lemmon and Jacobsen, Int. J. Thermophys. 25 (2004) 21.

### 7.2 Residual term, W/(m K)

* **Polynomial** (`TR:763`): sum B_i tau^(t_i) delta^(d_i) with tau = T_reducing/T and delta = rho_mass/rhomass_reducing, both from the block. The t_i in the data are often negative, which gives positive powers of T.
* **Polynomial and exponential** (`TR:778`): sum A_i tau^(t_i) delta^(d_i) exp(-gamma_i delta^(l_i)) with tau and delta of the **EOS**. Note the minus sign, opposite to 4.3.

---

## 8. Thermal conductivity: critical enhancement

### 8.1 Simplified Olchowy-Sengers model (`TR:794-844`)

Olchowy and Sengers, Int. J. Thermophys. 10 (1989) 417; procedure as in Lemmon and Jacobsen (2004).

Defaults (`CF:197-215`), each replaced by the block's value if present, except k and nu:

| k [J/K] | R0 | gamma | nu | Gamma | zeta0 [m] | qD [1/m] | T_ref |
|---|---|---|---|---|---|---|---|
| 1.3806488e-23 | 1.03 | 1.239 | 0.63 | 0.0496 | 1.94e-10 | 2e9 | 1.5 T_red |

T_red, rho_red (molar) and p_red below are the **EOS reducing state** (not the critical state, although they are often equal), delta = rho/rho_red.

1. X = p_red rho / ( rho_red^2 (dp/drho)_T ), all molar.
2. X_ref = p_red rho / ( rho_red^2 (dp/drho)_{T_ref} ) T_ref/T, with alpha^r derivatives at tau_ref = T_red/T_ref and the same delta.
3. D = X - X_ref. If D < 10 x 2.220446049250313e-16, return exactly 0.
   This also returns 0 inside the spinodal, where X is negative. A NaN continues and gives NaN.
4. zeta = zeta0 (D/Gamma)^(nu/gamma)
5. y = qD zeta
6. Omega = (2/pi) [ (cp - cv)/cp arctan(y) + (cv/cp) y ]
7. Omega0 = (2/pi) [ 1 - exp( -1/( 1/y + y^2/(3 delta^2) ) ) ]
8. lambda_c = rho cp R0 k T / (6 pi eta zeta) (Omega - Omega0)

cp and cv are molar, rho is molar, pi is the full double value. eta is the **full viscosity** of the fluid as computed by its active model, so conductivity depends on viscosity. A fluid with this term and no usable viscosity fails here, but only when D passes step 3.

### 8.2 R123 (`TR:846`)

Laesecke et al., Int. J. Refrig. 19 (1996). With tau, delta of the EOS: lambda_c = 0.486742e-2 exp( -100 (tau - 1)^4 - 7.08535 (delta - 1)^2 ).

### 8.3 Selectable terms not used by the shipped active models

**CO2, Scalabrin et al., J. Phys. Chem. Ref. Data 35 (2006)** (`TR:851`): Tr = T/304.1282, r = rho/467.6, lambda_crit scale n_c = 0.775547504e-3 x 4.81384.

* alpha = 1 - 0.90 arcosh( 1 + 0.02 ((1 - Tr)^2)^0.20 )
* numerator N = r exp( -r^3/3 - (6.70697 (Tr - 1))^2 - (0.94604 (r - 1))^2 )
* braces B = (1 - 1/Tr) + 0.30 ((r - 1)^2)^(0.5/0.30)
* lambda_c = n_c N / { (B^2)^0.39751 + [ (0.33791 (r - alpha))^2 ]^0.77963 }^0.79857

**Ammonia, Tufeu et al., Ber. Bunsenges. Phys. Chem. 88 (1984) 422** (`TR:1082`): Tc = 405.4 K, rho_c = 235 kg/m3, t = |T - Tc|/Tc, pi = 3.141592654, k_B = 1.3806504e-23.

* eta_B = (2.60 + 1.6 t) 1e-5; dpdT = (2.18 - 0.12 exp(-17.8 t)) 1e5; X_T = 0.61 rho_c + 16.5 ln t
* L_i = 1.2 k_B T^2 / [ 6 pi eta_B 1.34e-10 t^(-0.63) (1 + t^0.5) ] dpdT^2 0.423e-8 t^(-1.24) (1 + t^0.5/0.7)
* L_id = L_i exp(-36 t^2)
* rho < 0.6 rho_c: lambda_c = L_id X_T^2/(X_T^2 + (0.6 rho_c - 0.96 rho_c)^2) rho^2/(0.6 rho_c)^2
* else lambda_c = L_id X_T^2/(X_T^2 + (rho - 0.96 rho_c)^2)

---

## 9. Thermal conductivity: fluid-specific correlations

### 9.1 Water (`TR:992-1053`)

Huber et al., J. Phys. Chem. Ref. Data 41 (2012) 033102; IAPWS R15-11.

T* = 647.096 K, rho* = 322 kg/m3, p* = 22.064e6 Pa, lambda* = 1e-3 W/(m K), mu* = 1e-6 Pa s, R = 461.51805 J/(kg K) (**fixed**, not from the EOS), pi = 3.141592654 (**ten digits**).

* L0 = sqrt(Tb)/( 2.443221e-3 + 1.323095e-2/Tb + 6.770357e-3/Tb^2 - 3.454586e-3/Tb^3 + 4.096266e-4/Tb^4 )
* L1 = exp( rb sum_{i=0..4} sum_{j=0..5} L_ij (1/Tb - 1)^i (rb - 1)^j )

| i\j | 0 | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|
| 0 | 1.60397357 | -0.646013523 | 0.111443906 | 0.102997357 | -0.0504123634 | 0.00609859258 |
| 1 | 2.33771842 | -2.78843778 | 1.53616167 | -0.463045512 | 0.0832827019 | -0.00719201245 |
| 2 | 2.19650529 | -4.54580785 | 3.55777244 | -1.40944978 | 0.275418278 | -0.0205938816 |
| 3 | -1.21051378 | 1.60812989 | -0.621178141 | 0.0716373224 | 0 | 0 |
| 4 | -2.7203370 | 4.57586331 | -3.18369245 | 1.1168348 | -0.19268305 | 0.012913842 |

Critical part:

* Dchi exactly as for the water viscosity (5.1) but with the fixed R above
* xi = 0 if Dchi < 0, else 0.13 (Dchi/0.06)^(0.630/1.239) nm; y = xi/0.4
* kappa = cp/cv
* Z = 0 if y < 1.2e-7, else Z = 2/(pi y) { (1 - 1/kappa) arctan y + y/kappa - [ 1 - exp( -1/(1/y + y^2/(3 rb^2)) ) ] }
* L2 = 177.8514 rb (cp/R) Tb / (eta/mu*) Z, eta being the full water viscosity **including** its own critical factor
* lambda = (L0 L1 + L2) lambda*

### 9.2 Heavy water, 2021 formulation, the active one (`TR:949-990`)

IAPWS R18-21; Huber et al., J. Phys. Chem. Ref. Data 51 (2022) 013102. T* = 643.847 K, rho* = 356.0 kg/m3.

* L0 = sqrt(Tb) (1 + 3.3620798 Tb - 1.0191198 Tb^2 + 2.8518117 Tb^3) / (0.10779213 - 0.034637234 Tb + 0.036603464 Tb^2 + 0.0091018912 Tb^3)
* L1 = exp( rb sum_{i=0..4} (1/Tb - 1)^i sum_{j=0..5} L_ij (rb - 1)^j )

| i\j | 0 | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|
| 0 | 1.50933576 | -0.65831078 | 0.111174263 | 0.140185152 | -0.0656227722 | 0.00785155213 |
| 1 | 2.8414715 | -2.9826577 | 1.34357932 | -0.599233641 | 0.28116337 | -0.0533292833 |
| 2 | 4.86095723 | -6.19784468 | 2.20941867 | 0.224691518 | -0.322191265 | 0.0596204654 |
| 3 | 2.06156007 | -3.48612456 | 1.47962309 | 0.625101458 | -0.56123225 | 0.0974446139 |
| 4 | -2.06105687 | 0.416240028 | 2.92524513 | -2.81703583 | 1.00551476 | -0.127884416 |

* y = xi/(0.36e-9 m) with xi from 5.2. If y < 1.2e-7 the critical part is 0.
* Z as in 9.1 (full-precision pi, rb = rho/356), kappa = cp/cv
* critical part = 175.9870 rb (cp/415.15199) Tb / (eta/1e-6) Z 1e-3, eta = full viscosity of 5.2
* lambda = L0 L1 1e-3 + critical part

### 9.3 Heavy water, 2007 formulation (`TR:932-947`), selectable as `HeavyWater`, not active

T* = 643.847 K, rho* = 358 kg/m3, lambda* = 0.742128e-3 W/(m K).

* l0 = 1 + 37.3223 Tb + 22.5485 Tb^2 + 13.0465 Tb^3 - 2.60735 Tb^5
* Dl = -167.310 (1 - exp(-2.506 rb)) + 483.656 rb - 191.039 rb^2 + 73.0358 rb^3 - 7.57467 rb^4
* f1 = exp(0.144847 Tb - 5.64493 Tb^2); f2 = exp(-2.8 (rb - 1)^2) - 0.080738543 exp(-17.9430 (rb - 0.125698)^2)
* t = Tb/(|Tb - 1.1| + 1.1); f3 = 1 + exp(60 (t - 1) + 20); f4 = 1 + exp(100 (t - 1) + 15)
* Dlc = 35429.6 f1 f2 [ 1 + f2^2 ( 5e9 f1^4/f3 + 3.5 f2/f4 ) ]
* DlL = -741.112 f1^1.2 [ 1 - exp(-(rb/2.5)^10) ]
* lambda = lambda* (l0 + Dl + Dlc + DlL)

### 9.4 Methane (`TR:1173-1250`)

Friend, Ely, Ingham, J. Phys. Chem. Ref. Data 18 (1989) 583. delta = rho_molar/10139.0, tau = 190.55/T. These are the paper's values. alpha^r derivatives come from the active EOS at the actual state. The routine has its own viscosity (the paper's), it does not use the active methane viscosity.

Viscosity in uPa s, t = T/174:

* eta0 = 10.50 sqrt(t) sum_{i=1..9} C_i t^((i-1)/3 - 1), C as for ethane (5.8)
* eta_r = 12.149 [ sum_{i=1..9} g_i delta^(r_i) tau^(s_i) ] / [ 1 + sum_{i=10,11} g_i delta^(r_i) tau^(s_i) ], exponents r, s as in the ethane table (5.9), g = {0.41250137, -0.14390912, 0.10366993, 0.40287464, -0.24903524, -0.12953131, 0.06575776, 0.02566628, -0.03716526, -0.38798341, 0.03533815}

Dilute part [mW/(m K)]: lambda0 = 0.51828 eta0 [ 3.75 - f_int ( tau_EOS^2 alpha0_tautau + 1.5 ) ], f_int = 1.458850 - 0.4377162/t. (tau_EOS^2 alpha0_tautau is negative and equals 1 - cp0/R.)

Residual part [mW/(m K)]: 6.29638 [ sum_{i=1..6} j_i delta^(r_i) tau^(s_i) + 1.5554612 delta^2/ds ]

| i | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|
| r | 1 | 3 | 4 | 4 | 5 | 5 |
| s | 0 | 0 | 0 | 1 | 0 | 1 |
| j | 2.4149207 | 0.55166331 | -0.52837734 | 0.073809553 | 0.24465507 | -0.047613626 |

ds = 1, except when T < T_crit and rho < rho_crit (of the EOS): then ds = saturated-vapour density from the **ancillary equation** at T, divided by the critical density. This makes lambda discontinuous at the critical isochore and isotherm.

Critical part [mW/(m K)]: with T' = 1 - 1/tau, r' = 1 - delta,

* F = exp( -2.646 sqrt|T'| - 2.678 r'^2 + 0.637 r' )
* lambda_c = 91.855/( (eta0 + eta_r) tau^2 ) [ 1 + delta alpha^r_delta - delta tau alpha^r_deltatau ]^2 chi^0.4681 F
* chi, the reduced susceptibility:
  * |T'| < 0.03 and |r'| < 1e-16: chi = 0.0801 |T'|^(-1.190)
  * |T'| < 0.03 and 1e-16 <= |r'| < 0.03, with z = |r'|^(-1/0.355):
    * Om = -1.401 T' z
    * th = 1 + 0.287 (1 - 6.098 T' z)^(0.71) if T' < z/6.098, else 1
    * chi = 0.1133 |r'|^(-3.352) th^0.732 / ( th + Om (th + 0.535) )
  * otherwise chi = 0.28631 delta tau / (1 + 2 delta alpha^r_delta + delta^2 alpha^r_deltadelta)

lambda = 1e-3 (sum of the three). The test on T' for th is wrong below the critical temperature, see bug 16.6.

### 9.5 Helium (`TR:1115-1172`)

Hands and Arp, Cryogenics 21 (1981) 697. rho in kg/m3.

* lambda0 = 2.7870034e-3 T^0.7034007057 exp( 3.739232544/T - 26.20316969/T^2 + 59.82252246/T^3 - 49.26397634/T^4 )
* lambda_e, with u = T^(1/3):
  * (1.862970530e-4 - 7.275964435e-7 T - 1.427549651e-4 u + 3.290833592e-5 u^2) rho
  * + (-5.213335363e-8 + 4.492659933e-8 u - 5.924416513e-9 u^2) rho^3
  * + (7.087321137e-6 - 6.013335678e-6 u + 8.067145814e-7 u^2 + 3.995125013e-7/T) rho^2 ln(rho/68.0)
* lambda_c = 0 unless 3.5 K < T < 12 K (both strict), then:
  * x0 = 0.392, E1 = 2.8461, E2 = 0.27156, b = 0.3554, g = 1.1743, d = 4.304, rho_c = 69.158 kg/m3, T_c = 5.18992 K, p_c = 2.2746e5 Pa
  * dT = |1 - T/T_c|, dr = |1 - rho/rho_c|, W = (dT/0.2)^2 + (dr/0.25)^2
  * K = K_T (isothermal compressibility from the EOS, 1/Pa) if W > 1, otherwise K = W K_T + (1 - W) K' with
    * x = (dT/dr)^(1/b), u = 1 + x/x0, A = 1 + E2 u^(2/b)   (**as in the original program; wrong, see bug 16.1**)
    * h = E1 u A^((g-1)/(2b))
    * h' = dh/dx = (E1/x0) A^((g-1)/(2b) - 1) [ A + (g - 1)/b^2 E2 u^(2/b) ]
    * 1/K' = p_c (rho/rho_c)^2 dr^(d-1) ( d h - (x/b) h' )
  * lambda_c = 3.4685233e-17 x 3.726229668 sqrt(K) T^2/(rho eta) (dp/dT)_rho^2 exp( -18.66 dT^2 - 4.25 dr^4 ), eta = full viscosity

The two leading constants come from REFPROP; the source comment says their origin is unknown.

### 9.6 R23 (`TR:1055-1080`)

Same structure and paper as 5.6, in mW/(m K): c_L = 68.345 mol/L, C1 = 0.94215, C2 = 0.14914, DG = 2508.58 J/mol, lambda_DG = -2.5370 + 0.05366 T, critical amplitude 25, c_c = 7.5114, T_c = 299.2793 K, Ru = 8.31451. Multiply the sum by 1e-3.

### 9.7 Fluid-specific dilute terms

* **Carbon dioxide, active** (`TR:897`), Huber et al., J. Phys. Chem. Ref. Data 45 (2016), Eq. 3: lambda0 = 1e-3 tau^(-1/2)/(0.0151874307 + 0.0280674040 tau + 0.0228564190 tau^2 - 0.00741624210 tau^3), tau of the EOS.
* **Ethane** (`TR:907`), Friend et al. (1991): tau = 305.33/T, T* = T/245, f_int = 1.7104147 - 0.6936482/T*, lambda0 = 0.276505e-3 eta0[uPa s] [ 3.75 - f_int (tau^2 alpha0_tautau + 1.5) ]. Here tau is 305.33/T but alpha0_tautau is taken from the EOS at its own tau.
* **Carbon dioxide `CO2`, not active** (`TR:865`), Vesovic et al., J. Phys. Chem. Ref. Data 19 (1990): c_int = 1 + exp(-183.5/T) sum_{i=1..5} c_i (T/100)^(2-i), c = {2.387869e-2, 4.350794, -10.33404, 7.981590, -1.940558}; r^2 = (2/5) c_int; G = sum_{i=0..7} b_i/(T/251.196)^i, b = {0.4226159, 0.6280115, -0.5387661, 0.6735941, 0, 0, -0.4362677, 0.2255388}; lambda0 = 0.475598e-3 sqrt(T)(1 + r^2)/G.

---

## 10. Extended corresponding states: solver and conductivity

### 10.1 Conformal-state solver (`TR:1252-1311`)

Purpose: find (T0, rho0) of the reference fluid at which it has the same residual Helmholtz energy and the same compressibility factor as the fluid of interest:

* r1 = alpha^r_0(T0, rho0) - alpha^r(T, rho) = 0
* r2 = Z_0(T0, rho0) - Z(T, rho) = 0, with Z = 1 + delta alpha^r_delta

Start: T0 = T Tc0/Tc, rho0 = rho rho_c0/rho_c (shape factors theta = phi = 1).

Tc and rho_c here are the "critical" values that the EOS object reports. With default settings and a pure fluid with superancillary equations that is the **numerically determined critical point of the superancillary**, not the value in the file (`HB:1363-1401`). It affects only the start and the approximate Jacobian, hence the last digits and which states converge.

Iteration (the reference state is always treated as homogeneous, never flashed):

1. Newton step v from J v = -r, with
   * J11 = alpha^r_tau (-Tc0/T0^2), J12 = alpha^r_delta/rho_c0
   * J21 = delta alpha^r_deltatau (-Tc0/T0^2), J22 = (delta alpha^r_deltadelta + alpha^r_delta)/rho_c0
   * the 2x2 system is solved by QR with column pivoting (rank-revealing)
2. Try fractions 1, 1/2, 1/4, ... of the step while the fraction is > 0.001 (ten trials). Accept the first with |r|_new <= |r|_old (Euclidean norm). A trial that raises an error (for example a negative temperature or density) counts as failed. A NaN norm is accepted, because the test is "reject if greater", and it also ends the iteration in step 5.
3. No fraction accepted: value error `Not able to get a solution`.
4. After more than 50 steps: value error `conformal_state_solver took too many iterations; residual is ...; prior was ...`.
5. Stop when |r| <= 1e-9.

Because the test comes after a step, at least one step is always made.

A public function gives access to the solver: if the caller passes negative T and rho the start above is used, otherwise the given values are the start (`HB:1205-1229`).

**Known weakness.** At low density both equations reduce to the same one (alpha^r = B rho and Z - 1 = B rho), so the Jacobian is nearly singular and often no root exists. The DLL fails for many vapour states, see 16.5.

### 10.2 Conductivity (`TR:1408-1487`)

McLinden, Klein, Perkins, Int. J. Refrig. 23 (2000) 43; Huber et al. (2003).

1. psi = sum a_i (rho/rhomolar_reducing)^(t_i); f_int = sum c_i (T/T_reducing)^(s_i)
2. eta0 = kinetic theory in uPa s, using sigma and eps/k of the active **viscosity** block (or their estimate)
3. lambda_int = f_int eta0 (cp0 - 2.5 R) / 1000, cp0 and R per kg in J/(kg K)
4. lambda_trans = (15/4) R eta0 1e-6 (R per kg)
5. Conformal state as in 10.1. A failure is reported as `Conformal state solver failed; error was <text>`
6. f = T/T0, h = rho0/rho
7. lambda_bg,0 = residual conductivity of the reference fluid at (T0, rho0 psi)
8. lambda_c = Olchowy-Sengers term (8.1) of the fluid itself with **all default parameters**
9. lambda = lambda_int + lambda_trans + lambda_bg,0 sqrt(f) h^(-2/3) sqrt(M0/M) + lambda_c

Note M0/M here and M/M0 in the viscosity.

---

## 11. Surface tension

### 11.1 When it is available (`HB:769-779`)

* Mixture: not-implemented error (`surface tension not implemented for mixtures`).
* Pure fluid: the phase must be two-phase or critical point, otherwise value error `surface tension is only defined within the two-phase region; Try PQ or QT inputs`.
* The value depends on T only, not on Q.
* It can also be obtained as a "saturation ancillary" from T alone, without a phase check (`HB:749-750`).

### 11.2 Equation (`include/CoolProp/fluids/Ancillaries.h:25-64`)

sigma = sum a_i (1 - T/Tc)^(n_i)

Tc is the one stored in the surface-tension block. Lists a and n must have equal length. No data: not-implemented error `surface tension curve not provided`. T > Tc: value error `Must be saturated state : T <= Tc`.

Sources: mostly Mulero, Cachadina, Parra, J. Phys. Chem. Ref. Data 41 (2012) 043105 and Mulero and Cachadina, 43 (2014) 023104; Okada et al. (1999) for the R4xx/R5xx blends. The key is in each block.

### 11.3 Differences between the block's Tc and the EOS critical temperature

Found by comparing all files:

* Block Tc below the EOS value, so the last fraction of a kelvin raises an error: ethanol (-0.81 K), ammonia (-0.16), R407C (-0.115), R404A (-0.09), R1234ze(E) (-0.01), isobutane (-0.007), R507A (-0.005), carbon dioxide and sulfur hexafluoride (-0.0002). DLL: ammonia at 405.5 K and ethanol at 514.2 K, Q = 0, give the "T <= Tc" error.
* Block Tc above the EOS value, so sigma does not reach 0 at the critical point: methanol (+0.88), D5 (+0.85), n-octane (+0.58), MD3M (+0.36), R245fa (+0.15), R13 (+0.12), neon (+0.09), R410A (+0.07), R11, R161 (+0.05), cyclohexane (+0.04).
* The equation becomes slightly negative just below Tc for sulfur dioxide (down to -1.07e-3 N/m), benzene, sulfur hexafluoride, methane, R12, xenon, n-hexane, R236EA (all between -1.2e-5 and -3e-7 N/m). See 16.8.

No clipping is done. Negative values are returned as they are.

---

## 12. The expression language

Many correlations are stored in the fluid file as text formulas. A small interpreter evaluates them. The new library needs the same language to use the data files unchanged, or a one-off conversion.
Source: `src/expression/Expression.cpp`, `ExpressionBlock.cpp`, `ExpressionCorrelation.cpp`.

### 12.1 Block

`{ "type": "expression", "formula": text, "state_variables": [names], "constants": {name: number}, "arrays": {name: [numbers]} }`. Other keys are ignored. The result is the contribution in base SI units (Pa s or W/(m K)). An initial-density block returns the complete contribution, not a virial coefficient.

### 12.2 Lexical rules

* Numbers: `digits[.digits][e[+-]digits]` or `.digits`, independent of locale. Out of the double range: error. An exponent letter without digits after it is not part of the number.
* Identifiers: letter or underscore, then letters, digits, underscores; case-sensitive. Keywords: `let`, `sum`.
* Statement separators: newline or `;`. Repeated separators are allowed. Other white space is ignored.
* Operators `+ - * / ^ ( ) [ ] , : =`. Any other character is an error. Error positions are 1-based columns.

### 12.3 Grammar

A formula is any number of `let name = expression` statements followed by one final expression, which is the value. Anything after it is an error.

| Construct | Strength | Note |
|---|---|---|
| `a + b`, `a - b` | 10, left | |
| `a * b`, `a / b` | 20, left | |
| `-a` | 25 | -2^2 = -4; -a*b = (-a)*b; there is no unary plus |
| `a ^ b` | 30, **right** | 2^3^2 = 2^9; 2^-3^2 = 2^(-(3^2)) |
| `f(x)` | | exp, ln, log10, sqrt, abs, sinh, cosh, tanh, sin, cos, atan; pow(x, y) has two arguments |
| `sum(i: body)` | | see 12.4 |
| `name[i]` | | only inside a sum |

### 12.4 Sums

* The index runs from 0 to n - 1. n is the common length of all arrays in the body. Different lengths, zero length or no array at all is an error.
* The subscript must be the plain index (`a[i]`, not `a[i+1]`).
* The index can be used as a number. `sum(i: a[i]*Tr^i)` therefore starts with Tr^0.
* Sums cannot be nested.
* Terms are added in index order starting from 0.0.

### 12.5 Names

Resolution order: an earlier `let`, then a declared state variable, then a constant. A `let` sees only earlier `let`s.

State variables that may be declared: `T`, `P`, `Dmolar`, `Dmass`, `molar_mass`, `Smolar_residual`, `Bvirial`, `dBvirial_dT`, all in SI units with the meanings of the main interface.

Errors at load time (all are prefixed with `expression block failed for fluid <name>: `): name not in the list above; declared twice, also through an alias; declared but unused; used but not declared; collision of a state variable with a constant or an array; `let` with the name of a declared state variable; unknown array, function or name; wrong number of arguments (`EX:615-864`).

### 12.6 Evaluation

* Plain double arithmetic. Infinity and NaN may appear inside a formula and pass through without an error.
* The state inputs are checked: a non-finite one is an error `expression input '<name>' is <value>, not a finite number -- has the state been updated?`.
* `^` and `pow` are the C library power function. `x^2` is not special-cased in meaning. Results differ from repeated multiplication only in the last digit.

### 12.7 Forms that occur in the data

Written out here so that a team that prefers typed terms to an interpreter can see what is needed:

* dilute: A exp( sum a_i (ln(T/T_ref))^(p_i) ); or C sqrt(T)/(sigma^2 exp(polynomial in ln T*)); or a ratio of polynomials in T/Tc
* initial density: eta0 B*(T*) x constant x rho, with the Rainwater-Friend polynomial
* higher order: rhor^(2/3) sqrt(Tr) times a sum of power terms, plain sums of Tr^t rhor^d, or sums plus a rational part
* residual conductivity: sum (B1_i + B2_i T/Tc) rhor^(d_i). **The exponents are given by an array d**; read them rather than assuming 1..5
* krypton viscosity is an entropy-scaling form: s+ = -s^r/R, eta = (rho N_A)^(2/3) sqrt(m k_B T) [ f (exp(sum d_i (s+)^(p_i)) - 1) + eta0/sqrt(m k_B T) ((B + T dB/dT)/N_A)^(2/3) ] / (s+)^(2/3). Because the total contains the dilute limit already, eta0 is subtracted so that the sum of terms is right (`dev/fluids/Krypton.json`)

---

## 13. Which fluid uses which model (first entry of each list)

137 fluid files; 76 have a viscosity model, 72 of these also a conductivity model. BibTeX keys refer to BIB.

### 13.1 Viscosity

| Model | Fluids (key) |
|---|---|
| Expression | Ammonia (Monogenidou-JPCRD-2018-ammonia), EthylBenzene (Meng-JPCRD-2017), Ethylene (Sotiriadou-IJT-2024-ethene), Krypton (Polychroniadou-IJT-2022), Methane (Sotiriadou-IJT-2025), Nitrogen (Huber-IJT-2024), Novec649 (Wen-JCED-2017), PropyleneGlycol (Velliadou-IJT-2022), R1234yf and R1234ze(E) (Huber-IJR-2016), R161 (Tsolakidou-JPCRD-2017), R245fa (Perkins-JCED-2016), R32 (Velliadou-IJT-2022), Tetrahydrofuran (Sotiriadou-IJT-2024), Xenon (Velliadou-IJT-2021 and correction), n-Undecane (Assael-JPCRD-2017) |
| Complete hard-coded | Water, HeavyWater, Helium, R23, Methanol, o-, m-, p-Xylene |
| ECS, reference R134a | R11, R12, R143a (Klein-IJR-1997); R116, R236EA, R236FA (Huber-IECR-2003); R1132a (Huber-NISTIR-8209) |
| ECS, reference n-Propane | Propylene, R13, R141b, R142b, R218, R227EA, RC318 (Huber-IECR-2003) |
| ECS, reference Nitrogen | R14 (Huber-IECR-2003) |
| rhosr-CS | R1233zd(E), R124, R152A, R22 |
| Chung | Cyclopentane, Isopentane |
| collision integral + Batschinski-Hildebrand | Air, Argon, Oxygen (Lemmon-IJT-2004), DimethylEther (Meng-JCED-2012) |
| the same with Rainwater-Friend | IsoButane (Vogel-IJT-2000), n-Butane (Vogel-HTHP-1999), n-Propane (Vogel-JPCRD-1998), n-Octane, n-Nonane, n-Decane (Huber-FPE-2004), n-Dodecane (Huber-EF-2004), R134a (Huber-IECR-2003) |
| kinetic theory + Rainwater-Friend + B-H | R125 (Huber-IECR-2006) |
| powers of T + B-H | Ethanol (with Rainwater-Friend, Kiselev-IECR-2005), R123 (Tanaka-IJT-1996), R404A, R407C, R410A, R507A (Geller-PURDUE-2000) |
| collision integral + Rainwater-Friend + hard-coded higher order | Benzene, Toluene, Hydrogen, ParaHydrogen, n-Hexane, n-Heptane |
| hard-coded dilute + Rainwater-Friend + hard-coded higher order | CarbonDioxide |
| hard-coded dilute + hard-coded higher order | Ethane |
| hard-coded dilute + empirical + B-H | CycloHexane |
| friction theory | HydrogenSulfide (dilute as powers of T*, with Rainwater-Friend), SulfurHexafluoride (powers of T), n-Pentane (powers of Tr) |

### 13.2 Conductivity

| Model | Fluids (key) |
|---|---|
| Expression + Olchowy-Sengers | Ammonia, CycloHexane (Koutian-JPCRD-2017), Ethylene and Propylene (Assael-JPCRD-2016), Nitrogen (Sotiriadou-IJT-2025), Novec649 (Perkins-JCED-2018), R1233zd(E) (Perkins-JCED-2017), R161, R245fa, Tetrahydrofuran, Xenon (Velliadou-IJT-2021), n-Undecane |
| Complete hard-coded | Water, HeavyWater, Helium, Methane, R23 |
| ECS, reference R134a | R11, R12, R143a, R22 (McLinden-IJR-2000); R116, R236EA, R236FA (Huber-IECR-2003); R1132a (Huber-NISTIR-8209) |
| ECS, reference n-Propane | R124, R13, R141b, R142b, R218, R227EA, R32, RC318 (Huber-IECR-2003) |
| ECS, reference Nitrogen | R14 (Huber-IECR-2003) |
| eta0 and polynomial + polynomial and exponential + Olchowy-Sengers | Air, Argon, Oxygen (Lemmon-IJT-2004) |
| hard-coded dilute + polynomial + Olchowy-Sengers | CarbonDioxide (Huber-JPCRD-2016), Ethane (Friend-JPCRD-1991) |
| ratio of polynomials + polynomial + R123 term | R123 |
| ratio of polynomials + polynomial, critical part `None` | R404A, R407C, R410A, R507A (Geller-IJT-2001) |
| ratio of polynomials + polynomial + Olchowy-Sengers | all others that have a model: Benzene, Cyclopentane, Ethanol, EthylBenzene, Hydrogen, IsoButane, Isopentane, Methanol, ParaHydrogen, R1234yf, R1234ze(E), R125, R134a, R152A, SulfurHexafluoride, Toluene, xylenes, n-Propane, n-Butane, n-Pentane to n-Decane, n-Dodecane |

Viscosity but no conductivity: DimethylEther, HydrogenSulfide, Krypton, PropyleneGlycol.

### 13.3 No surface tension data

Air, Chlorine, Dichloroethane, EthyleneOxide, HFE143m, HydrogenChloride, MethylLinolenate, Novec649, OrthoDeuterium, OrthoHydrogen, ParaDeuterium, PropyleneGlycol, R1123, R1130(E), R1132(E), R115, R1224yd(Z), R1233zd(E), R1243zf, R1336mzz(E), R1336mzz(Z), R13I1, SES36, Tetrahydrofuran, VinylChloride, n-Perfluorobutane, -pentane, -hexane.

---

## 14. Validation material

Published check points with tolerances, usable as acceptance tests:

| What | Where |
|---|---|
| Viscosity, all correlations | `TESTS:59-477` |
| Conductivity | `TESTS:533-944` |
| Conductivity without critical part | `TESTS:971-1001` |
| IAPWS heavy water including critical parts | `TESTS:1055-1122`; 2007 forms `TESTS:1124-1145` |
| Separate contributions: ethylene, propylene, cyclohexane, ammonia, nitrogen, xenon | `TESTS:1147-1233` |
| Two-phase rule, mixtures | `TESTS:1257-1389` |
| Entropy scaling pins | `TESTS:1391-1430` |
| Expression language | `src/Tests/CoolProp-Tests-Expression.cpp` |

Some rows are at published (T, rho) that fall inside the dome of the current EOS. The test harness then imposes a homogeneous phase.

DLL values recorded while writing this document (for quick checks):

| State | Value |
|---|---|
| R141b, 300 K, 101325 Pa, eta | 3.990840022042553e-4 Pa s |
| R141b, 400 K, 101325 Pa, eta | 1.2447547540945909e-5 Pa s |
| R134a, 270 K two-phase, sigma | 0.011871134568641369 N/m |
| R134a, 374.18 K two-phase, sigma | 4.790426100180139e-7 N/m |
| Helium, 299.999 K, 1e5 Pa, eta | 1.992962800734041e-5 Pa s |
| Helium, 11.9999 K, 5e5 Pa, lambda | 0.020830397696162642 W/(m K) |
| Methane 0.7 + ethane 0.3, 185.5 K, 6e6 Pa, eta; lambda | 7.168020680272359e-5; 0.13933265818987356 |

---

## 15. Parity risks

1. **Constants differ between routines on purpose.** N_A = 6.02214129e23 in the coded terms (some expression blocks have 6.02214076e23), k = 1.3806488e-23 in Olchowy-Sengers, pi = 3.141592654 in the water conductivity, R = 461.51805 (water lambda), 415.15199 (heavy-water lambda), 8.31451 (R23). Do not unify them.
2. **Which reducing point.** Some terms use the block's reducing values, some the EOS reducing state, some constants in the formula. Each case is stated above.
3. **Molar mass** in the collision-integral dilute term comes from the transport block.
4. **Friction theory uses the pressure of the state**, which is p_sat for saturated states and for mixture components inside their dome.
5. **Olchowy-Sengers** uses the EOS reducing pressure, a cut-off of 10 machine epsilons, the full viscosity, and default T_ref = 1.5 T_red.
6. **First list entry only**; Chung estimates replace both Lennard-Jones parameters if either is missing.
7. **Keys `q_D` (ECS) and `nu` are ignored.**
8. **ECS start values and Jacobian** use the superancillary critical point. The answer is accurate only to the 1e-9 residual, so expect relative differences around 1e-9 or larger, not 1e-15. Which vapour states fail depends on details of the step control.
9. **Mixtures**: flash first, relabel as gas afterwards.
10. **Sign conventions**: exp(+gamma delta^l) in the Batschinski-Hildebrand term, exp(-gamma delta^l) in the conductivity term.
11. **Expression sums start at 0**, `^` is right-associative and binds tighter than unary minus.
12. Integer powers are computed by repeated multiplication in the water routines and by the power function elsewhere. This matters only in the last one or two digits.
13. The model fluids depend on each other: R134a, n-Propane and Nitrogen must be finished before the ECS fluids.

---

## 16. Suspected bugs, with proof

"Proven" means that the check described was done and shows the defect. The other entries say what is missing.
Recommendation for the new library: fix 16.1 and 16.6, make 16.3 a data switch, and keep everything else identical until someone has checked the papers.
This was done later for 16.2, for R22 and R124 in 16.4, and for 16.7. `docs/DIFFERENCES.md` has the proofs, and CoolPropSharp corrects them.

### 16.1 Helium conductivity near the critical point: wrong scaled equation (`TR:1145-1159`) - proven

The code uses x = (dT/dr)^(1/b) and the inner exponent 2/b. The scaled equation of state behind this term (the "NBS equation", h(x) = E1 (1 + x/x0) [1 + E2 (1 + x/x0)^(2b)]^((g-1)/(2b)) with x = dT dr^(-1/b)) has exponent 2b. Two thermodynamic facts show which is right:

* h must grow like x^g for large x so that the compressibility on the critical isochore is finite. (1 + x/x0) (x^(2b))^((g-1)/(2b)) gives x^g. With 2/b it gives x^(1 + (g-1)/b^2), so K' tends to 0 or changes sign.
* K' must equal the isothermal compressibility of the fluid. Comparison with the helium EOS in the DLL (1/Pa):

| T [K] | rho [kg/m3] | K_T from the EOS | K' as coded | K' with x = dT dr^(-1/b) and 2b |
|---|---|---|---|---|
| 5.25 | 69.227 | 1.291e-4 | -5.886e-5 | 1.327e-4 |
| 5.30 | 69.227 | 6.262e-5 | -1.020e-6 | 6.515e-5 |
| 5.50 | 69.227 | 1.938e-5 | -9.93e-10 | 1.931e-5 |
| 5.25 | 72.000 | 1.228e-4 | 1.152e-2 | 1.144e-4 |
| 5.30 | 75.000 | 5.307e-5 | 9.894e-4 | 4.560e-5 |
| 5.30 | 60.000 | 4.619e-5 | 3.556e-4 | 5.441e-5 |

Both changes are needed; one alone does not help. Effect on lambda in mW/(m K), all stable single-phase states:

| T [K] | rho [kg/m3] | DLL | corrected |
|---|---|---|---|
| 5.25 | 69.227 | **NaN** | 23.71 |
| 5.25 | 72.0 | 96.68 | 23.43 |
| 5.25 | 65.0 | 60.68 | 22.97 |
| 5.30 | 75.0 | 39.06 | 21.00 |
| 5.50 | 60.0 | 24.93 | 17.79 |
| 5.50 | 69.227 | 16.52 | 18.92 |

An independent C# implementation reproduces the DLL to all printed digits with the coded form, so the difference is not a transcription effect. The published test points are not affected, because only one of them (5.2 K, 2.3 bar) lies in the region W <= 1, near its edge: DLL 21.66, corrected 21.52, published 20.2.

The derivative for the corrected form is h' = (E1/x0) A^((g-1)/(2b) - 1) [ A + (g - 1) E2 u^(2b) ] with A = 1 + E2 u^(2b), u = 1 + x/x0. At dr = 0 the expression is infinity times zero; use the limit or fall back to K_T.

### 16.2 n-Pentane viscosity about 20 % too low in the liquid (`dev/fluids/n-Pentane.json`, `higher_order.Ai[0]`) - strong suspicion

The file itself contains a note saying that the sign of Ai[0] "seems backwards" compared with the paper and that the REFPROP 9.1 value was taken. With the shipped negative sign the liquid viscosity is far too low; with the opposite sign it is close to handbook values:

| T [K], p | shipped [uPa s] | sign of Ai[0] reversed | handbook (from memory, to be confirmed) |
|---|---|---|---|
| 248.15, 1 bar | 297.8 | 334.6 | about 351 |
| 273.15, 1 bar | 231.5 | 267.1 | about 274 |
| 298.15, 1 atm | 179.8 | 214.0 | about 224 |

The active EOS (Thol 2019) differs from the one used when the correlation was fitted (Span-Wagner). Loading the Span-Wagner EOS from the same file changes the result by less than 1 % at 298 K, so the EOS is not the cause. There is no viscosity test point for n-pentane in the test file.
To prove: compare with the table of check values in Quinones-Cisneros and Deiters (2006) and one independent measured value for liquid n-pentane at 298.15 K.

### 16.3 ECS conductivity ignores the fluid's `q_D` (`FL:733-745`, `TR:1481`) - proven that the data are ignored

Every ECS conductivity block except R1132a has a key `q_D`. The reader never looks at it and the enhancement uses the default 2e9 1/m. Proof with the DLL: adding a copy of the fluid with `q_D` changed to 5e8 gives exactly the same conductivity. Five fluids have a value other than 2e9. At T = 1.01 Tc and rho = rho_c:

| Fluid | `q_D` in the file [1/m] | lambda from the DLL [mW/(m K)] | with the file's value | change |
|---|---|---|---|---|
| R14 | 4.4137e9 | 39.70 | 44.72 | +12.6 % |
| R13 | 2.8601e9 | 49.51 | 51.93 | +4.9 % |
| R142b | 1.6243e9 | 57.24 | 55.26 | -3.5 % |
| R218 | 9.1707e8 | 41.29 | 35.28 | -14.6 % |
| RC318 | 2.8083e9 | 44.47 | 47.37 | +6.5 % |

To prove that the file's values are the intended ones, check the table of Huber et al. (2003).

### 16.4 R22, R124, R32: fitted Lennard-Jones parameters are not used in the ECS conductivity (`FL:797-802`) - medium

The conductivity model of these fluids was published with fitted sigma and eps/k. These numbers sit in a later, never-read viscosity entry (R22: 4.666e-10 m, 284.72 K; R124: 5.501e-10 m, 275.8 K; R32: 4.098e-10 m, 289.65 K), because the first viscosity entry is a newer model without them. The Chung estimate is used instead. Putting the fitted values into the first entry changes:

| Fluid, 300 K, rho -> 0 | eta [uPa s] | lambda [mW/(m K)] |
|---|---|---|
| R22 | 13.868 -> 12.735 | 11.587 -> 10.640 |
| R124 | 12.971 -> 11.697 | 13.278 -> 11.974 |
| R32 | unchanged (expression) | 13.656 -> 12.892 |

To prove: published dilute-gas values. For R22 vapour near 300 K handbooks give roughly 12.6 uPa s and 10.5-11 mW/(m K), which favours the fitted values (from memory, to be confirmed). For the **viscosity** the entropy-scaling paper may have used the Chung estimate on purpose, so change only the conductivity unless the paper says otherwise.

### 16.5 ECS fluids: no viscosity or conductivity for many vapour states (`TR:1252-1311`) - proven

Scan along the saturated-vapour line with the DLL (steps of 0.01 in T/Tc from 0.5 or the triple point to 0.99). Failures of the viscosity:

| Fluid | failing range of T/Tc |
|---|---|
| R141b | 0.50-0.76 |
| R142b | 0.50-0.74 |
| R218 | 0.50-0.78 |
| RC318 | 0.61-0.75 |
| R227EA | 0.50-0.66 |
| R143a | 0.50-0.56 |
| R13 | 0.50-0.52 |
| R1132a | 0.50 and 0.56 |
| R236FA | 0.58 |

The conductivity of R124 (23 of 50 points) and R32 (17 of 50) and R22 (1 point) fails too. Example: saturated R141b vapour at 270 K gives `Not able to get a solution`. At 300 K, R11 works at 1e-6 and at 5 mol/m3 but fails at 1e-4 to 1 mol/m3.
Physically these are normal gas states: the viscosity tends to the dilute value and the background is tiny. So it is a defect of the method, not of the state. A new library could fall back to theta = phi = 1 (the start values) when the solver fails at low density. That is a deliberate extension: the original gives an error there, so no number changes.

### 16.6 Methane conductivity: wrong test for theta (`TR:1234`) - proven, small effect

The bracket 1 + S T' z with S = -6.098 and z = |r'|^(-1/beta) is positive when T' < 1/(6.098 z) = |r'|^(+1/beta)/6.098. The code compares T' with z/6.098 instead, so the exponent has the wrong sign. For 1/(6.098 z) < T' < z/6.098 a negative number is raised to the power 0.71, giving NaN. Here T' = 1 - T/190.55, so positive T' means below the critical temperature, and the affected states (|r'| < 0.03, T' > 0) lie inside the two-phase dome except within a few mK of Tc. They can be reached with an imposed phase or as a mixture component. Checked with the DLL: with an imposed liquid phase at 190 to 190.5 K and |r'| between 0.01 and 0.03 the result is NaN. For |r'| >= 0.03 inside the spinodal NaN comes from the other branch (negative susceptibility), which is a limit of the equation, not a coding error.

### 16.7 Helium viscosity jumps by 2 % at 100 K (`TR:495-504`) - low

See 5.4. This may be a property of the published equation: the report's text joins the two parts, but it is described as unclear in the source comment. To prove: NIST TN 1334, section on viscosity. Keep as is.

### 16.8 Negative surface tension below the critical point - low

A surface tension must be positive. The sulfur dioxide equation gives -1.07e-3 N/m at 428 K, -3.3e-4 at 420 K and +3.7e-4 at 415 K (Tc = 430.64 K). The term -0.0114 (1 - T/Tc)^0.364 dominates near Tc. It may be a misprint in the data file or a weakness of the published fit. To prove: compare a and n with the sulfur dioxide row of Mulero et al. (2012). The other fluids in 11.3 have the same effect about 100 times smaller.

### 16.9 Cosmetic

* The error for an unknown higher-order viscosity type or critical conductivity type prints the number of the *dilute viscosity* type (`HB:891`, `HB:1154`).
* `residual: {hardcoded: CO2}` loads but can never be evaluated (`FL:926-930`, `HB:1164-1179`).

---

## 17. Not covered

* Coefficients in the JSON files were not compared with the papers, except where a test or a check above touches them.
* Handbook values in 16.2 and 16.4 are from memory and need a citation before they count as proof.
* `TransportRoutines.h`, `include/CoolProp/expression/detail/Lexer.h` and the bodies of `CoolProp-Tests-Expression.cpp` were not read in detail. The grammar comes from `Expression.cpp`.
* Transport in the incompressible, IF97, REFPROP, SVDSBTL and tabular backends belongs to other documents.
* The numerically determined (superancillary) critical point used by the ECS solver belongs to the pure-fluid EOS document.
