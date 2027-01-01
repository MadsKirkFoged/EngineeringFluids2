# 10 - Density, flashes, outputs and text forms of mixtures

Behaviour of CoolProp 8.1.0, written for a fresh implementation. This document fills the gaps that section 17 of document
08 names: how the density of a mixture is found, flashes with other inputs than p,T and quality, what the cubic backends do
differently, which outputs a mixture offers, and how mixtures are written as text.

Path abbreviations are those of document 08 (`Mix.cpp`, `Flash.cpp`, `Vle.cpp`, `Par.cpp`), and in addition:

| Short | Path |
|---|---|
| `Cheb.h`, `Cheb.cpp` | `src/Backends/Helmholtz/ChebDensitySolver.h`, `.cpp` |
| `CB` | `src/Backends/Cubics/CubicBackend.cpp` |
| `Abs.cpp` | `src/AbstractState.cpp` |
| `Cool.cpp` | `src/CoolProp.cpp` |

Units are SI and molar. `eps` is 2.220446049250313e-16. "Checked" means seen with the original DLL, with default settings.
Unless something else is said, the example is methane/ethane with x = 0.5/0.5. TOMS 748 "with 40 bits" stops when the two ends of the
bracket agree to 40 binary digits. Values of a component have an index, as in document 08.

---

## 1. Density from temperature and pressure

Three solvers exist. Which one runs depends on what is known:

| Situation | Solver |
|---|---|
| No phase known, HEOS or GERG | 1.1, and 1.2 if it gives no answer |
| No phase known, cubic | The closed formula, section 4.2 |
| A phase is imposed, or a phase of a split is refined | 1.3 |

### 1.1 All roots (`Cheb.h`, `Cheb.cpp`, `Mix.cpp:3134-3236`)

The default since the setting `CHEBYSHEV_DENSITY_SOLVER` is on. With `t = p/(rho_r R T)` the equation to solve is

    G(delta) = delta (1 + delta a_d(tau, delta)) - t = 0

The original approximates G by Chebyshev series on pieces of 0 <= delta <= 4 and finds every root. The series are only a way to
be fast: each root is polished by Newton on the true equation until a step is below 2 eps relative. The answer is therefore a
root of the equation of state to rounding, and a new implementation may isolate the roots in another way.

**Choice of the root** (`Cheb.cpp:1089-1201`), in this order:

1. Only roots with dG/d(delta) > 0 count (mechanically stable).
2. The *vapour branch* ends at the first local maximum of G, the *liquid branch* starts at the last local minimum. The vapour candidate
   is the largest root on the vapour branch, the liquid candidate the smallest on the liquid branch.
3. With both: the one with the lower `ln delta + alphar + t/delta` (the Gibbs energy without terms that are equal for both). On a tie the vapour.
4. **Roots between the two branches are ignored**, even if their Gibbs energy is lower. Multi-fluid equations have artificial wells of alphar there. This
   rule matters: a search for the lowest Gibbs energy over all roots finds states that do not exist.

One root alone is taken. The solver gives no answer for: p <= 0; T below max(60 K, 0.3 T_r,max); delta above 4 at the given pressure; terms that do not split into a function of tau times a
function of delta (association, Gao-B); a root it cannot certify. The next solver then runs.

### 1.2 Global search by stationary points (`Mix.cpp:2829-3300`)

`rho_max = 0.9/b` with `b = sum x_i 0.08664034999649577 R T_c,i/p_c,i` and R = 8.3144598.

1. **Light stationary point** of p(rho): Halley on dp/drho = 0 from 1e-6 mol/m3 (1e-8, 100). Rejected if d2p/drho2 > 0. Otherwise double rho
   from 1e-6, at most 101 times, until the curvature is positive, and try again from there.
2. **Heavy stationary point**: Halley from rho_max with damping 0.7, 0.5, 0.3, 0.1. Rejected if the curvature is negative. Otherwise divide rho by 1.1 from
   rho_max, at most 101 times, until the curvature is negative or p < 0.
3. Neither found and dp/drho has the same sign at 1e-10 and rho_max: the isotherm is monotonic. Brent on (p(rho) - p)/p in [1e-10, rho_max] (eps, 1e-8, 100).
4. Both found: liquid candidate if p > p(heavy), by Brent in [heavy, rho_max]; rho_max grows by 5 % up to 11 times until p(rho_max) >= p. Vapour candidate if
   p < p(light), by Brent in [1e-10, light]. Two candidates that agree within 1e-10 count as one; otherwise the lower Gibbs energy, vapour on a tie.
5. No candidate: `No density solutions for T=..., p=...`. Exactly one stationary point is an error too.

### 1.3 One given phase (`Mix.cpp:3312-3560`)

The phase is the imposed one, or liquid and gas for the phases of a split. Without a starting density:

* **SRK guess** (`Mix.cpp:3561`): SRK mixture with the *reducing* temperature and pressure of the components, k_ij = 0, `m = 0.480 + 1.574 w - 0.176 w^2`, Omega_a = 0.42748023335403414,
  Omega_b = 0.08664034999649577, and R of the mixture. Liquid takes the largest density, gas the smallest; one positive root is taken as it is. (The two constants
  are not the exact ones of document 09, section 2.2. The source keeps them on purpose, because near a stability limit the guess decides which root is found.)
* Gas with an unusable guess: ideal gas, p/(RT).

Then:

| Phase | Method |
|---|---|
| Liquid | Householder of fourth order from `3 rho_r` (1e-8, 100). The guess is not used. |
| Others | Householder from the guess (1e-8, 20) |

The result is checked. Liquid with dp/drho < 0 or d2p/drho2 < 0: again from 3 rho_r with 100 steps. Gas with dp/drho < 0 or d2p/drho2 > 0: again from 1e-6 mol/m3 with 100
steps. If it fails for a supercritical phase or supercritical gas: Brent in [1e-10, 3 rho_r]. Else `solver_rho_Tp was unable to find a solution`.

An imposed phase that has no root is an error. Checked: gas at 200 K, 5 MPa (above the end of the vapour branch) fails, liquid gives 18496.3272 mol/m3. At 1 MPa both exist: liquid 18047.6835, gas 723.3761 mol/m3.

### 1.4 Name of the phase (`Mix.cpp:216`)

A single phase of a mixture is `liquid` if rho > rho_r, else `gas`. It is never called supercritical unless such a phase was imposed. For cubic backends rho_r is 1 mol/m3, so the rule calls
almost everything liquid (defect 5 in section 7).

---

## 2. Flashes with other inputs

A "full p,T flash" is that of section 9 of document 08, with the test of stability and the phase split.

### 2.1 Overview

Checked for HEOS, GERG2008, SRK and PR:

| Inputs | Mixture | Remarks |
|---|---|---|
| p,T; Q,T; p,Q | yes | Document 08, sections 9 and 10 |
| D,T; S,T; H,T; U,T | yes | 2.2. GERG only for a single phase, see section 3. With `H` or `U` per mass refused for every fluid (05-B5) |
| D,p | **no** | `DP_flash not ready for mixtures` |
| H,p; S,p; U,p | yes | 2.3 |
| D,H; D,S; D,U | yes | 2.4. GERG only for a single phase |
| H,S | yes | 2.5, slow: 2 to 15 s |
| D,Q; H,Q; S,Q | **no** | `DQ_flash not ready for mixtures`, and so on |
| Qmass with T or p | HEOS and GERG yes, cubics **no** | 2.6 |
| S,U | no | For no fluid |

All searches use sums over the components, weighted with mole fractions: `Tmin`, `Tmax`, `pmax`, `p_triple`. For cubics see document 09, section 2.6.

### 2.2 Temperature with density, enthalpy, entropy or internal energy (`Flash.cpp:4371-4650`)

**First attempt: one uniform phase.**

* D: p = p(T, rho). If p > 0 and the mixture is stable *at (T, p)*, the result is one phase with the given density. (Wrong; defect 1 in section 7.)
* H, S, U: search the density with TOMS 748 (40 bits, 100) once in [1e-10, rho_r] and once in [rho_r, rho_max], rho_max as in 1.2. Keep a root if p > 0 and
  dp/drho > 0. If there is none in the upper range, go down from rho_max in steps of 5 % to the first p > 0 and search above it. Of two roots take the lower Gibbs energy, the liquid on a
  tie. Accept it if the mixture is stable at (T, p).

**Second attempt: search the pressure.** Full p,T flashes at pressures from max(p_triple, 100 Pa) to pmax, two per decade. The first change of sign is refined with TOMS 748 (40 bits, 100), and the
p,T flash at the middle of the last bracket is the result. No change of sign: `DHSU_T_flash P-sweep for mixture: no bracket found scanning P in [...]`.

For H, S and U the result must fulfil |difference| <= 1e-6 (|value| + 1). For D nothing is checked.

**Several solutions.** Entropy at constant temperature falls with pressure as long as the fluid expands when heated, so S,T has one solution. Enthalpy does not behave like this: it has a minimum in the compressed liquid. Checked: h = 4466.469 J/mol at 200 K belongs to the boiling mixture with Q = 0.2 at
2.1678 MPa and to the liquid at 52.29 MPa. The original returns the liquid, because the first attempt finds it. Both are correct states.

### 2.3 Pressure with enthalpy, entropy or internal energy (`Flash.cpp:3816-3982`)

1. Bubble and dew temperature at p. If the wanted value is within 1e-6 (|value| + 1) of that of the saturated liquid or vapour, that state is the result. Below the liquid: T
   lies between Tmin and the bubble temperature. Above the vapour: between the dew temperature and Tmax. Between both: between the two. If the saturation calculation fails: [Tmin, Tmax].
2. p,T flash at both ends. An end that fails moves inwards by bisection, at most 50 times or until 0.01 K is left.
3. A change of sign: TOMS 748 in T (40 bits, 100), then the p,T flash at the middle. No change of sign: the end with the smaller difference.
4. Check as in 2.2. If it fails: `HSU_P_flash for mixture did not converge to the specification: ...`.

At constant pressure h and s of a stable mixture rise with T, so their solution is unique. u rises too, except where a fluid expands very strongly.

### 2.4 Density with enthalpy, entropy or internal energy (`Flash.cpp:2868-3083`)

1. One phase: search T in [Tmin, Tmax] at the given density with TOMS 748. Accept if p > 0, dp/drho > 0 and the mixture is stable at (T, p). (Same error as in 2.2.)
2. Otherwise two nested searches: T in steps of 0.1 decades, and for each the pressure that gives the density, in steps of 0.5 decades from max(p_triple, 100 Pa) to pmax. Both are refined with TOMS 748 (40 bits).
3. Both inputs are checked with 1e-6 (|value| + 1).

### 2.5 Enthalpy with entropy (`Flash.cpp:5293-5515`)

The outer search varies T, the inner one is the S,T flash of 2.2. The lower end starts at Tmin and rises by 0.5 K until the inner search succeeds, the upper end starts at 1.01 Tmax and falls by 0.1 K.
The interval is divided into 50 steps; the first change of sign between two neighbours that both work is refined with TOMS 748 (30 bits, 100). Without one: Brent over the whole interval.
Equal signs at both ends with the smaller difference at the upper one: `HS inputs correspond to temperature above maximum temperature of EOS`.

### 2.6 Quality per mass (`Abs.cpp:929-1005`)

    w = Q M_V / (Q M_V + (1 - Q) M_L)

Q is found with TOMS 748 on [1e-12, 1 - 1e-12] (48 bits, 50), with one flash per step, then a last flash at the middle. w = 0 and w = 1 are used directly. M_L and M_V are the molar masses of the two phases.
Checked: 200 K, w = 0.5 gives Q = 0.5903625430082085.

### 2.7 Imposed phases

| Inputs | Effect for a mixture |
|---|---|
| p,T | Section 1.3 with this phase, no test of stability |
| D,T | p = p(T, rho) and nothing else, so states inside the two-phase region are possible. HEOS and GERG refused `supercritical` and `supercritical_gas` at 200 K; the cubics did not |
| H, S or U with T | A density search between bounds that belong to pure fluids. Checked for H at 300 K: works for HEOS, fails for SRK |
| H, S or U with p | Section 2.3 with p,T flashes of this phase |
| D with H, S or U | Section 2.4. The imposed phase is applied to some of the inner steps only |
| `twophase` with any | An error, or a "state" whose enthalpy is NaN |

Checked at 200 K and 1 MPa: `supercritical` and `supercritical_gas` give the gas root, `supercritical_liquid` the liquid root. The name that was imposed is the name that is reported. The cubic backends refuse `supercritical` where three
roots exist (`Specified phase is invalid`).

**Starting guesses** (low-level interface only): p,T with a density, p,Q and Q,T with all of T or p, both densities and both compositions. The other pairs fail for mixtures.

---

## 3. Limits

Nothing is checked for HEOS mixtures and cubics except that 0 <= Q <= 1 and that T, p and rho of the result are finite. The melting lines of the components are not used. GERG refuses results outside of 60 to
700 K (document 08, section 15.4).

**GERG has no triple point: T_triple is 0 and p_triple infinite.** Every search in section 2 that starts at p_triple therefore starts at infinity and finds nothing. Checked for states with two phases at 200 K: D,T, S,T and U,T
fail with `scanning P in [inf, 7e+07]`, and D,H and H,S fail as well (defect 3). Single phases are found by the first attempt, and H,p works.

---

## 4. What the cubic backends do differently

The mixture flashes, the test of stability, the phase split, the envelope and the critical points are those of document 08. Only the following is replaced.

### 4.1 Constant reducing state

T_r = 1 K and rho_r = 1 mol/m3 for every composition, so tau = 1/T and delta = rho. All composition derivatives of the reducing state are zero. `alpha0` uses the same values.
Consequences: third composition derivatives of alphar are *not* zero as in the multi-fluid model, and everything that takes rho_r for a typical density goes wrong (1.4 and defect 5).

### 4.2 Density (`CB:450-566, 756-900`)

All roots come from the cubic formula, see document 09, section 2.7. Without a phase: the lower Gibbs energy of the smallest positive and the largest root, the smallest on a tie. With a phase: gas takes the smallest
positive root, liquid the largest. **If there is only one root it is taken, whatever phase was asked for.** Checked: SRK, `phase_gas` at 200 K and 5 MPa returns 17633.07 mol/m3. A starting density is ignored.
`rho_max = 0.9/(b - c)`.

### 4.3 Inputs (`CB:335-448`)

p,T and D,T with an imposed phase are answered directly. Everything else goes to section 2. H,T is refused for a pure cubic but not for a mixture.

### 4.4 Search for critical points (`CB:145-200`)

The same trace as in document 08, section 13.2, but the starting point and the steps are converted from a linear reducing state to T_r = 1 K and rho_r = 1 mol/m3:

    T_lin = sum x_i T_c,i          v_lin = sum x_i (v_c,i - c_i)       rho_lin = 1/v_lin
    v_c,i [L/mol] = 2.14107171795 (T_c,i/p_c,i * 1000) + 0.00773144012514
    tau0 = 0.66 / T_lin       delta0 = 0.5 rho_lin       steps: 5 times those of document 08, with the same factors

The search ends when 1/rho < 1.1 (b - c).

### 4.5 Parameters that can be changed

| What | Names | Applies to |
|---|---|---|
| Binary parameter | `kij`, `k_ij` | A pair, symmetric |
| Volume translation | `c`, `cm`, `c_m`; `c_all` for every component at once | A component |
| Critical constants | `Tc`, `Tcrit`; `pc`, `pcrit` | A component |
| UNIFAC surface | `Q`, `Qk`, `Q_k` | A component, VTPR only |
| Alpha function with three constants | `MC`, `mc`, `Mathias-Copeman`; `TWU`, `Twu`, `twu` | A component |

These exist in the low-level interface only. No fluid string can set them. For HEOS mixtures see section 5.3.

### 4.6 Descriptions

`get_fluid_param_string` knows only `name`, `aliases`, `CAS`, `pure` and `JSON`. Names are those of the cubic file, in capitals. Checked: `SRK::Methane` has the name `METHANE`; `formula` fails.

---

## 5. Outputs of a mixture

### 5.1 One phase

"yes" is a value, "-" an error. Checked in one phase at 300 K, 0.5 MPa.

| Output | HEOS | GERG | SRK, PR | PC-SAFT |
|---|---|---|---|---|
| T, p, density, quality, phase | yes | yes | yes | yes |
| h, s, u, g, a, cp, cv, speed of sound, their residual and ideal parts | yes | yes | yes | residual h, s, g only |
| Z, alphar | yes | yes | yes | yes |
| Virial coefficients, compressibilities, PIP, alpha0, tau, delta | yes | yes | yes | - |
| Partial derivatives of first and second order | yes | yes | yes | - |
| Viscosity, thermal conductivity, Prandtl number | estimate (5.4) | - | - | - |
| Surface tension | - | - | - | - |
| Fugacity, its coefficient, chemical potential of a component | yes | yes | yes | - |
| Molar mass | yes | yes | yes | yes |

The quality of a single phase is -1, with PC-SAFT 0 or 1. PropsSI has no name for quantities of a component, for compositions of phases, for excess properties and for critical points other than the single stable one.
They exist only in the low-level interface.

### 5.2 Two phases

| Output | Value for 0 < Q < 1 |
|---|---|
| h, s, u, g, a | Sum over both phases, weighted with amounts |
| Density | `1/rho = Q/rho_V + (1-Q)/rho_L` |
| Mass quality | HEOS and GERG as in 2.6. SRK and PR: NaN, and PropsSI fails with an empty message (defect 4) |
| Fugacity, chemical potential | Weighted mean of two equal values |
| Fugacity coefficient | Error; ask the phases |
| Speed of sound, viscosity, conductivity, Prandtl number | Error, as for pure fluids |
| cp, cv, compressibilities, PIP, alphar and all partial derivatives | A value for a uniform fluid with the mean density, which does not exist. Checked: cp = -133.5 J/(mol K) at 200 K, Q = 0.4. The same as 05-B10 |
| Derivatives along saturation | Only for Q = 0 and Q = 1, see 5.5 |
| Properties and composition of each phase | Low-level interface only |

### 5.3 Constants

| Output | HEOS | GERG | SRK, PR |
|---|---|---|---|
| Molar mass, Tmin, Tmax, pmax, T_triple, p_triple | Sum of x_i times the value of i | The same; T_triple = 0, p_triple infinite | Document 09, section 2.6; T_triple = 0 |
| Gas constant | 8.31446261815324, or sum x_i R_i | 8.314472 | 8.31446261815324 |
| T_reducing, rhomolar_reducing | Document 08, section 2 | the same | 1 and 1 |
| p_reducing | infinite, so an error in PropsSI | the same | the same |
| T_critical, p_critical, rhomolar_critical | The stable critical point, if there is exactly one | - (08-14.2) | as HEOS |
| Acentric factor, ODP, GWP, enthalpy of formation | - | - | - |
| Hazard classes FH, HH, PH | Those of the first component | infinite | infinite |

Changing binary parameters on a live state (`Mix.cpp:352-520`): `betaT`, `gammaT`, `betaV`, `gammaV`, `Fij` as numbers and `function` as text; `linear` and `Lorentz-Berthelot` as simple mixing rules; and the residual part of one component can be replaced by `SRK`,
`Peng-Robinson` or `XiangDeiters`, built from its reducing point and acentric factor with R = 8.3144598. GERG refuses all of these.

### 5.4 Viscosity and thermal conductivity (`Mix.cpp:913-934, 1182-1203`)

An estimate that the source itself calls "highly approximate". Every pure component is evaluated at the temperature and *molar density of the mixture*, also where the pure fluid would be boiling:

    ln eta = sum x_i ln eta_i(T, rho)          lambda = sum x_i lambda_i(T, rho)

Checked at 300 K, 40.25268814970918 mol/m3: eta = 1.0235565022963463e-5 Pa s from 1.113592270475265e-5 (methane) and 9.408002741847355e-6 (ethane); lambda = 0.027805881665806186 W/(m K). One component without a correlation makes it fail.

### 5.5 Derivatives in and along the two-phase region

*Along the bubble or dew line* at constant overall composition: document 05, section 7.4. Checked against differences of the saturation pressure at 199.99 and 200.01 K: bubble 60692.07 Pa/K (difference 60692.07), dew
20347.99 (difference 20347.99).

*Inside the two-phase region* (low-level interface, `Mix.cpp:4510-4600`): the formulas are those of a pure fluid and ignore that both compositions change. (drho/dh)_p is wrong for a mixture (defect 6), (drho/dp)_h and the splined density
fail, and the derivatives of the quality are refused for mixtures.

---

## 6. Text forms

### 6.1 Names

    [backend::]name[fraction]&name[fraction]...

| Text | Result (all checked) |
|---|---|
| `Methane[0.5]&Ethane[0.5]` | Mixture, mole fractions |
| `Methane&Ethane` | Error: the number of fractions differs from that of the components. Works only for information that needs no composition |
| `METHANE[0.5]&ethane[0.5]`, `CH4[..]`, `R50[..]`, `74-82-8[..]` | HEOS finds names, aliases, CAS numbers and their capital forms |
| `SRK::METHANE[0.5]&ethane[0.5]` | Cubics: name in any case, then aliases of the cubic file. No CAS numbers; `C2H6` is unknown |
| `GERG2008::CH4[..]&n-Butane[..]` | GERG names, or every name of the general fluid library whose CAS number is in the GERG table |
| `PCSAFT::METHANE[..]&N-BUTANE[..]` | Exactly as in the PC-SAFT file, in capitals. `Methane` is unknown |
| `VTPR::...` | Error unless `VTPR_UNIFAC_PATH` is set. No UNIFAC data come with the original |
| `Methane[1]&Ethane[0]` | Pure methane: a component up to 10 eps is left out |
| `Methane[0.5]&Methane[0.5]` | HEOS: no binary pair. SRK: pure methane |
| `Methane[0.5]&Ethane[0.5]?{...}` | Options are refused (document 05, section 4.2) |

The order of the components has no influence on results beyond the last digits. A pseudo-pure fluid such as `R410A` or `Air` cannot be a component, because it has no binary pairs.

A missing pair is an error with HEOS and PC-SAFT (`Could not match the binary pair [CAS1,CAS2]`). SRK and PR take k_ij = 0 for every pair; there is no file with values. GERG has all pairs.

### 6.2 Sum of the fractions

It is neither checked nor corrected. Every property then belongs to no mixture at all. Checked at 300 K, 1e5 Pa: `Methane[0.25]&Ethane[0.25]` has the molar mass 0.01152796 kg/mol, half of that of either mixture of these two gases with
a similar ratio, and the density 0.46209864828789754 kg/m3 instead of 0.92806275776464. Properties of matter cannot depend on whether the same proportions are written as 1:1 or as 0.25:0.25 (defect 7).

### 6.3 Predefined mixtures

154 blends. The key is the name with `.mix` (`R410A.mix`) or that text in capitals (`R410A.MIX`). `r410a.mix` is unknown. Only with HEOS, only as a single name, not as a component, not with `SRK::`, `PR::`, `GERG2008::` or `PCSAFT::`. A fraction behind it is
ignored. The name reported is that of the first component (`R32`), and `pure` is `false`. The mole fractions of all 154 add up to 1 within 2e-15.

### 6.4 Prefixes

`HEOS`, `HelmholtzEOSBackend`, `HelmholtzEOSMixtureBackend`; `GERG2004`, `GERG2008`; `SRK`, `PR`, `VTPR`, `PCSAFT`; each also with `Backend` behind it, where PR is spelled `PengRobinsonBackend`. Case matters. With one component they give pure fluids: `GERG2008::Methane`, `SRK::Water`.

### 6.5 Alpha functions and other options

There is no text form for them. A fluid of the cubic file can bring an alpha function (document 09, section 2.4); otherwise the low-level interface is needed (4.5).

---

## 7. Defects of the original

Numbers are used as references, as in 10-7.1.

| # | Where | Defect | Evidence | Status |
|---|---|---|---|---|
| 1 | `Flash.cpp:4371-4450, 2868-2965` | D,T and D with H, S or U return a single phase inside the two-phase region. The test asks whether the mixture is stable at (T, p(T, rho)), but the stable phase at that pressure has another density. | HEOS, 200 K, 6000 mol/m3: "gas" at 663.8 MPa. For this T and p the original itself gives 28537.48 mol/m3, and its Gibbs energy is lower: 24710 against 118494 J/mol. The true state is two-phase: `Q,T` with Q = 0.195 has 6103.29 mol/m3 at 2.1816 MPa. The same at 8000 mol/m3, at 170 K from 10000 to 16000 mol/m3, and for the state Q = 0.2 at 200 K when it is calculated back from D,H, D,S and D,U (about 800 MPa, 203 to 205 K). SRK, 170 K, 2000 mol/m3: "liquid" with negative compressibility, -1.58e-5 1/Pa. | proven |
| 2 | `Flash.cpp:4371-4650` | After the pressure search of a D,T flash the density of the result is not compared with the given one, as is done for H, S and U. | Reading. No wrong result of this kind was seen; the states of defect 1 have the given density. | suspected |
| 3 | `Flash.cpp:4371-4650`, `Gerg.cpp` | With GERG the pressure searches start at an infinite triple pressure. | D,T at 200 K and 1000 mol/m3 fails with `scanning P in [inf, 7e+07]`, although p,T at 200 K and 0.9 MPa gives Q = 0.591 and 988.48 mol/m3, so the state exists at a slightly higher pressure. | proven; a state that is not found |
| 4 | `CB`, `Abs.cpp:864` | Mass quality of a cubic mixture is NaN, and flashes from it fail with an empty message. | SRK, 200 K, 0.5 MPa: Q = 0.87559 is returned, Qmass is not. Both compositions and the molar masses are known, so 2.6 gives it. | proven; a value that is missing |
| 5 | `Mix.cpp:216`, `CB:884` | Cubic mixtures: every fluid denser than 1 mol/m3 is called liquid. | SRK, nitrogen/methane 0.4/0.6, 300 K, 1e5 Pa: Z = 0.99908 and "liquid". At 300 K this mixture has no liquid at all. | proven |
| 6 | `Mix.cpp:4510-4515` | (drho/dh)_p of a boiling mixture treats both compositions as constant. | 5e5 Pa, h = 8000 J/mol: -0.069167; from the densities at 7995 and 8005 J/mol: -0.057382. | proven |
| 7 | `Cool.cpp:244-302` | Fractions that do not add up to 1 are accepted. | 6.2 | proven |
| 8 | `PCSAFTBackend.cpp:2049` | PC-SAFT p,Q can end in the trivial solution. | Methane/n-butane 0.5/0.5, 5e5 Pa, Q = 0: 800 K and 75.2 mol/m3, a hot gas. Q,T with Q = 0 gives 0.532 MPa at 140 K, so the bubble temperature is a little below 140 K. | proven |
| 9 | `Mix.cpp:3312` | With `supercritical_liquid` imposed, the density search starts with the ancillary equation of the *first component*. | Reading. The two states tried converged to the right root. | suspected |
| 10 | `Mix.cpp`, solver for H, S or U at given T | With an imposed phase the bounds come from a critical state that is never set for mixtures. | Reading; cubics fail with `not able to bound input`. | suspected |

Suggested treatment: 1: accept a uniform state only if its density is the one of the stable phase at its own T and p. 2: compare the result of every flash with both inputs. 3: start at a small positive pressure. 5: compare with a typical critical density.
6: refuse, or differentiate the flash. 7: refuse with a message that shows how to write it. 8: reject solutions with two equal phases.

---

## 8. Reference values

Methane/ethane 0.5/0.5, from the DLL.

| State | HEOS | GERG2008 | SRK | PR |
|---|---|---|---|---|
| rho(300 K, 5 MPa) | 2583.9944768424775 | 2583.974062800061 | 2567.0660137441137 | 2660.7283678693893 |
| Q(200 K, 0.5 MPa) | 0.8844094806949989 | 0.8845369560593856 | 0.8755904800795562 | 0.8813872935450578 |
| rho, same state | 364.22651939810737 | 364.20006569379245 | 366.5703297059556 | 366.26098288849136 |
| p(200 K, Q = 0) | 2638842.645818201 | 2639238.9173791134 | 2684416.2227042615 | 2640433.3235877715 |
| T(0.5 MPa, Q = 0.4) | 167.20688424484612 | 167.21365760612662 | 167.78896799770922 | 168.22759577090162 |
| T(0.5 MPa, s = 60) | 194.21316554729657 | - | 194.57753496239877 | 194.20528534163185 |
| p(200 K, 1000 mol/m3) | 906489.5963700763 | - | 903704.1745152334 | 896321.9065528845 |
| T(h = 12000, s = 90) | 166.7277603414961 | - | 167.12867123642167 | 166.49780381650115 |
| T_critical | 262.5286424489317 | - | 266.3228194741397 | 265.7188534516888 |

`-`: other zero of enthalpy and entropy, or not available. `R410A.mix` at 300 K, 1e5 Pa: 40.60488486848982 mol/m3; T_critical 344.49410103472854 K. PC-SAFT, methane/n-butane 0.5/0.5, 300 K, 1e5 Pa: 40.49813143537096 mol/m3.

## 9. What this document does not cover

* How the original builds its Chebyshev series (`Cheb.cpp:283-780`). Only the choice of the root matters.
* Tracing of ideal curves (Joule-Thomson, Joule inversion, Boyle, ideal), which also exists for mixtures in the low-level interface.
* VTPR was read, but not run: the UNIFAC files are not part of the original.
* Defects 1 and 5 were looked for with one or two mixtures only. Other mixtures may show more.
