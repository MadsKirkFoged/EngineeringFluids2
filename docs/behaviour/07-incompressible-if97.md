# 07 - Incompressible fluids, IAPWS-IF97 water, and Bollengier high-pressure water

This document describes the behaviour of three independent property models of CoolProp 8.1.0. It is
written so that the models can be implemented without opening the original source.

| Part | Model | How a user selects it |
|---|---|---|
| A | Incompressible liquids and brines | `INCOMP::NAME`, `INCOMP::NAME[0.4]`, `INCOMP::NAME-40%` |
| B | IAPWS Industrial Formulation 1997 for water | `IF97::Water` |
| C | Bollengier, Brown and Shaw (2019) liquid water to 2300 MPa | `BOLLENGIER::Water` |

Conventions used here:

- Source locations are `path:line`, relative to the CoolProp 8.1.0 source root.
- `eps` is the double precision machine epsilon, 2.220446049250313e-16.
- Units are SI on the outside. Units used inside a correlation are stated where they differ.
- "Error" means the call fails with a message. The high-level function then returns infinity.
- Numbers called "reference value" were produced with the official 8.1.0 DLL during this study.
- `[proven]` marks behaviour confirmed with that DLL. Everything else comes from reading the source.

---

# Part A - Incompressible liquids and brines

## A1. The idea

A liquid is described by a handful of independent fits against temperature T and, for solutions,
composition x. Density does not depend on pressure. Everything caloric follows from two fits:

- density rho(T, x)
- specific heat c(T, x), reported as both cp and cv

Enthalpy, entropy and internal energy are exact integrals of these fits plus an exact linear
pressure term. Viscosity, conductivity, vapour pressure and freezing temperature are separate fits.

Background papers: Bell, Wronski, Quoilin and Lemort, Ind. Eng. Chem. Res. 53 (2014) 2498 (the
CoolProp paper). Each data file names its own data source, for example Melinder (2010, IIR),
Skovrup (SecCool), Patek and Klomfar (2006, LiBr), Sharqawy et al. (2010, sea water) and ASHRAE
(2001).

## A2. Data

127 files: `dev/incompressible_liquids/json/*.json`, one per fluid, file name equal to the fluid
name. The build packs them into one array with `dev/generate_headers.py:450-479`. A C# library can
embed the files directly.

| Key | Meaning | Default |
|---|---|---|
| `name`, `description`, `reference` | text | required |
| `Tmin`, `Tmax` | valid temperature range, K | required |
| `TminPsat` | vapour pressure is only defined above this, K | 0 |
| `xmin`, `xmax` | valid composition range, fraction 0..1 | 0, 1 |
| `xid` | composition basis: `pure`, `mass`, `volume`, `mole` | required |
| `Tbase`, `xbase` | centring values of the polynomial fits | 0, 0 |
| property entries, see below | `{type, coeffs, NRMS, ...}` | "notdefined" |

Property entries: `density`, `density_cheb`, `specific_heat`, `specific_heat_cheb`, `viscosity`,
`conductivity`, `saturation_pressure`, `T_freeze`, and the unused `mass2input`, `volume2input`,
`mole2input`. `*_cheb` entries also hold `Trange` = [low, high] of the fit and their own `xbase`.
An entry of type `notdefined` (its coeffs hold the text "null") means the property is missing.

What the shipped files contain:

| Aspect | Content |
|---|---|
| Basis | 75 pure, 39 mass, 13 volume (AEG, AKF, AL, AN, APG, GKN, PK2, PKL, ZAC, ZFC, ZLC, ZM, ZMC), no mole |
| Density and specific heat | every fluid has both a classic polynomial and a Chebyshev fit |
| Viscosity | 46 exponential, 66 exponential-polynomial, 3 log-exponential (DSF, PNF2, T72), 2 polynomial (AS10, NaK), 10 missing (Acetone, ExampleDigital, ExampleSolution and seven Food* entries) |
| Conductivity | polynomial, missing for Acetone, ExampleDigital, ExampleSolution |
| Vapour pressure | 27 fluids only. Log-exponential: DowJ, DowQ, PCR. Exponential: ExampleDigitalPure, ExamplePure, LiqNa, S800, T66, TD12, TVP1, Water. The rest are exponential-polynomials (LiBr and MITSW depend on x) |
| Freezing temperature | missing for all pure fluids and ExampleDigital, ExampleSolution, IceEA, IceNA, IcePG, LiBr. Otherwise a polynomial or exponential-polynomial with one row, plus one `polyoffset` (ExampleSecCool) |

Some `Tbase` values are zero or lie outside the valid range. This is harmless but the centring must
still be taken from the file.

### Loading rules (`src/Backends/Incompressible/IncompressibleLibrary.cpp:348-599`)

- `polynomial`, `exppolynomial` and `chebyshev` coefficients are a matrix. Rows are powers (or
  Chebyshev orders) in T, columns are powers in x.
- `exponential`, `logexponential` and `polyoffset` coefficients are a plain list. The first two need
  exactly 3 numbers.
- A `*_cheb` entry must have type `chebyshev`. The classic entry may be absent only if the Chebyshev
  one is present. An unknown type for density or specific heat is an error.
- A name may not contain any of `, | [ ] : &`.
- A user can add fluids as JSON (one object or an array). Adding an existing name replaces it, but
  changing a pure fluid into a solution, or the reverse, is refused.
- A fluid is "pure" when its density matrix has one column. Classic and Chebyshev density must agree
  on this.
- 0 < Tmin < Tmax is required. A Chebyshev range must cover [Tmin, Tmax] within
  1e-6 * max(1 K, Tmax - Tmin).

## A3. The six fit types

Let y = T - Tbase and z = x - xbase.

| Type | Value |
|---|---|
| polynomial | P = sum over i, j of a_ij y^i z^j |
| exppolynomial | exp(P) |
| exponential | exp( c0 / (T + c1) - c2 ) |
| logexponential | exp( c1 * ln(1/w + 1/w^2) + c2 ), with w = T + c0 |
| polyoffset | sum over k >= 1 of a_k (q - a0)^(k-1), where a0 is the offset and q the argument |
| chebyshev | sum over k of b_k(x) T_k(u), with b_k = sum over j of C_kj (x - xbase_cheb)^j and u = (2T - (hi + lo)) / (hi - lo) |

Evaluation details that affect the last digits:

- Polynomial: Horner in both directions. The inner Horner runs over x starting from the highest
  column, the outer over T (`src/Backends/Incompressible/IncompressibleFluid.cpp:55-75`). For a
  one-column matrix x is ignored.
- Chebyshev: first build b_k by multiplying with powers of (x - xbase_cheb), then Clenshaw. u is not
  clamped to [-1, 1] (`IncompressibleFluid.cpp:136-171`).
- Pole guard for exponential and logexponential (`IncompressibleFluid.cpp:17-41`): let d be the
  distance to the pole (T + c1, or w). If |d| <= e with e = 100 eps, the value is linearly
  interpolated between the values at d = -11e and d = +11e. No normal input reaches this.

Which properties accept which type:

| Property | Types accepted | Argument for the one-dimensional types |
|---|---|---|
| density, viscosity, conductivity, vapour pressure | all | T |
| specific heat | polynomial, chebyshev | - |
| derivative of density | polynomial, chebyshev | - |
| freezing temperature | polynomial and exppolynomial in (p, x) with pressure base 0; exponential and logexponential in x; polyoffset see A10 bug 1 | x |

All shipped polynomial freezing curves have one row, so they depend on x only.

An undefined property fails with a message of the form "INCOMP::NAME does not define ...".

### Which density and specific heat fit is used

The configuration key `INCOMP_PREFER_CHEBYSHEV_CALORIC` is true by default
(`include/CoolProp/detail/configuration_keys.h:115`). The Chebyshev fit is used when it exists and
either the key is true or there is no classic fit. A low-level state reads the key once when it is
created. The high-level functions follow a change at once.

The two fits differ noticeably [proven]: DowQ at 400 K and 1 MPa gives h = 195230.5431188958 J/kg with
Chebyshev and 195225.5273973642 J/kg with the classic fit.

## A4. Derived coefficients

These are computed once when the fluid is loaded (`IncompressibleFluid.cpp:271-362`).

| Needed | Classic polynomial | Chebyshev |
|---|---|---|
| d rho / dT | rows shifted, i * a_i | derivative recurrence, scaled by 2 / (hi - lo) |
| H = integral of c dT | a_i y^(i+1) / (i+1) | antiderivative recurrence, scaled by (hi - lo) / 2, constant term 0 |
| S = integral of c/T dT | see below | expand c/T first, then antiderivative |

**Classic entropy integral.** For each row, with b = -Tbase,

    integral of y^i / T dT = b^i ln T + sum over m = 0..i-1 of b^m y^(i-m) / (i-m)

Collect this into one polynomial in y plus one separate coefficient row that multiplies ln T
(`IncompressibleFluid.cpp:112-125`).

**Chebyshev derivative.** For degree n, going down from k = n-1:
d_k = d_(k+2) + 2 (k+1) a_(k+1). Halve d_0, then apply the scale.

**Chebyshev antiderivative.** B_1 = a_0, B_2 = a_1 / 4. For k >= 2 add a_k / (2(k+1)) to B_(k+1)
and subtract a_k / (2(k-1)) from B_(k-1). Then apply the scale.

**Chebyshev expansion of c/T** (`IncompressibleFluid.cpp:215-247`). Interpolate at the
Chebyshev-Lobatto points u_i = cos(pi i / N), i = 0..N:

    coefficient_j = sum over i of  2 / (p_j p_i N) * cos(pi j i / N) * c(u_i) / T_i
    p = 2 for the first and last index, otherwise 1

Start with N = number of rows + 8. The tail is the largest magnitude among the last three
coefficients divided by the largest magnitude of all, and the worst column counts. Stop when the tail
is below 1e-13 or N >= 96. Otherwise add 16 to N and repeat.

## A5. State equations

With v = 1/rho and rho_T = d rho / dT at constant p and x:

    dh/dp at constant T = g_h = (1/rho) * (1 + (T/rho) * rho_T)
    ds/dp at constant T = g_s = rho_T / rho^2

    h_raw(T, p, x) = H(T, x) + p * g_h(T, x)
    s_raw(T, p, x) = S(T, x) + p * g_s(T, x)

    h = h_ref + h_raw(T, p, x) - h_raw(T_ref, p_ref, x_ref)
    s = s_ref + s_raw(T, p, x) - s_raw(T_ref, p_ref, x_ref)
    u = h - p / rho
    cp = cv = c(T, x)
    Prandtl = cp * viscosity / conductivity

**Reference state.** T_ref = 293.15 K, p_ref = 101325 Pa, h_ref = 0, s_ref = 0, and x_ref is always
the current composition. Changing the composition recomputes the reference at the new x. So h and s
of two different concentrations of one brine are both zero at 20 degrees C and cannot be used for heats of
mixing. The high-level function for changing the reference state does not reach these fluids. Only a
low-level state has a method for it.

**Partial derivatives.** Only the first derivatives in this table exist. Any other combination is an
error (`src/Backends/Incompressible/IncompressibleBackend.cpp:533-557`).

| Derivative | Value |
|---|---|
| rho with respect to p, any constant | 0 |
| h with respect to T at constant p | c |
| s with respect to T at constant p | c / T |
| rho with respect to T at constant p | rho_T |
| rho with respect to h, or s, at constant p | rho_T / c, or rho_T T / c |
| h, or s, with respect to p at constant T | g_h, or g_s |
| h with respect to s at constant T | g_h / g_s |
| inverse of each row above except the first | reciprocal |

**Not available:** molar quantities, molar mass, speed of sound, phase, Gibbs and Helmholtz energy,
compressibility, critical point. Asking gives an error. Exception: vapour quality `Q` returns minus
infinity without an error [proven].

**Trivial outputs** do not need a state: `Tmin`, `Tmax`, `fraction_min`, `fraction_max`, `T_freeze`.
`T_freeze` uses the composition and checks only the composition range. The pressure is not set at that
point (minus infinity), which is harmless for curves that depend only on x.

## A6. Composition

- The number is always interpreted in the basis named by `xid`. Conversion between mass, volume and
  mole basis is not implemented and is an error (`IncompressibleFluid.cpp:637-744`).
- A pure fluid always uses x = 1, whatever is given.
- Text forms: `NAME[0.4]` is a fraction and must be within 0..1. `NAME-40%` is split at `-`, must give
  exactly two parts and must end with `%`; the number is multiplied by 0.01
  (`src/CoolProp.cpp:138-302`).
- A solution without a concentration is treated as x = 1, which normally fails the range check. The
  message is "Your composition 1 is not between 0 and 0.6." for MEG [proven].
- A state needs exactly one fraction. A solution fraction must be within [0, 1].
- Imposing a phase is refused, because the fluid is always liquid.

## A7. Limit checks

Every update runs these checks in this order after T and p are known
(`IncompressibleBackend.cpp:61-154`, `IncompressibleFluid.cpp:827-880`):

1. p < 0, or p not finite: error.
2. T < 0, or T not finite: error.
3. T outside [Tmin, Tmax], no tolerance: error.
4. If a freezing curve exists and T < T_freeze(p, x): error "Your temperature ... is below the
   freezing point of ...".
5. If a vapour pressure can be evaluated and p < p_sat(T, x): error. If the vapour pressure is missing
   or T <= TminPsat, skip this check silently.
6. x outside [xmin (1 - 100 eps), xmax (1 + 100 eps)]: error.

Asking directly for a vapour pressure at T <= TminPsat is an error.

## A8. Flashes

Supported input pairs: (p, T), (h, p), (rho, p), (p, s), and (Q, T) with Q = 0 only, which sets
p = p_sat(T, x). All other pairs, including (u, p) and (h, s), give "This pair of inputs [...] is not
yet supported". Pairs that need T solve one equation on the full interval [Tmin, Tmax] with
Brent's method:

| Pair | Residual | Absolute tolerance t | Iteration limit |
|---|---|---|---|
| (h, p) | h_raw(T) - h_raw(target) | 1000 eps | 15 |
| (p, s) | s_raw(T) - s_raw(target) | 1e-12 * Tmax | 15 |
| (rho, p), Chebyshev | rho(T) - target | 1000 eps | 100 |
| (rho, p), classic | rho(T) - target | 1000 eps | 10 |

The macheps argument is eps in all cases. The target is shifted by the reference first, so the solver
works on raw values.

### Brent solver as used here (`src/Solvers.cpp:522-647`)

This is the zero finder of R. P. Brent, Algorithms for Minimization without Derivatives (1973), with
these additions:

1. Evaluate f(a) and f(b). If |f(b)| < t return b. If |f(a)| < t return a.
2. If either value is not finite: error.
3. If f(a) f(b) > 0: error "Inputs in Brent [a,b] do not bracket the root. Function values are [...]".
4. Loop while |m| > tol and f(b) is not zero, with m = (c - b)/2 and tol = 2 macheps |b| + t. Use
   Brent's usual choice between bisection, secant and inverse quadratic interpolation.
5. After each step return b if |f(b)| < macheps.
6. If the number of steps exceeds the limit: error "Brent's method reached maximum number of steps".
7. After the limit test return b if |f(b)| < 2 macheps |b|.

Consequences that matter in practice [proven]:

- The bracket is always the whole temperature range, also below the freezing point. If the property
  is not monotonic over it, a valid state can fail with "do not bracket", or a different root can be
  returned. Dilute brines have a density maximum, so rho-p flashes fail for them. See A10 bug 2.
- In a scan of 5400 round trips over all 127 fluids (three compositions, five temperatures, 5 MPa and
  100 MPa), 225 failed with the Chebyshev fits and 193 with the classic fits. Nearly all were
  "do not bracket". Where the root was unique and the call succeeded, rho-p round trips agreed to
  5e-12 K.

## A9. Reference values, incompressible

At 300 K and 101325 Pa for `INCOMP::MEG-40%`:

| Output | Value |
|---|---|
| density | 1048.4715917033004 |
| h | 24199.59848939318 |
| s | 81.59928873134174 |
| u | 24102.95781662551 |
| cp = cv | 3546.725843446237 |
| viscosity | 0.002298151886406635 |
| conductivity | 0.4305332252166446 |
| Prandtl | 18.93213859065485 |
| T_freeze | 249.33714164082545 |
| T from (h = 20000, p) | 298.8150827374381 |
| T from (s = 100, p) | 301.5591660458051 |
| T from (rho = 1050, p) | 296.9675555542808 |
| dh/dp at constant T | 0.0008142449609992498 |

| Call | Value |
|---|---|
| density, `MEG-30.5%`, 300 K, 101325 Pa | 1035.8016587500604 |
| density, `AEG-30%`, 300 K, 101325 Pa | 1042.5696500834888 |
| density, `MITSW-10%`, 300 K, 101325 Pa | 1072.426482450173 |
| vapour pressure, `MITSW-10%`, 300 K | 3317.7297135180033 |
| vapour pressure, `DowQ`, 400 K | 854.6485376576999 |
| s, `DowQ`, 400 K, 1 MPa, Chebyshev | 562.3396590743732 |
| s, `DowQ`, 400 K, 1 MPa, classic | 562.3294433403589 |
| density, `DowQ`, 400 K, 1 MPa, classic | 884.3769614679442 |
| density, `ExampleSecCool[0.4]`, 268.15 K, 1 MPa | 948.4398223988737 |

The original test suite also lists hand-checked values for MMA2, ExampleMelinder, ExampleSecCool and
ExamplePure at `IncompressibleFluid.cpp:946-1061`, with tolerances of 1e-4 to 1e-3.

## A10. Suspected bugs, incompressible

1. **ExampleSecCool never applies its freezing point** [proven]. A plain coefficient list is stored as
   a column, and the evaluation of `polyoffset` treats a column as a function of the first argument,
   here pressure, instead of composition (`IncompressibleLibrary.cpp:371-374`,
   `IncompressibleFluid.cpp:406-421`, `565-566`). `T_freeze` returns NaN. A density at 224 K and
   x = 0.1 returns 968.618, though evaluating the same coefficients in x gives a freezing point of
   266.5 K. Only this one example fluid is affected.
2. **rho-p flash fails for valid brine states** [proven]. `INCOMP::MEG[0.06]` at 300 K and 5 MPa has
   density 1003.6652377967806. A flash with density 1000 or 1006, both inside the range covered by
   valid states, fails because the density at Tmin = 173.15 K (far below freezing) and at Tmax are both
   lower. Starting the bracket at max(Tmin, T_freeze) would solve this case.
3. **The iteration limit of 10 is too small for the classic rho-p flash** [proven]. With the classic
   fits, `INCOMP::MCA[0.15]` with density 1135.735234 and 100 MPa fails with "reached maximum number of
   steps of 10". With the Chebyshev fits the same call returns 271.1499989715137 K.
4. **d rho / dp is returned as 0 also at constant h or s** [proven]. It is zero only at constant T. For
   `MEG[0.4]` at 300 K and 1 MPa a finite difference of the model's own rho(p, h) gives 1.1741e-7
   kg/m3/Pa at constant h, and rho(p, s) gives -2.0122e-8 at constant s.
5. **cp is not the temperature derivative of the model's own enthalpy** [proven]. The missing term is
   -p T d2v/dT2. For `MEG[0.4]` at 300 K, cp is 3546.73 J/kg/K at every pressure, while a finite
   difference of h gives 3546.58 at 0.1 MPa, 3532.42 at 10 MPa and 3403.65 at 100 MPa. The project knows
   this and keeps it to stay faithful to the fitted data
   (`dev/incompressible_liquids/NOTES_thermodynamic_consistency.md`). Recommendation: keep it.

---

# Part B - IAPWS-IF97 water

## B1. Sources and structure

The library is one header, `externals/cpm/IF97/IF97.h` (version 2.4.0). The part that connects it to
CoolProp is `src/Backends/IF97/IF97Backend.h`. "IF97.h" below means the first file.

| Topic | Publication |
|---|---|
| Regions 1 to 5, T(p,h), T(p,s) in regions 1 and 2, saturation line | IAPWS R7-97(2012) |
| p(h,s) in regions 1 and 2, h2ab(s) | IAPWS SR2-01(2014) |
| T(p,h), T(p,s) in region 3 | IAPWS SR3-03(2014) |
| p(h,s) in region 3, saturation and boundary curves in h and s, T4(h,s) | IAPWS SR4-04(2014) |
| v(p,T) in region 3, 26 sub-regions | IAPWS SR5-05(2016) |
| derivatives | IAPWS Advisory Note No. 3 |
| viscosity | IAPWS R12-08, industrial form (critical factor 1) |
| thermal conductivity | IAPWS R15-11, industrial form |
| surface tension | IAPWS R1-76(2014) |

All coefficients are the published ones. Where this document gives a table location, the published
release holds the same numbers.

### Constants (IF97.h:76-111)

| Quantity | Value |
|---|---|
| R | 461.526 J/kg/K |
| molar mass | 0.018015268 kg/mol |
| Tcrit, pcrit, rhocrit | 647.096 K, 22.064 MPa, 322 kg/m3 |
| s_crit | 4412.02148223476 J/kg/K |
| Ttrip, ptrip | 273.16 K, 611.657 Pa |
| Tmin, Tmax | 273.15 K, 1073.15 K |
| pmin, pmax | 611.213 Pa, 100 MPa |
| Region 5 limit | 2273.15 K, 50 MPa |
| T23min, p23min | 623.15 K, 16.529164252605 MPa |
| T23max | 863.15 K |
| 2a/2b boundary, smallest 2b/2c pressure | 4 MPa, 6.54670 MPa |
| s_2bc | 5850 J/kg/K |
| s range | 0 to 11921.054825051103 J/kg/K |
| s at (Tmax, pmax) | 6040.48367171238 J/kg/K |
| triple point, liquid | h = 0.516837786577998 J/kg, s = -4.09187776773977e-4 J/kg/K |
| triple point, vapour | h = 2500910.9532932 J/kg, s = 9155.492076509681 J/kg/K |
| s' and s" at 623.15 K | 3778.281340 and 5210.887825 J/kg/K |
| s13min | 3397.782955 J/kg/K |
| B23 box | s 5048.096828 to 5260.578707 J/kg/K, h 2563592.004 to 2812942.061 J/kg |

Integer powers are computed by repeated squaring. A negative power first inverts the base.

## B2. Forward equations

### Regions 1, 2 and 5: Gibbs energy

g/(RT) = gamma(pi, tau) = gamma_0 + gamma_r. Subscripts p and t are derivatives with respect to pi
and tau.

| | Region 1 | Region 2 | Region 5 |
|---|---|---|---|
| T*, p* | 1386 K, 16.53 MPa | 540 K, 1 MPa | 1000 K, 1 MPa |
| ideal part | none | ln pi + sum n0 tau^J0 | ln pi + sum n0 tau^J0 |
| residual part | sum n (7.1 - pi)^I (tau - 1.222)^J | sum n pi^I (tau - 0.5)^J | sum n pi^I tau^J |
| coefficients | IF97.h:491 | IF97.h:571 and 617 | IF97.h:2722 and 2730 |

The source writes region 1 with (pi - 7.1)^I and has already flipped the sign of n for odd I. Do not
flip it a second time when you copy that table.

With tau = T*/T and pi = p/p*:

| Property | Formula |
|---|---|
| v | pi gamma_p R T / p |
| h | R T tau gamma_t |
| u | R T (tau gamma_t - pi gamma_p) |
| s | R (tau gamma_t - gamma) |
| cp | -R tau^2 gamma_tt |
| cv, regions 2 and 5 | cp - R (1 + pi gr_p - tau pi gr_pt)^2 / (1 - pi^2 gr_pp) |
| cv, region 1 | R [ -tau^2 g_tt + (g_p - tau g_pt)^2 / g_pp ] |
| w^2, regions 2 and 5 | R T (1 + 2 pi gr_p + pi^2 gr_p^2) / [ (1 - pi^2 gr_pp) + (1 + pi gr_p - tau pi gr_pt)^2 / (tau^2 gamma_tt) ] |
| w^2, region 1 | R T g_p^2 / [ (g_p - tau g_pt)^2 / (tau^2 g_tt) - g_pp ] |
| d rho/dp at constant T, regions 2 and 5 | (rho/p) (1 - pi^2 gr_pp) / (1 + pi gr_p) |
| d rho/dp at constant T, region 1 | -g_pp / (g_p^2 R T) |

gr is the residual part only.

### Region 3: Helmholtz energy (IF97.h:2187-2588)

phi(delta, tau) = n1 ln delta + sum over i = 2..40 of n_i delta^I tau^J, delta = rho/322,
tau = 647.096/T. Coefficients at IF97.h:2187.

| Property | Formula |
|---|---|
| p | rho R T delta phi_d |
| u | R T tau phi_t |
| s | R (tau phi_t - phi) |
| h | R T (tau phi_t + delta phi_d) |
| cv | -R tau^2 phi_tt |
| cp | cv + R (delta phi_d - delta tau phi_dt)^2 / (2 delta phi_d + delta^2 phi_dd) |
| w^2 | R T [ 2 delta phi_d + delta^2 phi_dd - (delta phi_d - delta tau phi_dt)^2 / (tau^2 phi_tt) ] |
| d rho/dp at constant T | (rho/p) / (2 + delta^2 phi_dd / (delta phi_d)) |

**Density from T and p.** Two steps:

1. Start value from the algebraic sub-region equation, B3.
2. Newton's method on f(rho) = 1/rho^2 - R T phi_d / (322 p), with
   f' = -2/rho^3 - R T phi_dd / (322^2 p). Stop when |f| <= 1e-14. More than 100 steps is an error
   ("Failed to converge!").

The tolerance leaves a relative error of about 1e-9 in density, and more near the critical point. To
reproduce the original to more digits, use the same start value and the same stop rule. For example the
published point T = 650 K, p = 25.5837018 MPa has rho = 500; the DLL returns 499.9999997008225.

### Boundary between regions 2 and 3 (IF97.h:647-666)

    p23(T)/MPa = n1 + n2 T + n3 T^2
    T23(p) = n4 + sqrt((p/MPa - n5) / n3)

n1 = 348.05185628969, n2 = -1.1671859879975, n3 = 1.0192970039326e-3, n4 = 572.54459862746,
n5 = 13.918839778870.

### Region 4, the saturation line (IF97.h:2597-2716)

The standard quadratic of R7-97, coefficients at IF97.h:2597-2609. p_sat(T) is valid for
273.15 K <= T <= 647.096 K and T_sat(p) for 611.213 Pa <= p <= 22.064 MPa. Outside is an error.

Surface tension: sigma = 0.2358 k^1.256 (1 - 0.625 k) N/m, k = 1 - T/Tcrit, for 248.16 K <= T <= Tcrit.

## B3. Region 3 start values: v(p, T) (IF97.h:674-2181)

General form, with pi = p/p* and theta = T/T*:

    v = v* [ sum n_i ((pi - a)^c)^I_i ((theta - b)^d)^J_i ]^e
    sub-region n only:  v = v* exp( sum n_i (pi - a)^I_i (theta - b)^J_i )

| Sub | N | v* | p* MPa | T* K | a | b | c | d | e | Line |
|---|---|---|---|---|---|---|---|---|---|---|
| a | 30 | 0.0024 | 100 | 760 | 0.085 | 0.817 | 1 | 1 | 1 | 674 |
| b | 32 | 0.0041 | 100 | 860 | 0.280 | 0.779 | 1 | 1 | 1 | 707 |
| c | 35 | 0.0022 | 40 | 690 | 0.259 | 0.903 | 1 | 1 | 1 | 742 |
| d | 38 | 0.0029 | 40 | 690 | 0.559 | 0.939 | 1 | 1 | 4 | 780 |
| e | 29 | 0.0032 | 40 | 710 | 0.587 | 0.918 | 1 | 1 | 1 | 821 |
| f | 42 | 0.0064 | 40 | 730 | 0.587 | 0.891 | 0.5 | 1 | 4 | 853 |
| g | 38 | 0.0027 | 25 | 660 | 0.872 | 0.971 | 1 | 1 | 4 | 898 |
| h | 29 | 0.0032 | 25 | 660 | 0.898 | 0.983 | 1 | 1 | 4 | 939 |
| i | 42 | 0.0041 | 25 | 660 | 0.910 | 0.984 | 0.5 | 1 | 4 | 971 |
| j | 29 | 0.0054 | 25 | 670 | 0.875 | 0.964 | 0.5 | 1 | 4 | 1016 |
| k | 34 | 0.0077 | 25 | 680 | 0.802 | 0.935 | 1 | 1 | 1 | 1048 |
| l | 43 | 0.0026 | 24 | 650 | 0.908 | 0.989 | 1 | 1 | 4 | 1085 |
| m | 40 | 0.0028 | 23 | 650 | 1.000 | 0.997 | 1 | 0.25 | 1 | 1131 |
| n | 39 | 0.0031 | 23 | 650 | 0.976 | 0.997 | - | - | - | 1174 |
| o | 24 | 0.0034 | 23 | 650 | 0.974 | 0.996 | 0.5 | 1 | 1 | 1216 |
| p | 27 | 0.0041 | 23 | 650 | 0.972 | 0.997 | 0.5 | 1 | 1 | 1243 |
| q | 24 | 0.0022 | 23 | 650 | 0.848 | 0.983 | 1 | 1 | 4 | 1273 |
| r | 27 | 0.0054 | 23 | 650 | 0.874 | 0.982 | 1 | 1 | 1 | 1300 |
| s | 29 | 0.0022 | 21 | 640 | 0.886 | 0.990 | 1 | 1 | 4 | 1330 |
| t | 33 | 0.0088 | 20 | 650 | 0.803 | 1.020 | 1 | 1 | 1 | 1362 |
| u | 38 | 0.0026 | 23 | 650 | 0.902 | 0.988 | 1 | 1 | 1 | 1398 |
| v | 39 | 0.0031 | 23 | 650 | 0.960 | 0.995 | 1 | 1 | 1 | 1439 |
| w | 35 | 0.0039 | 23 | 650 | 0.959 | 0.995 | 1 | 1 | 4 | 1481 |
| x | 36 | 0.0049 | 23 | 650 | 0.910 | 0.988 | 1 | 1 | 1 | 1519 |
| y | 20 | 0.0031 | 22 | 650 | 0.996 | 0.994 | 1 | 1 | 4 | 1558 |
| z | 23 | 0.0038 | 22 | 650 | 0.993 | 0.994 | 1 | 1 | 4 | 1581 |

v* is in m3/kg.

**Dividing lines** (IF97.h:1878-2033): T/K = sum n_i (p/MPa)^I_i. Lines AB, OP and WX use ln(p/MPa)
instead of p. Line EF is T = 3.727888004 (p/MPa - 22.064) + 647.096.

**Choosing the sub-region.** p is in MPa. Test the lines from left to right and take the first
sub-region whose line is not below T (T <= line). The last entry is the remainder.

| Pressure range | Sequence |
|---|---|
| above 100 | error |
| (40, 100] | AB: a, else b |
| (25, 40] | CD: c, AB: d, EF: e, else f |
| (23.5, 25] | CD: c, GH: g, EF: h, IJ: i, JK: j, else k |
| (23, 23.5] | CD: c, GH: l, EF: h, IJ: i, JK: j, else k |
| (22.5, 23] | CD: c, GH: l, MN: m, EF: n, OP: o, IJ: p, JK: j, else k |
| (21.04336732, 22.5] | CD: c, QU: q, between QU and RX: near-critical table, JK: r, else k |
| (20.5, 21.04336732] | CD: c, Tsat: s, JK: r, else k |
| (19.00881189173929, 20.5] | CD: c, Tsat: s, else t |
| (16.529164252604481, 19.00881189173929] | Tsat: c, else t |
| lower | error |

Near-critical table, for QU < T <= RX:

| Pressure range | Sequence |
|---|---|
| (22.11, 22.5] | UV: u, EF: v, WX: w, RX: x |
| (22.064, 22.11] | UV: u, EF: y, WX: z, RX: x |
| <= 22.064, T <= Tsat, p > 21.93161551 | UV: u, else y |
| <= 22.064, T <= Tsat, p <= 21.93161551 | u |
| <= 22.064, T > Tsat, p > 21.90096265 | WX: z, else x |
| <= 22.064, T > Tsat, p <= 21.90096265 | x |

**On the saturation line** the caller says "liquid" or "vapour", and a sub-region on the wrong side is
replaced (IF97.h:2506-2552):

| Wanted | Chosen | Replace with |
|---|---|---|
| vapour | c | t |
| vapour | s | t if p < 20.5, else r |
| vapour | u | x if p < 21.90096265, else z |
| vapour | y | z |
| liquid | z | y if p > 21.93161551, else u |
| liquid | x | u |
| liquid | r or k | s |
| liquid | t | s if p > 19.00881189173929, else c |

Check values for all 26 equations and the lines are at IF97.h:5013-5068 and 5093-5109.

## B4. Transport properties

### Viscosity (base form at IF97.h:117-146)

With Tb = T/Tcrit, rb = rho/322:

    mu = 1e-6 Pa s * mu0 * mu1
    mu0 = 100 sqrt(Tb) / sum over i of H_i / Tb^i
    mu1 = exp( rb * sum over i, j of H_ij (1/Tb - 1)^i (rb - 1)^j )

### Thermal conductivity (IF97.h:148-196, 445-478, 2378-2404)

    k = 0.001 W/m/K * (L0 * L1 + L2)
    L0 = sqrt(Tb) / sum over i of L_i / Tb^i
    L1 = exp( rb * sum over i, j of L_ij (1/Tb - 1)^i (rb - 1)^j )

Critical enhancement L2:

1. cpb = cp / 461.51805. If cpb < 0 or cpb > 1e13, use 1e13.
2. kappa = cp/cv, mub = mu / 1e-6.
3. zeta = (22.064e6/322) * (d rho/dp at constant T).
4. zetaR(rb) = 1 / sum over i = 0..5 of A_ij rb^i. Column j is 0, 1, 2, 3 for rb <= 0.310559006,
   0.776397516, 1.242236025, 1.863354037, and 4 above. Table A is at IF97.h:189-196.
5. dchi = rb (zeta - zetaR * 1.5 Tcrit / T).
6. y = (1/0.40) * 0.13 * (dchi/0.06)^(0.630/1.239).
7. Z = 0 if y < 1.2e-7, otherwise
   Z = 2/(pi y) * { (1 - 1/kappa) atan y + y/kappa - [1 - exp(-1/(1/y + y^2/(3 rb^2)))] }.
8. L2 = 177.8514 * rb * cpb * Tb / mub * Z.

Differences between regions:

| | Regions 1, 2, 5 | Region 3 |
|---|---|---|
| pi | 3.141592654 | full precision |
| dchi <= 0 | y = 0, so L2 = 0 | no guard |
| zeta | used as computed | replaced by 1e13 if negative or above 1e13 |

The missing guard in region 3 looks dangerous but has no visible effect: a scan of 14400 states (T from
623.2 to 861 K, p from 16.6 to 100 MPa) and the saturation line gave no NaN [proven]. Add the guard
anyway. The rounded pi changes the result by about 1e-10 relative of L2.

The source also has a region 5 rule "no enhancement" that is never called (IF97.h:2747). It makes no
difference: at 1100 to 2000 K the DLL equals L0*L1 exactly because dchi is negative [proven].

Prandtl number = mu cp / k.

## B5. Region selection from T and p (IF97.h:3898-3973)

1. p outside [pmin, pmax]: error "Pressure out of range".
2. T > 2273.15 K, or T < 273.15 K: error "Temperature out of range".
3. T > 1073.15 K: region 5 if p <= 50 MPa, otherwise error.
4. T > 623.15 K: region 2 if p < p23min; else region 3 if p > p23(T), otherwise region 2.
5. T <= 623.15 K: compare p with p_sat(T). Greater gives region 1, smaller gives region 2, equal gives
   region 4, which needs a liquid or vapour choice.

A saturated property uses region 1 (liquid) or region 2 (vapour) when p <= p23min, and region 3 with
the replacement table of B3 above that.

## B6. Backward equations with pressure

### Region selection from p and h, or p and s (IF97.h:3976-4029)

Let X be h or s.

1. p outside [pmin, pmax]: error.
2. X below X(Tmin, p) from region 1, or above X(Tmax, p) from region 2 plus 1e-10: error.
3. p <= pcrit and X between the saturated values: region 4.
4. p <= p23min: region 1 below the saturated liquid, region 2 above the saturated vapour.
5. Otherwise: region 1 if X <= X(623.15 K, p); region 2 if X >= X(T23(p), p); else region 3.

Region 5 cannot be reached this way, so the upper temperature limit is 1073.15 K.

### Temperature (IF97.h:4052-4173)

    T/T* = sum n (p/p* + a)^I ( f (X/X* + b) )^J

X is h or s. The factor f is 1 except for regions 2b and 2c with s, where it is -1. There the second
factor becomes (10 - s/0.7853)^J and (2 - s/2.9251)^J.

| Equation | N | p* MPa | T* K | X* kJ | a | b | f | Line |
|---|---|---|---|---|---|---|---|---|
| 1, h | 20 | 1 | 1 | 2500 | 0 | 1 | 1 | 2775 |
| 1, s | 20 | 1 | 1 | 1 | 0 | 2 | 1 | 2798 |
| 2a, h | 34 | 1 | 1 | 2000 | 0 | -2.1 | 1 | 2843 |
| 2b, h | 38 | 1 | 1 | 2000 | -2 | -2.6 | 1 | 2880 |
| 2c, h | 23 | 1 | 1 | 2000 | 25 | -1.8 | 1 | 2921 |
| 2a, s | 46 | 1 | 1 | 2 | 0 | -2 | 1 | 2947 |
| 2b, s | 44 | 1 | 1 | 0.7853 | 0 | -10 | -1 | 2996 |
| 2c, s | 30 | 1 | 1 | 2.9251 | 0 | -2 | -1 | 3043 |
| 3a, h | 31 | 100 | 760 | 2300 | 0.240 | -0.615 | 1 | 3178 |
| 3b, h | 33 | 100 | 860 | 2800 | 0.298 | -0.720 | 1 | 3212 |
| 3a, s | 33 | 100 | 760 | 4.4 | 0.240 | -0.703 | 1 | 3248 |
| 3b, s | 28 | 100 | 860 | 5.3 | 0.760 | -0.818 | 1 | 3284 |

Choice of sub-region:

- Region 2: 2a if p <= 4 MPa. 2b if p <= 6.5467 MPa. Above that 2b if h >= h2b2c(p) or s >= 5850,
  otherwise 2c.
- Region 3: 3a if h <= h3ab(p) or s <= s_crit, otherwise 3b.
- Region 4: T_sat(p).

Curves: h2b2c(p) constants at IF97.h:3798-3819 (R7-97), h3ab(p) cubic in p at 3821-3835 (SR3-03).

**Keeping T on the right side of saturation.** The backward equations are only good to about 25 mK, so a
result can fall on the wrong side of the saturation line. When clipping is on and p < pcrit, results
from regions 1 and 3a are limited to at most T_sat - 1e-6 K and results from regions 2 and 3b to at
least T_sat + 1e-6 K. When clipping is off, or p >= pcrit, the limits are Tmax and Tmin. At exactly
p = pcrit, h = h3ab(pcrit) or s = s_crit returns Tcrit.

The CoolProp state update for (h,p) and (p,s) uses clipping. The helper functions in the next section do not.

### h from (p, s) and s from (p, h) (IF97.h:4197-4320)

CoolProp uses these when the state was set with (p,s) and h is asked, or with (h,p) and s is asked.

- Single phase: T from the backward equation without clipping, then the forward equation of the region
  found in the step above. Region 3 uses the liquid replacement table for 3a and the vapour one for 3b.
- Two phase: Q from the forward saturated values of X at T_sat, limited to 0..1. The saturated values
  of the output are not evaluated at T_sat, but at the backward temperatures T(p, X_liq) and
  T(p, X_vap). Result: (1 - Q) Y_liq + Q Y_vap (reciprocal for density).

Because of that last point the result differs slightly from asking with (p, Q) [proven]:

| p | s from (p, Q = 0.5) | s from (p, h), same state |
|---|---|---|
| 1 kPa | 4540.420119024396 | 4540.454755269421 |
| 0.1 MPa | 4330.683407421976 | 4330.701082356312 |
| 10 MPa | 4488.090279476095 | 4488.161896097162 |
| 21.9 MPa | 4428.910667997981 | 4428.786877566934 |

Matching the original requires reproducing this.

## B7. States from h and s (IF97.h:3530-3897, 4399-4760)

### Pressure

    p = p* [ sum n (h/h* + a)^I (s/s* + b)^J ]^c

| Region | N | p* MPa | h* kJ/kg | s* kJ/kg/K | a | b | c | Line |
|---|---|---|---|---|---|---|---|---|
| 1 | 19 | 100 | 3400 | 7.6 | 0.05 | 0.05 | 1 | 2821 |
| 2a | 29 | 4 | 4200 | 12 | -0.5 | -1.2 | 4 | 3076 |
| 2b | 33 | 100 | 4100 | 7.9 | -0.6 | -1.01 | 4 | 3108 |
| 2c | 31 | 100 | 3500 | 5.9 | -0.7 | -1.1 | 4 | 3144 |
| 3a | 33 | 99 | 2300 | 4.4 | -1.01 | -0.750 | 1 | 3315 |
| 3b | 35 | 16.6 | 2800 | 5.3 | -0.681 | -0.792 | -1 | 3351 |

T from (h,s) then uses T(p,h) without clipping. The CoolProp state update instead uses p(h,s) followed
by the clipped T(p,h).

Two temperature functions use the same form without the outer power:

| Function | N | T* K | h* | s* | a | b | Line |
|---|---|---|---|---|---|---|---|
| T_sat(h,s) | 36 | 550 | 2800 | 9.2 | -0.119 | -1.07 | 3530 |
| T_B23(h,s) | 25 | 900 | 3000 | 5.3 | -0.727 | -0.864 | 3502 |

### Boundary curves

| Curve | N | h* | Form of h/h* | Line |
|---|---|---|---|---|
| saturated liquid, region 1 side | 27 | 1700 | sum n (s1 - 1.09)^I (s1 + 0.366e-4)^J, s1 = s/3.8 | 3389 |
| saturated liquid, region 3a side | 19 | 1700 | same | 3419 |
| saturated vapour, 3b and 2c side | 16 | 2800 | [ sum n (s1 - 1.02)^I (s1 - 0.726)^J ]^4, s1 = s/5.9 | 3474 |
| saturated vapour, 2a and 2b side | 30 | 2800 | exp( sum n (1/s1 - 0.513)^I (s2 - 0.524)^J ), s1 = s/5.21, s2 = s/9.2 | 3441 |
| 1 to 3 boundary | 6 | 1700 | sum n (s1 - 0.884)^I (s1 - 0.864)^J, s1 = s/3.8 | 3493 |

s is in kJ/kg/K and h* in kJ/kg. h2ab(s) is a cubic in s at IF97.h:3837-3851.

The saturation curve h_sat(s) uses these four pieces with inclusive upper limits 3778.281340,
4412.02148223476, 5850 and 9155.492076509681 J/kg/K.

### Overall limits

- s outside [0, 11921.054825051103]: error.
- h above h_max(s) or below h_min(s): error "Enthalpy out of range".
- h_max: for s < 6040.48367171238, the enthalpy at 100 MPa and T(100 MPa, s). Above that, with
  sigma = s in kJ/kg/K, in kJ/kg:
  10064.5619394616 ln sigma + 194706.669580164/sigma - 467105.212810782/sigma^2 - 33817.5262587035.
- h_min: for s < 9155.492..., the straight line between the triple-point liquid and vapour. Above that,
  the enthalpy at pmin and T(pmin, s).

### Region choice

Walk s upwards. In every row except the last, a state with h < h_sat(s) is region 4, unless the dome
solver below has already shown that it is single phase.

| s range | Region otherwise |
|---|---|
| s < 3397.782955 | 1 |
| <= 3778.281340 | 1 if h < h13(s), else 3a |
| <= 4412.02148223476 | 3a |
| <= 5048.096828 | 3b |
| <= 5260.578707 | 3b if h < 2563592.004; 2c if h > 2812942.061; otherwise 3b if p2c(h,s) > p23(T_B23(h,s)), else 2c |
| <= 5850 | 2c |
| < 9155.492076509681 | 2b if h > h2ab(s), else 2a |
| above | 2a |

### Two-phase states

For s >= 5210.887825 the published T_sat(h,s) is used, then p = p_sat(T).

For lower s there is no published equation. The library solves for pressure itself
(IF97.h:4505-4664). First a cheap test: the state may be in the dome if 0 <= s < 5210.887825,
h >= h_min(s) and h < h_sat(s) + margin. The margin is 10 J/kg, or 15 J/kg for
4412.02 < s <= 5850. If the test passes:

1. Definitions at a trial pressure, using forward saturated values:
   Qh = (h - hL)/(hV - hL), Qs = (s - sL)/(sV - sL), g = Qh - Qs.
2. Use a fixed table of 96 pressures, evenly spaced in ln p, from ptrip to the largest double below
   pcrit. Pressures are limited to that interval after taking the exponential.
3. Find the first unbroken run of table points with 0 <= Qh <= 1. No such point: not in the dome.
4. Inside the run look for neighbours where g goes from > 0 to <= 0. They bracket the root.
5. If there is none, the root is at an end of the run. If g at the first point is <= 0, move the start
   outwards by 40 bisections against the neighbour outside the run, keeping 0 <= Qh <= 1, and evaluate
   g there. If g < -tol: not in the dome. Treat the end of the run the same way when g > 0 there, with
   the test g > tol.
6. tol = max(1e-8, 2e-3 J/kg / (hV - hL)).
7. If g at the start is <= 0, take the start. If g at the end is > 0, take the end. Otherwise use Brent's
   method in ln p: step tolerance 2e-15 |ln p| + 1e-14, at most 100 steps.
8. Accept if Qs lies in [-tol, 1 + tol]. Return p, T_sat(p) and Qh limited to 0..1.

If the solver says "not in the dome", the h_sat test in the region table is skipped, so the state goes to
the correct single-phase region.

## B8. How CoolProp uses the library (`src/Backends/IF97/IF97Backend.h`)

- Only `Water` or `H2O`, any letter case. Mixtures are refused.
- Input pairs: (p,T), (p,Q), (Q,T), (h,p), (p,s), (h,s), in mass or molar form. Others give "This pair of
  inputs is not yet supported". Molar inputs are divided by the molar mass 0.018015268.
- Order of input checks: quality within 0..1, then both inputs finite. After a failed update the state is
  empty.
- (p,Q) and (Q,T) use the saturation line and mark the state as two-phase, also for Q = 0 and Q = 1.
- Single-phase states report Q = -1.

**Phase from T and p.** With e = 3.3e-5:

| Condition | Phase |
|---|---|
| abs(T - Tcrit) < e/10 and abs(p - pcrit) < e Pa | critical point |
| T > Tcrit | supercritical if p > pcrit, else supercritical gas |
| T <= Tcrit, p > pcrit | supercritical liquid |
| T <= Tcrit, p > p_sat (1 + e) | liquid |
| T <= Tcrit, p < p_sat (1 - e) | gas |
| otherwise | error "Saturation pressure ... is within 3.3e-3 % of given p", unless the caller imposed a liquid or gas phase, which is then used |

For (h,p) and (p,s) the phase follows from the backward region and the position relative to pcrit, Tcrit
and T_sat.

**Outputs for a two-phase state**

| Condition | Result |
|---|---|
| abs(Q) < 1e-10 | saturated liquid value, for every property |
| abs(Q - 1) < 1e-10 | saturated vapour value, for every property |
| between | density from the mean specific volume; h, s, u linear in Q |
| between: cp, cv, speed of sound, viscosity, conductivity, Prandtl | error "... not valid in two phase region" |
| surface tension | from T |

Surface tension for a single-phase state is an error. Partial derivatives are not available. A request
such as d(h)/d(T) or isothermal compressibility fails [proven].

**Trivial values:** Ttriple 273.16 K, ptriple 611.657 Pa, Tmin 273.15 K, Tmax 1073.15 K, pmax 100 MPa,
rhocrit 322 kg/m3, gas constant 461.526 * 0.018015268 = 8.314514578968002 J/mol/K, and the acentric
factor -1 - log10(p_sat(0.7 Tcrit)/pcrit) = 0.3443682785677622. Tmax stays 1073.15 K although region 5
works to 2273.15 K with (p,T) [proven].

**Batch evaluation** (IF97Backend.h:713-1095). A separate path evaluates arrays of (p,T) or (h,p) points
with a status flag per point instead of errors. It accepts T only up to 1073.15 K, tests the dome with
the saturated h values, and returns NaN for cp and similar inside the dome.

## B9. Reference values, IF97

| T, p | rho | h | s | u |
|---|---|---|---|---|
| 300, 3e6 | 997.8529400984818 | 115331.27302143839 | 392.29479240262424 | 112324.81798237834 |
| 300, 80e6 | 1029.6742925605045 | 184142.82773425436 | 368.5638523984806 | 106448.35621252403 |
| 500, 3e6 | 831.6575410467728 | 975542.239097225 | 2580.41912005181 | 971934.9850870902 |
| 300, 3500 | 0.025321977401618168 | 2549911.45084002 | 8522.389667335794 | 2411691.59760785 |
| 700, 3500 | 0.010834049575723282 | 3335683.7537312238 | 10174.999578595989 | 3012628.189370255 |
| 700, 30e6 | 184.18016875974064 | 2631494.744844808 | 5175.40298229907 | 2468610.759006276 |
| 650, 25.5837018e6 | 499.9999997008225 | 1863430.1901784874 | 4054.272733923542 | 1812262.78654546 |
| 650, 22.2930643e6 | 200.00000326110555 | 2375123.9960011975 | 4854.38790487445 | 2263658.676318699 |
| 750, 78.3095639e6 | 499.99999993147037 | 2258688.445538798 | 4469.719056366731 | 2102069.3177174767 |
| 1500, 0.5e6 | 0.7222558599182212 | 5219768.551208338 | 9654.088753312946 | 4527493.1018175725 |
| 1500, 30e6 | 43.33482270578979 | 5167235.1400895165 | 7729.701326182762 | 4474951.24167191 |
| 2000, 30e6 | 32.11456228328856 | 6571226.038618478 | 8536.405231138058 | 5637070.382521895 |

| T, p | cp | cv | w | viscosity | conductivity |
|---|---|---|---|---|---|
| 300, 3e6 | 4173.012184067784 | 4121.201603587438 | 1507.7392096690314 | 0.0008534928095696714 | 0.6111168976215791 |
| 500, 3e6 | 4655.806822111208 | 3221.392229028302 | 1240.7133731017252 | 0.00011799634144086896 | 0.6397904231395427 |
| 300, 3500 | 1913.0016209834412 | 1441.3266189747835 | 427.92017226310486 | 9.759669465255368e-6 | 0.018562920962325563 |
| 700, 30e6 | 10350.50920823155 | 2975.538368908862 | 480.3865231697349 | 3.1919506467595446e-5 | 0.16660501787630566 |
| 650, 25.5837018e6 | 13893.571788216688 | 3191.3178732320353 | 502.00555312206717 | 5.780267000342403e-5 | 0.4138689632862336 |
| 650, 22.2930643e6 | 44657.937280588194 | 4041.180790069777 | 383.4445916928408 | 2.990065597467488e-5 | 0.269605650765494 |
| 1500, 30e6 | 2727.243172270529 | 2192.7482936648653 | 928.5480017892315 | 5.697928062056514e-5 | 0.19887328591305017 |

| h, s | p | T | Q |
|---|---|---|---|
| 90e3, 0 | 91929547.26666242 | 273.6590640015843 | -1 |
| 1500e3, 3.4e3 | 58682944.22962954 | 609.6836021475203 | -1 |
| 2100e3, 4.3e3 | 60781233.4046568 | 712.9540138424652 | -1 |
| 2600e3, 5.1e3 | 34349992.627700515 | 713.5347910868887 | -1 |
| 2800e3, 5.1e3 | 94392020.59978919 | 855.2350174692119 | -1 |
| 2800e3, 6e3 | 4793911.442032845 | 535.4306276969926 | -1 |
| 3600e3, 7e3 | 7527161.440645892 | 853.7954902166077 | -1 |
| 4100e3, 9.5e3 | 102478.89965432319 | 1047.3579109446841 | -1 |
| 1800e3, 5.3e3 | 36539.893206304594 | 346.8475497914448 | 0.6418081199735859 |
| 2000e3, 5e3 | 619123.5269730111 | - | 0.6361067481637239 |
| 2400e3, 6e3 | 502008.351818827 | 425.13733054525534 | 0.8347355315817452 |
| 2500e3, 5.5e3 | 3936334.9058746994 | 522.5579013425317 | 0.8247218453858414 |

| Quantity | Value |
|---|---|
| p_sat at 300, 500, 600, 640 K | 3536.589413013015, 2638897.7562732203, 12344314.578376628, 20265942.167297546 |
| T_sat at 0.1, 1, 10, 20 MPa | 372.75591861133773, 453.0356323914666, 584.1494879985264, 638.8959115457054 |
| sigma at 300, 500, 600 K | 0.07168596252716256, 0.03147197608259512, 0.00837561087288565 |
| rho at 21 MPa, Q = 0 and 1 | 452.10807025539674, 200.49398559627733 |
| rho at pcrit, Q = 0 and 1 | 322.5167324060686, 321.3174565229129 |
| T from (h = 500e3, p = 3e6) | 391.7985087624256 |
| T, s, rho from (h = 3000e3, p = 3e6) | 575.3733702384853, 6551.03209971725, 12.253352963813334 |
| h from (p = 3e6, s = 6.5e3) | 2970918.9643672146 |
| k at T = 647, Q = 0 and 1 | 1.2450361211334144, 1.4590020777192463 |

## B10. Suspected bugs, IF97

1. **Entropy from (h,p) in the dome differs from entropy from (p,Q)** for the same state, by up to
   0.12 J/kg/K near the critical pressure [proven, table in B6]. It is a side effect of the backward
   temperatures, larger than rounding, and would vanish if the saturated values were taken at T_sat.
   Whether to call it a bug or an approximation is a decision for the project.
2. **Tmax is reported as 1073.15 K** although (p,T) states work to 2273.15 K below 50 MPa [proven].
   Probably deliberate, because the backward equations stop there.
3. The library function that returns quality from (p, X) always answers 0 for pmin <= p < ptrip
   (IF97.h:4327). CoolProp does not use it: `Q` at 611.5 Pa and h = 1500e3 correctly returns 0.59979
   [proven]. Nothing to reproduce.

---

# Part C - Bollengier high-pressure water

## C1. Source and scope

Bollengier, Brown and Shaw, "Thermodynamics of pure liquid water", J. Chem. Phys. 151, 054501 (2019),
doi:10.1063/1.5097179. Liquid water from 240 to 500 K and up to 2300.6 MPa.

- Code: `src/Backends/Bollengier/BollengierBackend.h`, spline: `include/CoolProp/spline/TensorBSpline2D.h`
- Data: `src/Backends/Bollengier/BollengierWaterCoefficients.h`. Pressure knots at lines 49-66,
  temperature knots at 67-77, 80 x 40 coefficients at 79-615, row by row with pressure as the row.

## C2. The surface

The specific Gibbs energy G in J/kg is a tensor B-spline of pressure P in MPa and temperature T in K:

    G(P, T) = sum over i, j of c_ij B_i(P) B_j(T)

Both directions have order 6, which means degree 5. The number of coefficients in one direction is the
number of knots minus 6. The end knots are repeated 6 times: P from 0 to 2300.5999999999995, T from
238.99999999999991 to 501.0000000000002.

Evaluation (Piegl and Tiller, The NURBS Book, 2nd ed.):

1. Knot interval: the index k with knot_k <= v < knot_(k+1). The right end of the domain belongs to the
   last interval.
2. Values: Cox-de Boor triangular recurrence, algorithm A2.2.
3. Derivatives: algorithm A2.3.
4. Sum over T inside, over P outside.

A value outside the knot range or a result that is not finite is an error.

## C3. Properties

With G_P in J/kg/MPa and so on:

| Property | Formula, SI result |
|---|---|
| v | G_P * 1e-6 |
| rho | 1 / v |
| s | -G_T |
| h | G + T s |
| u | h - p v |
| cp | -T G_TT |
| cv | cp + T G_PT^2 / G_PP |
| w | sqrt( -v^2 / (G_PP 1e-12 + T (G_PT 1e-6)^2 / cp) ) |

h and s are not shifted to any reference state. At the triple point (273.16 K, 611.657 Pa)
h = 71.23178743304027 J/kg and s = 0.25817666496269376 J/kg/K.

## C4. Limits and behaviour

- Only (p,T) input. Any other pair is an error.
- 0 <= p <= 2300.5999999999995 MPa and 240 K <= T <= 500 K. p = 0 is allowed.
- States with p >= 1500 MPa and T <= 255 K are refused. The fit is not physical in part of that corner.
- Error if G_PP >= 0, if w or cv is not finite, or if cv <= 0.
- Only `Water` or `H2O`. Phase is always liquid and Q is -1.
- Molar mass 0.018015268 kg/mol, gas constant 8.31446261815324 J/mol/K, triple temperature 273.16 K.
- Not available: viscosity, conductivity, saturation, critical point, Gibbs energy as an output.

## C5. Reference values

| T, p | rho | h | s | cp | cv | w |
|---|---|---|---|---|---|---|
| 240, 1e5 | 978.9021912074293 | -148765.60841903492 | -582.2595672048145 | 5279.709038279241 | 4414.814879706626 | 1154.4854871756058 |
| 273.15, 101325 | 999.8429453490289 | 131.65097269550154 | 0.11059551762477114 | 4217.774846891053 | 4215.312821773866 | 1401.4498899905043 |
| 300, 1e5 | 996.5563894998254 | 112649.42694736081 | 393.05569703511395 | 4180.596289510455 | 4130.129072473864 | 1501.7005310007373 |
| 300, 1e8 | 1037.1787472344877 | 201446.09112712758 | 361.73910208102035 | 3979.176892068956 | 3875.1272564577007 | 1668.7209200596333 |
| 350, 5e8 | 1122.7010153454098 | 709626.0477799063 | 792.585695747214 | 3781.987834232064 | 3431.990767623548 | 2263.4448078737687 |
| 400, 1e9 | 1187.2503532397855 | 1256758.8732668918 | 1099.7922021401162 | 3666.641807096712 | 3224.92192480232 | 2723.4273931544562 |
| 260, 1.6e9 | 1342.6200218324382 | 1140831.4969497428 | -712.2656086419555 | 2709.362738658663 | 2143.771842044169 | 3277.80405466625 |
| 500, 2.2e9 | 1288.6048774486064 | 2434958.547214034 | 1571.2919154376057 | 3539.5230809737595 | 3111.871138474068 | 3402.272113876921 |

The authors' own table (Supplementary Material E), density, cp and w on a grid of 6 temperatures and
17 pressures, is reproduced in `src/Tests/CoolProp-Tests-Bollengier.cpp`, in the test "reproduces the
authors' published tables". The original matches it within 2e-5 relative. It is the best independent
test for this model.

No bug is suspected here.

---

# Details most likely to break parity

1. Use the Chebyshev fits for incompressible density and specific heat by default.
2. The incompressible reference state follows the composition.
3. Use the same Brent bracket, tolerances and step limits, including which calls fail.
4. IF97 region 3 density: same sub-region start value and the 1e-14 stop rule.
5. IF97 (h,p) and (p,s): clip T to T_sat -/+ 1e-6 K for the state, but use unclipped T for the
   entropy from (h,p) and the enthalpy from (p,s).
6. Two different values of pi in the IF97 conductivity.
7. The dome solver of B7 for (h,s) at low entropy is specific to this library.
8. IF97 region 1 signs: see the note in B2.
9. The IF97 gas constant is 8.314514578968002, while the Bollengier model uses 8.31446261815324.
