# 06 Humid air and ice: behaviour specification

Reference version: CoolProp 8.1.0. Locations are `path:line` relative to the CoolProp source root.
`HA` is short for `src/HumidAirProp.cpp` and `ICE` for `src/Ice.cpp`.

Statements marked **[checked]** were confirmed by calling the reference `CoolProp.dll`. An independent C# model was
written from the equations in sections 4 to 9 and compared with the DLL on a grid of
T = 230..550 K, p = 20 kPa..10 MPa and RH = 0, 0.3, 1. The results were:

| Quantity | Agreement with the DLL |
|---|---|
| psi_w, V, H, M, K | a few 1e-16 relative |
| S | mostly 1e-15 (one point at 1e-11, where s is close to 0) |
| cp | 5e-11 or better |
| wet bulb | satisfies the energy balance of section 8 to about 1e-10 K |

---

## 1. Purpose and model

Humid air is a binary mixture of dry air (a pseudo-pure gas) and water vapour. Its state is fixed by dry-bulb
temperature T, total pressure p and water mole fraction psi_w. Every other quantity is computed from these three.

The model is the ASHRAE RP-1485 real-gas model:

> S. Herrmann, H.-J. Kretzschmar, D. P. Gatley, "Thermodynamic Properties of Real Moist Air, Dry Air, Steam, Water,
> and Ice (RP-1485)", HVAC&R Research 15(5), 961-986, 2009, doi 10.1080/10789669.2009.10390874
> (`CoolPropBibTeXLibrary.bib:1112`, `Web/fluid_properties/HumidAir.rst:10`).

Main ingredients:

* a virial equation of state for the gas mixture, truncated after the third coefficient;
* pure-component virials and ideal-gas functions from the reference equations of state of air (Lemmon et al.,
  JPCRD 2000) and water (IAPWS-95, Wagner and Pruss, JPCRD 2002);
* published cross virials;
* an enhancement factor f(T, p) that corrects the pure-water saturation pressure for the presence of air;
* the IAPWS Gibbs function for ice Ih and the IAPWS sublimation-pressure equation below 273.16 K;
* IAPWS-IF97 for the explicit saturation pressure and for the compressed-liquid density;
* Wilke mixing for viscosity and conductivity (Tsilingiris).

---

## 2. Public functions

### 2.1 Main function

`HAPropsSI(output, name1, value1, name2, value2, name3, value3)`, all in base SI units (HA:2136-2267).

One of the three inputs must be pressure `P`. The other two must be of different kinds.
On any failure the function returns positive infinity and stores a message as the global error string. It never throws.
A new library may throw instead, but the set of accepted and rejected states must be the same.

### 2.2 Names, aliases and units

Matching is case sensitive (HA:1482-1536). "da" means per kg of dry air and "ha" per kg of humid air.
`Cp` is not a valid name, `C` and `cp` are. **[checked]**

| Quantity | Names | Unit |
|---|---|---|
| Dry-bulb temperature | `T`, `Tdb`, `T_db` | K |
| Pressure | `P` | Pa |
| Humidity ratio W | `W`, `Omega`, `HumRat` | kg water / kg da |
| Water mole fraction | `psi_w`, `Y` | mol/mol |
| Relative humidity (0..1) | `R`, `RH`, `RelHum` | - |
| Dew point | `D`, `Tdp`, `T_dp`, `DewPoint` | K |
| Wet bulb | `B`, `Twb`, `T_wb`, `WetBulb` | K |
| Partial pressure of water | `P_w` | Pa |
| Volume | `V`, `Vda` ; `Vha` | m3/kg da ; m3/kg ha |
| Enthalpy | `H`, `Hda`, `Enthalpy` ; `Hha` | J/kg da ; J/kg ha |
| Internal energy | `U`, `Uda`, `InternalEnergy` ; `Uha` | J/kg da ; J/kg ha |
| Entropy | `S`, `Sda`, `Entropy` ; `Sha` | J/kg da/K ; J/kg ha/K |
| Isobaric heat capacity | `C`, `cp` ; `Cha`, `cp_ha` | J/kg da/K ; J/kg ha/K |
| Isochoric heat capacity | `CV` ; `CVha`, `cv_ha` | J/kg da/K ; J/kg ha/K |
| Viscosity | `M`, `Visc`, `mu` | Pa s |
| Thermal conductivity | `K`, `k`, `Conductivity` | W/m/K |
| Compressibility factor | `Z` | - |
| Speed of sound | `speed_of_sound` | m/s |
| Isentropic exponent | `isentropic_exponent` | - |

Any quantity is accepted as an input. Section 10 says which combinations can be solved.
An unknown name fails with a message listing T,P,R,W,D,B,H,S,M,K.

### 2.3 Order of decisions in the main function

1. Clear the working water and air states.
2. Translate all four names. An unknown name fails here.
3. If the output is the same quantity as one of the inputs, return that input value **unchecked**. This happens before
   any range check and before the check that pressure was given. For example (T; T=1000, P=101325, R=55) returns 1000.
   **[checked]**
4. Take the pressure from the first input that is `P`. If there is none, fail.
5. If the two remaining quantities are the same kind, fail.
6. Range-check the two remaining inputs (table below).
7. Solve for (T, psi_w), section 10.
8. Range-check p, then T, then psi_w.
9. Compute the output (sections 5 to 9), then range-check the output.
10. Fail if the output is not finite.

Pressure is checked only **after** the solve. An out-of-range pressure can therefore surface as another error first.

### 2.4 Range limits (HA:120-157)

Limits are inclusive and are applied to inputs, to the solved state and to the output.

| Quantity | Minimum | Maximum |
|---|---|---|
| P | 10 Pa | 10 MPa |
| T, Tdp, Twb | 130 K (-143.15 C) | 623.15 K (350 C) |
| W | 0 | 10 |
| psi_w | 0 | 0.94145 |
| RH | 0 | 1 |
| everything else | any finite number | |

A non-finite number is always rejected. In that case the limits quoted in the message are stale values from an earlier
check, e.g. "(inf) is outside the range of validity: (10) to (1e+07)" for a temperature. **[checked]**
Do not copy that defect in the message.

The configuration switch `DONT_CHECK_PROPERTY_LIMITS` makes every range check pass, including the one for non-finite
numbers (step 10 still rejects those). It also changes the dry-bulb search bracket, see section 10.3.

There is **no saturation check**. A supersaturated T, W pair is computed as if it were a homogeneous gas, except that an
RH above 1 is rejected when RH is itself the output.

### 2.5 Other public functions

| Function | Behaviour | Location |
|---|---|---|
| `HAProps` | Deprecated mixed-unit version. Multiplies inputs by 1000 and divides the output by 1000 for: K, H, Hha, S, Sha, U, Uha, C, Cha, CV, CVha, P, P_w, speed of sound, isentropic exponent. All others are unchanged. See BUG-5. | HA:1610-1689 |
| `HAProps_Aux(name, T, p, W, units)` | Diagnostic access to internals, see below. Returns infinity on error and -1 for an unknown name. Not exported from the DLL. | HA:2269-2423 |
| `cair_sat(T)` | Saturated-air specific heat at 1 atm in kJ/kg/K, from EES, stated valid for 250..300 K, no checks: 2146.27073 - 32.8917768 T + 0.189471075 T^2 - 4.86290986e-4 T^3 + 4.69540143e-7 T^4 | HA:2424-2431 |
| `IceProps(name, T, p)` | `s`, `rho`, `h` of ice. **p in kPa**, result in SI. Unknown name gives 1e99. | HA:2433-2443 |
| `UseVirialCorrelations`, `UseIsothermCompressCorrelation`, `UseIdealGasEnthalpyCorrelations` | Process-wide switches, default 0, accept 0 or 1 | HA:363-383 |
| `HAHelp`, `returnHumAirCode` | Vestigial. Leave out. | HA:952-970 |

Names understood by `HAProps_Aux`: `Baa`, `Caaa`, `Bww`, `Cwww`, `Baw`, `Caaw`, `Caww` and the same with prefix `d` for
the temperature derivative; `beta_H`, `kT`, `p_ws`, `vbar_ws`, `f`, `Bm`, `Cm`, `hvirial` (uses R = 8.3145),
`hbaro_w`, `hbaro_a`, `h_Ice`, `s_Ice`, `psub_Ice`, `g_Ice`, `rho_Ice`. All are in SI units; `p_ws` uses the
boundary "liquid if T > 273.16".

The alternative correlations behind the three switches are polynomials in T:

* virials: HA:731-734 (B), HA:748-753 (dB/dT), HA:766-769 (C), HA:785-790 (dC/dT), repeated at HA:880-887;
* liquid compressibility: HA:821-822, also used by default in one special case, see section 6.3;
* ideal-gas enthalpy: HA:1135-1136. With this switch on, entropy is not implemented: the code prints a message and
  continues with both ideal-gas entropies equal to zero. A new implementation should raise an error.

The switches are off by default. They are candidates for omission.

---

## 3. Constants

These constants are **deliberately inconsistent with each other** in the original. Use each one where the table says.

| Symbol | Value | Used for |
|---|---|---|
| R_m | 8.314472 J/mol/K | mixture virial equation, water ideal-gas enthalpy, virial and mixing terms of h and s, Z |
| R_w | 8.314371 J/mol/K | enhancement factor, water ideal-gas entropy |
| R_a | 8.314510 J/mol/K | air ideal-gas enthalpy and entropy, dry-air volume inside the entropy |
| eps | 0.621945 | ratio of molar masses, W to psi_w conversion |
| M_a | 0.028966 kg/mol | molar mass of air in every per-mass conversion |
| M_a,EOS | 0.02896546 kg/mol | molar mass of air in the transport mixing rule only (from `Air.json`) |
| M_w | 0.018015268 kg/mol | molar mass of water (from `Water.json`) |
| T_j,a | 132.6312 K | reducing temperature of air |
| T_c,w | 647.096 K | reducing temperature of water |
| T_t | 273.16 K | ice/liquid switch |

Conversions, with M_ha = M_w psi_w + M_a (1 - psi_w):

* W = eps psi_w / (1 - psi_w), and psi_w = W / (eps + W);
* per kg humid air = molar value / M_ha;
* per kg dry air = molar value (1 + W) / M_ha.

---

## 4. Virial coefficients

### 4.1 Pure components

With alphar(tau, delta) the residual Helmholtz energy of the reference equation of state, tau = T_red/T, and rho_red the
molar reducing density:

* B = (d alphar / d delta) / rho_red
* C = (d2 alphar / d delta2) / rho_red^2
* dB/dT = (d2 alphar / d delta d tau) / rho_red * (-T_red/T^2)
* dC/dT = (d3 alphar / d delta2 d tau) / rho_red^2 * (-T_red/T^2)

All are evaluated at **delta = 1e-12**, not at an analytic zero-density limit (HA:189-198). Every residual term must be
included, also the non-analytic IAPWS-95 terms. The functions are extrapolated for water down to 130 K, far below the
triple point, and no fluid range check applies.

Coefficients: `dev/fluids/Air.json` and `dev/fluids/Water.json`, first entry of `EOS`.

### 4.2 Cross coefficients (HA:654-725)

T in K. Units are m3/mol and m6/mol2.

* B_aw = 1e-6 * sum_{i=1..3} a_i (T/100)^{b_i}
* C_aaw = 1e-12 * sum_{i=1..5} c_i T^{1-i}
* C_aww = -1e-6 * exp( sum_{i=1..4} d_i T^{1-i} )

| i | a_i | b_i | c_i | d_i |
|---|---|---|---|---|
| 1 | 0.665687e2 | -0.237 | 0.482737e3 | -0.1072887e2 |
| 2 | -0.238834e3 | -1.048 | 0.105678e6 | 0.347804e4 |
| 3 | -0.176755e3 | -3.183 | -0.656394e8 | -0.383383e6 |
| 4 | | | 0.294442e11 | 0.334060e8 |
| 5 | | | -0.319317e13 | |

The temperature derivatives are the exact analytic derivatives of these expressions.

### 4.3 Mixture

With y = psi_w and x = 1 - y:

* B_m = x^2 B_aa + 2 x y B_aw + y^2 B_ww
* C_m = x^3 C_aaa + 3 x^2 y C_aaw + 3 x y^2 C_aww + y^3 C_www

The temperature derivatives use the same weights (HA:727-799).

---

## 5. Molar volume (HA:1022-1076)

Solve for v (m3 per mol of humid air):

p = (R_m T / v) (1 + B_m/v + C_m/v^2)

Method: secant iteration on the relative residual r = (p - p_calc)/p.

* First point v0 = R_m T / p, second point v0 + 1e-6 m3/mol (an absolute step).
* Do at least three evaluations. Continue while |r| > 1e-11, up to 99 evaluations.
* Return the last **evaluated** point, not the next secant estimate.
* No error is raised if the loop does not converge.

The intended root is the gas root connected to the ideal gas. For strongly supersaturated inputs at high pressure the
iteration can land on another root of the cubic, see BUG-10.

---

## 6. Saturation of water in the presence of air

### 6.1 Pure-water saturation pressure p_ws(T)

Two different sources are used, with slightly different boundaries.

| Where | T >= 273.16 (or >) | below |
|---|---|---|
| inside the enhancement factor | T **>** 273.16: IAPWS-95 saturation pressure at quality 0 | sublimation pressure |
| wet-bulb balance | T **>** 273.16: IF97 region 4 | sublimation pressure |
| all other uses (RH, dew point, saturated dry bulb) | T **>=** 273.16: IF97 region 4 | sublimation pressure |

The difference matters at exactly 273.16 K: there, f is the ice value and p_ws the IF97 value.

IF97 region 4 limits (`externals/cpm/IF97/IF97.h:2623-2655`): psat is defined for 273.15..647.096 K, Tsat for
611.213 Pa..22.064 MPa. Outside these limits it raises an error, which aborts the calculation in progress.

### 6.2 Sublimation pressure (ICE:36-49)

IAPWS sublimation equation. The library cites the 2011 "Revised Release on the Pressure along the Melting and
Sublimation Curves of Ordinary Water Substance" (`CoolPropBibTeXLibrary.bib:1584`). With theta = T/273.16:

p_sub = 611.657 Pa * exp( (1/theta) * sum a_i theta^{b_i} )

| i | a_i | b_i |
|---|---|---|
| 1 | -0.212144006e2 | 0.333333333e-2 |
| 2 | 0.273203819e2 | 0.120666667e1 |
| 3 | -0.610598130e1 | 0.170333333e1 |

Check value: p_sub(230 K) = 8.94735274 Pa. **[checked]**

### 6.3 Isothermal compressibility of the condensed phase k_T (HA:816-847)

* T <= 273.16: k_T = -g_pp / g_p of ice (section 7).
* T > 273.16: take the density rho(T, p) from IF97 (regions 1 and 2, chosen from p against psat97), then evaluate the
  IAPWS-95 isothermal compressibility at (T, rho).
* Special case for T > 273.16: if |p - psat97(T)| <= 3.3e-5 psat97(T), use the sixth-degree polynomial in T at HA:835-836.
  This avoids the ambiguous phase at saturation.

IF97 accepts p only from 611.213 Pa upwards. Below that, any call with T > 273.16 fails, see BUG-2.

### 6.4 Henry constant beta_H (HA:804-815)

Solubility of air in liquid water, in 1/Pa, for T > 273.16 K. With T_r = T/647.096 and t = 1 - T_r, for each gas g:

beta_g = psat97(T) * exp( A/T_r + B t^0.355 / T_r + C T_r^-0.41 exp(t) )

| gas | A | B | C | mole fraction in air |
|---|---|---|---|---|
| N2 | -9.67578 | 4.72162 | 11.70585 | 0.7812 |
| O2 | -9.44833 | 4.43822 | 11.42005 | 0.2095 |
| Ar | -8.40954 | 4.29587 | 10.52779 | 0.0093 |

beta_a = 1 / sum(x_g / beta_g), and **beta_H = 1 / (1.01325 beta_a)**.

The factor 1.01325 looks out of place for quantities in Pa, but the published RP-1485 values (Table A.6: 0.22600e-9 at
0.01 C and 0.58389e-9 at 300 C) are reproduced only with it. Keep it. See OPEN-1.

### 6.5 Enhancement factor f(T, p) (HA:848-951)

Condensed-phase quantities:

| | T > 273.16 (liquid) | T <= 273.16 (ice) |
|---|---|---|
| p_ws | IAPWS-95 at saturation | p_sub(T) |
| v_c, molar volume | saturated liquid at T (IAPWS-95) | g_p,ice(T, p) * M_w |
| beta_H | section 6.4 | 0 |
| k_T | section 6.3 | ice |

If p_ws > p, set both k_T and beta_H to zero.

Let psi = f p_ws/p, q = 1 - psi, and P = p/(R_w T), P_s = p_ws/(R_w T). Solve ln f = RHS with:

RHS =
  v_c/(R_w T) * [ (1 + k_T p_ws)(p - p_ws) - k_T (p^2 - p_ws^2)/2 ]
  + ln(1 - beta_H q p)
  + q^2 P B_aa - 2 q^2 P B_aw - (P - P_s - q^2 P) B_ww
  + q^3 P^2 C_aaa + (3/2) q^2 (1 - 2q) P^2 C_aaw - 3 q^2 psi P^2 C_aww
  - (1/2) [ (3 - 2 psi) psi^2 P^2 - P_s^2 ] C_www
  - q^2 (3 psi - 2) psi P^2 B_aa B_ww - 2 q^3 (3 psi - 1) P^2 B_aa B_aw
  + 6 q^2 psi^2 P^2 B_ww B_aw - (3/2) q^4 P^2 B_aa^2
  - 2 q^2 psi (3 psi - 2) P^2 B_aw^2
  - (1/2) [ P_s^2 - (4 - 3 psi) psi^3 P^2 ] B_ww^2

This is Eq. 3.25 of the RP-1485 report (the source comments name the equation). It expresses equal fugacity of water in
the condensed phase and in the gas. The gas-phase terms were re-derived here from the virial equation expanded to second
order in pressure, and all of them agree.

Method: secant on ln f - RHS.

* Points 1 and 1.000001.
* Do at least three evaluations. Stop when the last correction to f is at most 1e-8, or after 99 evaluations.
* Return the last evaluated f, but **never less than 1**. A result below 1, or one that is not a number, becomes exactly 1.

f is discontinuous at 273.16 K because dissolved air (beta_H) appears only on the liquid side. At 101325 Pa the saturated
W drops from 0.00379317604 at 273.16 K to 0.00379284016 at 273.1601 K. **[checked]**

Published check values (HA:2497-2502, tolerance 1e-3):

| t / C | p | f published | f computed by the independent model |
|---|---|---|---|
| -60 | 101325 Pa | 1.00708 | 1.00707759 |
| 80 | 101325 Pa | 1.00573 | 1.00572726 |
| -60 | 10 MPa | 2.23918 | 2.23893837 |
| 300 | 10 MPa | 1.04804 | 1.04803390 |

### 6.6 From humidity measure to mole fraction (HA:1546-1608)

* from W: psi_w = W/(eps + W);
* from RH: psi_w = RH f(T, p) p_ws(T)/p;
* from dew point: psi_w = f(Tdp, p) p_ws(Tdp)/p, independent of dry bulb;
* RH as output: RH = psi_w p / (f p_ws).

RH is thus a ratio of mole fractions at the given total pressure. When f p_ws > p, RH = 1 gives psi_w > 1 and the state is
rejected by the range check.

---

## 7. Ice Ih (`src/Ice.cpp`)

A Gibbs-energy equation g(T, p) in J/kg, in the form of the IAPWS release on ice Ih (Feistel and Wagner). The source
file does not name the paper.

With theta = T/273.16, and x = (p - 101325)/611.657:

* g = sum_{k=0..4} g0k x^k - s0 T + 273.16 * Re[ r1 G(t1) + r2(x) G(t2) ]
* r2(x) = r20 + r21 x + r22 x^2
* G(t) = (t - theta) ln(t - theta) + (t + theta) ln(t + theta) - 2 t ln t - theta^2/t (complex, principal branch)

Coefficients: ICE:6-11 (complex) and ICE:16-26 (real). s0 = -0.332733756492168e4 J/kg/K.

Derived quantities:

| Quantity | Expression |
|---|---|
| specific volume v = 1/rho | g_p = ( sum k g0k x^(k-1) + 273.16 Re[(r21 + 2 r22 x) G(t2)] ) / 611.657 |
| g_pp | ( sum k(k-1) g0k x^(k-2) + 273.16 Re[2 r22 G(t2)] ) / 611.657^2 |
| g_T | -s0 + Re[ r1 L(t1) + r2 L(t2) ], with L(t) = -ln(t - theta) + ln(t + theta) - 2 theta/t |
| entropy | s = -g_T |
| enthalpy | h = g - T g_T |
| compressibility | k_T = -g_pp/g_p |

No range checks. The reference state is that of IAPWS-95 (liquid at the triple point has u = 0 and s = 0), so h of ice is
about -333.4 kJ/kg at the triple point and is directly comparable with IAPWS-95 liquid enthalpy.

Values computed from the coefficients in the file, for unit tests:

| | 273.16 K, 611.657 Pa | 100 K, 100 MPa |
|---|---|---|
| g, J/kg | 0.61167052 | -222296.513201 |
| v, m3/kg | 1.0908581273664e-3 | 1.0619338925965e-3 |
| h, J/kg | -333444.254079 | -483491.635790 |
| s, J/kg/K | -1220.6943393969 | -2611.9512258879 |
| k_T, 1/Pa | 1.17793449e-10 | |

---

## 8. Enthalpy, entropy and derived properties

### 8.1 Ideal-gas reference values

Let alpha0(tau, delta) be the full ideal-gas Helmholtz function stored in the fluid file, and
D(T) = tau * d alpha0/d tau (independent of delta). Reference temperature T_r = 473.15 K for all four functions.

The original evaluates alpha0 with whatever reference state is set in the fluid file and subtracts its value at T_r, so
the result does not depend on that reference state (HA:267-329, 1077-1112).

**Water enthalpy**, J/mol:

h_w0(T) = -0.01102303806 + 51885.582451893446 + R_m T [1 + D_w(T)] - R_m T_r [1 + D_w(T_r)]

**Air enthalpy**, J/mol, tau = 132.6312/T:

h_a0(T) = -7914.149298 + 13782.240592933371 + R_a T [1 + D_a(T)] - R_a T_r [1 + D_a(T_r)]

**Water entropy**, J/mol/K, evaluated at the ideal-gas density p/(R_w T) for the **total** pressure p:

s_w0(T, p) = 141.18297895840303 + S_w(T, p) - S_w(T_r, 101325)
S_w(T, p) = R_w [ D_w(T) - alpha0_w(tau, delta = p/(R_w T rho_c,w)) ]

The source notes that RP-1485 has a misprint here, and that total pressure rather than the reference pressure must be used
(HA:1086-1087).

**Air entropy**, J/mol/K, as a function of a dry-air molar volume v_a:

s_a0(T, v_a) = -196.1375815 + 212.22365283759311 + S_a(T, v_a) - S_a(T_r, 0.038837605637863169)
S_a(T, v) = R_a [ D_a(T) - alpha0_a(tau, delta = 1/(v rho_red,a)) ]

(The original splits the logarithm of density around the volume at 273.15 K and 101325 Pa. The split cancels.)

### 8.2 Mixture (HA:1121-1261)

With v from section 5:

h = (1-psi) h_a0(T) + psi h_w0(T) + R_m T [ (B_m - T B_m')/v + (C_m - (T/2) C_m')/v^2 ]

u = h - p v

s = 0.02366427495 + (1-psi) s_a0(T, v_a) + psi s_w0(T, p)
  - R_m [ (B_m + T B_m')/v + (C_m + T C_m')/(2 v^2) + (1-psi) ln(1-psi) + psi ln psi ]

The two mixing terms are omitted when psi = 0. An additive enthalpy constant is present in the source with value 0.

v_a is the volume of **dry air** at the same T and p: solve p = (R_a T/v_a)(1 + B_aa/v_a + C_aaa/v_a^2).
The original uses a secant with points R_a T/p and R_a T/p + 1e-3 m3/mol, at least three evaluations, until the absolute
pressure residual is at most 1e-8 Pa, at most 99 evaluations. The 1e-3 step is poor at high pressure (BUG-3). The
1e-6 step of section 5 finds the same root where the original converges.

Using v_a and p/(R_w T) rather than the mixture volume v makes moist-air entropy thermodynamically inconsistent
(BUG-1), but it reproduces the published RP-1485 tables.

### 8.3 Reference zero

The constants give h and s close to 0 for dry air at 0 C and 101325 Pa. The water contribution is zero for liquid
water at the triple point.

### 8.4 Derivative properties (HA:2079-2131)

These are finite differences, not analytic. To match beyond about 1e-9 the same steps are needed. Exact derivatives are
better and are a legitimate choice, with a test tolerance to suit.

| Quantity | Definition in the original |
|---|---|
| cp per kg ha | [h(T+0.001) - h(T-0.001)] / 0.002 / M_ha at constant p and psi, with v re-solved at each T |
| cv per kg ha | same step at constant v: u(T +/- 0.001, v) with p from the virial equation |
| per kg da | multiply by (1 + W) |
| (dp/dv)_T | [p(v + 1e-8) - p(v - 1e-8)] / 2e-8, in m3/mol |
| isentropic exponent | -(cp/cv) (dp/dv)_T v/p |
| speed of sound | sqrt( (cp/cv) * (-(dp/dv)_T v^2) / M_ha ) |
| Z | p v / (R_m T) |

### 8.5 Dew point (HA:1263-1331)

Solve f(Tdp, p) p_ws(Tdp) = psi_w p for Tdp.

* If psi_w is within 1e-16 of **1**, return -1 (then rejected by the range check). The source comment says this guards
  against dry air, but it tests for pure water. See BUG-4.
* First guess: Tsat97(p) - 1 if psi_w p > 611.6547241637944 Pa, otherwise 268 K. Second point: +0.1 K.
* Secant on the residual in Pa. At least three evaluations, stop at |residual| <= 1e-5 Pa **absolute**, at most 99.
* Return the last evaluated temperature.

The absolute tolerance makes the result inaccurate for very dry air. At 300 K and 101325 Pa:

| W | reference result, K | exact root, K |
|---|---|---|
| 1e-6 | 199.957916 | 199.957891 |
| 1e-8 | 173.8325 | 173.8179 |
| 1e-9 | 163.371 | 163.125 |
| 0 | 149.395 | none |

### 8.6 Wet bulb (HA:1333-1481)

Adiabatic saturation balance. Find Twb such that:

h_da(T, p, psi_w) = h_da(Twb, p, psi_s) + (W - W_s) h_c(Twb, p)

* p_s = f(Twb, p) p_ws(Twb), W_s = eps p_s/(p - p_s), psi_s = W_s/(eps + W_s).
* h_da is enthalpy per kg dry air.
* h_c is the condensed-water enthalpy per kg. For Twb > 273.16 it is IAPWS-95 at Twb and the IF97 density at (Twb, p). For
  Twb <= 273.16 it is ice.

The residual used by the solver is left side minus right side, in J/kg da.

Solver, in order:

1. Ts = Tsat97(p). This raises an error for p < 611.213 Pa. Tmax = min(T, Ts).
2. Brent between a = min(Tmax + 1, Ts - 0.1) and b = 100 K, machine epsilon 2.220446049250313e-16, tolerance 1e-12, at
   most 50 steps.
3. Reject the result if it is above Tmax + 1. Also reject it if T >= Ts and it lies within 0.01 K of the upper bracket.
4. On any failure use the fallback. Compute h_dry = enthalpy of **dry** air at (T, p). Find Tmin where saturated air has
   that enthalpy: Brent on [210, Ts - 1], tolerances 1e-12, 50 steps. Then Brent for the balance on
   [Tmin - 30, Tmax - 1], same tolerances.
5. If that fails too, the result is infinity, which the main function reports as an error.

The residual jumps at 273.16 K because h_c changes by the latent heat of fusion. Consequently Twb(T) skips a band of
values around 273.16 K (up to about 1.2 K wide near 20-30 kPa for dry air, per HA:1955-1958).

For saturated air Twb equals T to about 1e-12 K, except just around 273.16 K (T = 273.16 gives 273.16053). **[checked]**

The fallback bracket ends at Tmax - 1, so it can never find the root of a nearly saturated state, see BUG-6.

---

## 9. Transport properties (HA:971-1015)

Based on P. T. Tsilingiris, "Thermophysical and transport properties of humid air at temperature range between 0 and
100 C", Energy Conversion and Management 49, 1098-1010 (as cited in the source), with IAPWS and Lemmon pure-fluid values.

* Air: viscosity mu_a and conductivity k_a from the full air models (Lemmon and Jacobsen 2004) at (T, p).
* Water: mu_w and k_w from the full water models (Huber et al. 2009 and 2012) for **saturated vapour at the total pressure
  p**, i.e. at Tsat(p) and not at T. See BUG-7.

Interaction factors, with M_a,EOS = 0.02896546 and M_w:

* Phi_av = (sqrt2/4) (1 + M_a/M_w)^(-1/2) [1 + (mu_a/mu_w)^(1/2) (M_w/M_a)^(1/4)]^2
* Phi_va = (sqrt2/4) (1 + M_w/M_a)^(-1/2) [1 + (mu_w/mu_a)^(1/2) (M_a/M_w)^(1/4)]^2

Result, with z = mu for viscosity and z = k for conductivity. The Phi factors use viscosities in both cases:

z = (1-psi) z_a / [(1-psi) + psi Phi_av] + psi z_w / [psi + (1-psi) Phi_va]

The water state is always evaluated, also for psi = 0. It works down to pressures below the triple point.

---

## 10. Finding (T, psi_w) from the inputs (HA:1760-2013)

### 10.1 Solvers used

Brent and Secant are the shared 1-D solvers (`src/Solvers.cpp:288` and `:522`). Details that matter here:

* **Secant(x0, dx, tol, maxiter)**: evaluates x0, then x0 + dx, then iterates. Stops when |residual| <= tol and returns the
  **next extrapolated** point. Also stops, returning the current point, when two successive x differ by less than 1e-14 or
  (from the third evaluation) two successive residuals differ by less than 1e-14. Raises an error if a residual is not
  finite or when maxiter is exceeded. The steps are unbounded.
* **Brent(a, b, macheps, t, maxiter)**: Brent's 1973 zero finder. Returns b at once if |f(b)| < t, then a if |f(a)| < t.
  Raises an error if f(a) f(b) > 0. Interval tolerance is 2 macheps |b| + t. Extra exits: |f(b)| < macheps, or
  |f(b)| < 2 macheps |b|. Raises an error after maxiter steps.

### 10.2 Dry bulb T is given

* Other input W, RH or Tdp: psi_w directly (section 6.6).
* Any other input (H, S, V, Twb, psi_w, P_w, M, ...): iterate on W so that the computed property equals the target.
  1. Secant on W with x0 = 1e-4, dx = 1e-5, tol = 1e-14 (absolute, in the unit of the property), 100 iterations. In
     practice it ends through the 1e-14 step criteria.
  2. If that raises an error, use the bracketed solve of section 10.4 on W between 0 and the saturation value at (T, p).
  3. psi_w = W/(eps + W).

The secant result is not checked for physical meaning. Values with W < 0 are caught later by the psi_w range check, for
example (Hha = 300, T = 300) fails with psi_w = -0.0171. psi_w and P_w also take this route, although both have a closed
form. Use the closed form: it gives the same answer.

When the fallback is used the accuracy in W is only about 1e-7 absolute. For very dry air with entropy as input an error of
8e-9 in W = 1.234e-6 was observed. **[checked]**

### 10.3 Dry bulb T is not given

The **main input** is the first of W, Tdp, RH (in that order) present among the inputs. The other is the **target**.

* None of the three present: error. For example (H, S), (Twb, V) and (psi_w, H) are not supported. A psi_w or P_w input
  can be used as the target, with RH as main input.
* W together with Tdp: error, since both fix the water content.
* W + RH and Tdp + RH are allowed.

Search bracket for T. The default is [130, 623.15] K. With `DONT_CHECK_PROPERTY_LIMITS` on it is [200, 450] K, because the
bounds routine then returns without overwriting the initial values (HA:1869-1871).

| Main input | T_min | T_max |
|---|---|---|
| RH < 1e-10 | default | 640 K. A dew-point target is an error. |
| RH >= 1e-10 | default | Tsat(p) of IAPWS-95 minus 1 K, possibly widened (below) |
| W < 1e-10 | 135 K | 1000 K |
| W >= 1e-10 | saturation temperature at that W | default |
| Tdp | dew point recomputed from psi_w(Tdp) | default |

Saturation temperature for given W (HA:546-588, 1920-1933): find T where f p_ws/p = psi_w. Guess: Tsat97(psi_w p) if
psi_w p > 611.6548008968684 Pa (triple-point pressure of the water equation of state), else 230 K. Secant on the relative
error with step 0.1 K, tolerance 1e-7, 100 iterations. On error: Brent on [100, 640] K, macheps 1e-15, tolerance 1e-10,
100 steps.

Widening for (RH, Twb) with 1e-10 <= RH < 1e-3 (HA:1892-1910). Let p_s = p_ws(Twb) without f. If p_s < p:

* W_s = eps p_s/(p - p_s), and T_est = Twb + W_s [2.501e6 - 2400 (Twb - 273.15)] / 1006;
* T_est > 500 K: error "beyond the validity range";
* otherwise T_max = max(T_max, T_est + 20).

Then:

1. Bracketed solve on T, section 10.4, where psi_w follows from the main input at each T.
2. If it fails and the target is a wet bulb within 2 K of 273.16 K: raise the "unreachable band at the water triple point"
   error. For any other failure T and psi_w become infinite, and the range check on T then fails.
3. Recompute psi_w from T and the main input.
4. If the target is a wet bulb (any value), recompute Twb at the solution. If it differs from the target by more than
   0.01 K, raise the same triple-point error.

### 10.4 Bracketed solve with rescue (HA:384-545)

The same procedure is used for T and for W. The residual is computed property minus target.

1. Evaluate the residual at both ends. An error raised during evaluation aborts the solve.
2. Both non-finite: error. One non-finite: move that end towards the other by 5 % of the remaining distance until the value
   is finite.
3. Residuals of equal sign: Secant from the end with the smaller absolute residual, x0 = that end, dx = +1 % of T_min (or
   W_min), or -1 % of T_max (or W_max), tolerance 1e-7, 50 iterations.
4. Otherwise Brent, 50 steps, with macheps = 1e-15 and t = 1e-10 for T, or macheps = t = 1e-7 for W.
5. Acceptance test: evaluate the residual at the result. Fail unless |residual| <= 1e-4 |target| + 1e-6. This rejects
   impossible targets, e.g. H = 28028 J/kg at W = 0.1155 and 101325 Pa.

Step 3 is used in normal operation. For RH >= 1e-10 the bracket ends 1 K below Tsat(p), but valid states exist above. At
101325 Pa with RH = 0.05, T is recovered from H at 372, 373, 380 and 400 K. **[checked]**

If W_min = 0 has the smaller residual, dx = 0 and the secant returns infinity, so the solve fails.

---

## 11. State kept between calls

The original keeps the following per thread:

* the water, air and IF97 working states;
* the virials and ideal-gas functions of the last temperature, matched by exact equality of T;
* the four ideal-gas reference offsets of section 8.1, computed once.

These are performance measures (the change log reports a 26x speed-up). They have no effect on results except for the
reference-state effect in BUG-8. In a new design the pure-component functions of T can be plain functions with a small
cache. Within a wet-bulb or enhancement-factor solve, most of the time goes to the pure-component virials and to the
IAPWS-95 saturation solve.

---

## 12. Reference values from the original

All from the reference DLL with default configuration.

| Property | T=298.15, P=101325, R=0.5 | T=263.15, P=101325, R=0.7 | T=393.15, P=1e6, W=0.05 |
|---|---|---|---|
| W | | 0.0011234702151090834 | 0.05 |
| psi_w | 0.015708496499169233 | | |
| D | 287.0168866488805 | 259.1925486066228 | 363.9614838804885 |
| B | 291.033486810309 | 262.1703359300871 | 369.2291569721349 |
| V | 0.8577882434265997 | 0.7462642033813175 | 0.12197212445802409 |
| H | 50423.45039075701 | -7268.088994876065 | 255662.8668253542 |
| S | 180.75676473200792 | -26.150674164807274 | 109.52103034163363 |
| U | -36491.943374443195 | | |
| C | 1025.0009706662242 | 1007.6547619874182 | 1121.489272588255 |
| CV | 731.9237914889395 | 718.2380650697836 | 801.8080341285895 |
| M | 1.8359000521842316e-05 | 1.670690554351636e-05 | 2.2328899513037132e-05 |
| K | 0.026230573001914247 | 0.023593404142254117 | 0.033378384317825464 |
| Z | 0.9996304527806407 | | |
| speed_of_sound | 347.09883072741206 | 325.40272856314596 | 403.1856335833125 |
| isentropic_exponent | 1.3999065326990499 | | |

Inverse solves at 101325 Pa:

| Request | T / K |
|---|---|
| H = 60000, W = 0.012 | 302.32515677894133 |
| B = 290, R = 0.4 | 298.9916798557765 |
| V = 0.87, D = 285 | 302.9765097402792 |
| S = 250, R = 0.6 | 302.9602060329472 |
| W = 0.01, R = 0.5 | 298.2730706281331 |
| D = 287, R = 0.5 | 298.1315978545224 |
| B = 290, W = 0 | 319.4816988676366 |
| B = 303.15, R = 1e-4 | 368.8565706538985 |

Expected failures: (B = 273.15, R = 0.01, P = 89000), (H = 28028, W = 0.11552736, P = 101325),
(B = 333.15, R = 1e-4, P = 101325).

Published RP-1485 values for further tests: virials HA:2452-2496, enhancement factor HA:2497-2502, compressibility
HA:2503-2509, Henry constant HA:2510-2513, moist-air tables A.11, A.12 and A.15 HA:2526-2546. More property tests:
`src/Tests/CoolProp-Tests.cpp:1808-2400` and `:9572-9800`. Table printing script:
`Web/fluid_properties/Validation/HAValidation.py`.

The source excludes one published value (HA:2536): dry air at 200 C and 1 MPa, table s = -101.1 J/kg/K, computed -103.330.
The computed dry-air entropies satisfy dh = T ds + v dp to 5e-6, so the table value looks like the odd one out.

---

## 13. Numerical details needed for identical results

1. The three gas constants, the two air molar masses and eps = 0.621945 as listed in section 3.
2. IAPWS-95 for p_ws and v_c inside f, but IF97 for the p_ws that multiplies f.
3. `>` against `>=` at 273.16 K (section 6.1).
4. Water virials extrapolated below 273.16 K, including the non-analytic terms.
5. f clamped to at least 1.
6. The factor 1.01325 in the Henry constant.
7. Condensed-water enthalpy at the IF97 density, not at the IAPWS-95 density for the same p.
8. Entropy with the dry-air volume and the ideal-gas water density (section 8.2).
9. Transport of water vapour at Tsat(p).
10. Absolute 1e-5 Pa tolerance of the dew point, visible for very dry air.
11. Finite-difference steps for cp, cv, speed of sound and isentropic exponent. The original carries noise of roughly
    1e-9 relative or less there.
12. RH range check on the output with no tolerance (BUG-9).

Suggested comparison tolerances: 1e-10 relative for direct properties, 1e-8 for derivative properties, 1e-6 K for
temperatures found by iteration (looser for W < 1e-7 with dew point).

---

## 14. Suspected bugs, with evidence

"Proven" means that a check was run and is reproducible. Whether to deviate from the original is a decision for the
library owner.

### BUG-1 Moist-air entropy violates dh = T ds + v dp (HA:1187-1247). Proven inconsistency in the published model

At constant T and composition, dh/dp - T ds/dp must equal v. Central differences on DLL outputs, relative error against v:

| T, W | 101325 Pa | 1 MPa | 5 MPa | 10 MPa |
|---|---|---|---|---|
| 473.15 K, 0 | 5e-6 | 5e-6 | 5e-6 | 5e-6 |
| 473.15 K, 0.1 | -1.5e-4 | -1.5e-3 | -8.6e-3 | -1.9e-2 |
| 573.15 K, 0.5 | -5.2e-4 | -5.3e-3 | -3.1e-2 | -7.2e-2 |

T ds/dT = cp fails by similar amounts. Cause: the ideal-gas parts are taken at v_a and p/(R_w T) instead of at the mixture
molar volume v. Putting v in both places brings the error to 3e-6 in the same test. The change in s would be -0.013
J/kg da/K at (300 K, W 0.01, 1 atm), -6.0 at (473.15 K, 0.5, 1 MPa) and -31 at (573.15 K, 0.5, 10 MPa).

However, the original matches the published RP-1485 tables (3630.26 against 3630.2 at 473.15 K, W = 0.5, 1 MPa). The error
is in the published formulation and not in the program. **Recommendation: keep the original behaviour and document it.**

### BUG-2 Valid states below 611.213 Pa fail (HA:838, HA:1425). Proven

The documented range starts at 10 Pa. For T > 273.16 K and p < 611.213 Pa, the enhancement factor first computes the liquid
compressibility with IF97, which rejects the pressure, and then would discard it because p_ws > p.
Example: W at (T = 300, R = 0.01, P = 300) fails with "Pressure out of range".
Fix: do not evaluate k_T when p_ws > p. Wet bulb also fails below 611.213 Pa, through Tsat97(p). There, Tsat should come
from the sublimation curve.

### BUG-3 Entropy fails for cold air at high pressure (HA:1213-1216). Proven

S at (T = 230, W = 0, P = 1e7), (230, 9e6), (200, 7e6) and (240, 1e7) returns an error although all inputs are in range.
V and H work there. Cause: the second secant point for v_a is offset by 1e-3 m3/mol, which is 5 times v itself, and the
iteration diverges to not-a-number. With an offset of 1e-6 the same equation converges in 8 steps
(v_a = 1.754238606e-4 m3/mol at 230 K and 10 MPa).

### BUG-4 Dry air returns a meaningless dew point (HA:1268-1271). Proven

D at (T = 300, W = 0, P = 101325) returns 149.395 K. No dew point exists for psi_w = 0. The value is merely the first
iterate with p_sub below the 1e-5 Pa tolerance, and it changes with p (148.87 K at 1 MPa, 137.54 K at 10 MPa).
The guard tests 1 - psi_w instead of psi_w. The comment above it states the intention.

### BUG-5 `HAProps` scales the isentropic exponent by 1000 (HA:1626, HA:1660). Proven

At 300 K, 101.325 kPa, RH 0.5: `HAProps` returns 0.0013997 while `HAPropsSI` returns 1.3997. The quantity is dimensionless.
In the same function speed of sound comes out in km/s, which is at best surprising. The function is deprecated, and leaving
it out is reasonable.

### BUG-6 Wet bulb fails for valid states at high pressure (HA:1450, HA:1475). Proven

Failing examples, all in range, with the root found by bisection of the section 8.6 residual:

| T | p | RH | DLL | root of the same equation |
|---|---|---|---|---|
| 300 | 10 MPa | 0 | error | 299.422117 |
| 300 | 10 MPa | 0.5 | error | 299.711385 |
| 260 | 2 MPa | 0 | error | 259.825341 |
| 400 | 2 MPa | 1 | error | 400.000000 |
| 340 | 10 MPa | 1 | error | 340.000000 |

Cause: the residual at the fixed lower bracket of 100 K is not a number at these pressures, so the first Brent fails. The
fallback stops at Tmax - 1 and so cannot reach roots within 1 K of the dry bulb. Fix: raise the lower bracket until the
residual is finite.

### BUG-7 Water-vapour transport properties ignore temperature (HA:985-987, HA:1008-1011). Proven to miss the pure-steam limit

As psi_w approaches 1 the result should approach steam at (T, p). At 1e5 Pa and W = 10 (psi_w = 0.9414):

| T | M from DLL | steam viscosity at (T, p), same library | value used for water |
|---|---|---|---|
| 400 K | 1.281e-5 | 1.328e-5 | 1.222e-5 |
| 473.15 K | 1.292e-5 | 1.620e-5 | 1.222e-5 |
| 600 K | 1.307e-5 | 2.142e-5 | 1.222e-5 |

The mixture result at 600 K lies below **both** pure components (dry air 3.077e-5, steam 2.142e-5). Conductivity behaves in
the same way (0.0255 against 0.0464 W/m/K for steam). The effect is small at ordinary moisture contents. The choice may be
deliberate, since a pure gas state at (T, p) does not exist when p > p_ws(T).
**Recommendation: keep by default, document.**

### BUG-8 Wet bulb depends on the user's water reference state (HA:1369). Proven

`Water` enthalpy in the balance comes directly from the fluid, including any user-set reference state, while ice and moist
air are fixed. Setting the water reference state to `NBP` before the first humid-air call changes B at
(T = 300, P = 101325, R = 0.5) from 292.5550341878306 to 292.1914313806441 K. Setting it after the first call has no effect,
because the thread already holds its copy, so the answer also depends on call order. Always use the IAPWS-95 default
reference state.

### BUG-9 Saturated states are rejected by round-off when RH is the output (HA:2242). Proven

For T = 250..349.5 K in steps of 0.5 K at 101325 Pa, W was computed at R = 1 and then R from (T, W): 43 of 200 cases fail with
"value (1) is outside the range of validity: (0) to (1)". Starting from Tdp = T, 14 of 200 fail. The original's own test
allows an overshoot of 1e-9 (`src/Tests/CoolProp-Tests.cpp:2096`). Fix: accept RH up to about 1 + 1e-9 and return 1.

### BUG-10 Wrong volume root for supersaturated input (HA:1022-1070). Behaviour proven, classification uncertain

(T = 473.15, W = 1, P = 1e7) returns V = 9.77e-4 m3/kg da and H = -2.12e8 J/kg da without an error. The state has RH = 3.3, so
it does not exist as homogeneous gas. No such root was seen for RH <= 1 on a scan of 280..623 K and 0.1..10 MPa. The missing
piece is a saturation check, not a better solver.

### BUG-11 `HAProps_Aux("kT")` passes a density as a pressure (HA:2345). Proven by inspection and numbers

Above 273.16 K it updates water with a pressure-temperature pair but supplies the IF97 density (971.80 kg/m3 at 80 C and
101325 Pa) as pressure. The compressibility at 971.80 Pa is 1.029e-3 1/Pa. The correct value at that density is 4.6146e-10,
and RP-1485 Table A.5 lists 0.46009e-9. The function inside the property path (section 6.3) is correct. The auxiliary function is
not exported from the DLL, so the erroneous number was reproduced through `PropsSI` rather than by calling it.

### OPEN-1 Factor 1.01325 in the Henry constant (HA:814). Not proven

Beta values are in Pa, so 1/beta_a is already in 1/Pa. The factor looks like a leftover atm/bar conversion, possibly in the
publication. A check needs the source release for Henry constants or an independent solubility value for air. The effect on
f is of the order of 3e-7 at atmospheric pressure. Keep the original.

### OPEN-2 Ice coefficient g00 (ICE:21). Not proven

With the coefficients in the file, g at the triple point is 0.61167 J/kg. The current IAPWS release may use a slightly
different g00. The difference would be about 1e-4 J/kg, which is irrelevant here. Compare with the IAPWS R10-06 check table if exact
agreement with the release is wanted.

---

## 15. Dependencies on other parts of the library

* IAPWS-95 water: ideal and residual Helmholtz derivatives, saturation at given T and at given p, state from (rho, T),
  isothermal compressibility, enthalpy, viscosity, conductivity.
* Lemmon 2000 air: Helmholtz derivatives, state from (p, T), viscosity, conductivity.
* IF97: regions 1 and 2 (3 above 623.15 K is not reached), region 4 in both directions.
* 1-D solvers Brent and Secant.
* The `DONT_CHECK_PROPERTY_LIMITS` configuration switch, and the error-string mechanism if the C-style interface is kept.
