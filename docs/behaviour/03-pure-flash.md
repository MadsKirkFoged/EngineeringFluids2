# 03 - Flash calculations for pure and pseudo-pure fluids

Behaviour of CoolProp 8.1.0, written for a fresh implementation. It describes what is computed, in which
order, with which tolerances, and why. It does not describe the C++ class layout.

A "flash" finds the full state (T, p, rho, quality Q, phase) from two known properties. This document covers one
component only. Mixtures are in `08-mixtures-gerg.md`. The Helmholtz energy terms themselves are not covered here;
only the property formulas the flashes need are repeated.

Path abbreviations (relative to the source root `coolprop-8.1.0`):

| Short | Path |
|---|---|
| `FR` | `src/Backends/Helmholtz/FlashRoutines.cpp` |
| `HB` | `src/Backends/Helmholtz/HelmholtzEOSMixtureBackend.cpp` |
| `VLE` | `src/Backends/Helmholtz/VLERoutines.cpp` |
| `SOL` | `src/Solvers.cpp` |
| `NUM` | `src/CPnumerics.cpp` |
| `ANC` | `src/Backends/Helmholtz/Fluids/Ancillaries.cpp` |
| `SA` | `include/CoolProp/superancillary/superancillary.h` |
| `SAC` | `src/superancillary.cpp` |
| `MC` | `src/Backends/Helmholtz/MeltingCaloric.cpp` |
| `CDS` | `src/Backends/Helmholtz/ChebDensitySolver.cpp` |
| `CB` | `include/CoolProp/numerics/ChebyshevBernstein.h` |
| `LIB` | `src/Backends/Helmholtz/Fluids/FluidLibrary.h` (and `.cpp`) |
| `CPF` | `include/CoolProp/CoolPropFluid.h` |
| `AS` | `src/AbstractState.cpp` |

Statements marked **[checked]** were confirmed by calling the official 8.1.0 Windows DLL. Everything else comes from
reading the source.

## 1. Conventions

- SI, molar: K, Pa, mol/m3, J/mol, J/(mol K).
- `eps` = 2.220446049250313e-16. On Windows the "long double" epsilon is the same number.
- `HUGE` is the infinite/invalid marker. A value is "valid" when it is finite and not HUGE.
- `L` / `V` = saturated liquid / vapour. `c` = critical. `t` = triple. `r` = reducing.
- `X` stands for any one of h, s, u. `Y` stands for any one of rho, h, s, u.
- Lever rule for density uses specific volume: `Q = (1/rho - 1/rhoL) / (1/rhoV - 1/rhoL)`. For X: `Q = (X - XL)/(XV - XL)`.

### 1.1 Property formulas used by the flashes

With tau = Tr/T, delta = rho/rhor, a0 = ideal and ar = residual reduced Helmholtz energy, subscripts = partial derivatives:

    p = rho R T (1 + delta ar_d)
    h = R T (1 + tau (a0_t + ar_t) + delta ar_d)
    s = R (tau (a0_t + ar_t) - a0 - ar)
    u = R T tau (a0_t + ar_t)
    cv = -R tau^2 (a0_tt + ar_tt)
    g = h - T s
    dp/drho|T     = R T (1 + 2 delta ar_d + delta^2 ar_dd)
    d2p/drho2|T   = (R T / rhor)   (2 ar_d + 4 delta ar_dd + delta^2 ar_ddd)
    d3p/drho3|T   = (R T / rhor^2) (6 ar_dd + 6 delta ar_ddd + delta^2 ar_dddd)

Two-phase h, s, u: if |Q| < eps return the liquid value, if |Q-1| < eps the vapour value, otherwise
`Q XV + (1-Q) XL`. Two-phase g and a are always Q-weighted. Speed of sound is only available at Q = 0 or 1 (`HB:3668-3951`).

### 1.2 Phase codes

| Code | Name | Meaning |
|---|---|---|
| 0 | liquid | p <= pc, T <= Tc, dense |
| 1 | supercritical | p > pc, T > Tc |
| 2 | supercritical_gas | p <= pc, T > Tc |
| 3 | supercritical_liquid | p > pc, T <= Tc |
| 4 | critical_point | |
| 5 | gas | p <= pc, T <= Tc, light |
| 6 | twophase | |
| 7 | unknown | |
| 8 | not_imposed | "no phase is forced by the caller" |

"Homogeneous" means codes 0 to 5.

After most single-phase solves the phase is recomputed from the result (`HB:216`), called **relabel** below:

    p > pc : T > Tc -> supercritical, else supercritical_liquid
    p <= pc: T > Tc -> supercritical_gas; else rho > rhoc -> liquid, else gas

The guesses made during phase determination therefore rarely show in the output, but they do select solver branches.

## 2. Data each fluid supplies

Source: one JSON file per fluid in `dev/fluids/` (137 fluids). The parser must be case sensitive because keys `A` and
`a` occur together.

| Item | Where | Note |
|---|---|---|
| R, M, acentric, Tmax, pmax, pseudo-pure flag | first entry of `EOS` | |
| reducing state (T, p, rho, h, s) | `EOS[0].STATES.reducing` | |
| saturation at the lowest temperature | `EOS[0].STATES.sat_min_liquid`, `sat_min_vapor` | gives Tmin limit = Ttriple = sat_min_liquid.T and ptriple = sat_min_liquid.p (`LIB:427-429`) |
| enthalpy/entropy anchor | `EOS[0].STATES.hs_anchor` | offset for the hL and sL ancillaries |
| highest saturation state | `pressure_max_sat`, `temperature_max_sat` | pseudo-pure only |
| critical, triple liquid, triple vapour | top level `STATES` | an absent state reads as T = p = rho = -1, h = s = HUGE |
| superancillary | `EOS[0].SUPERANCILLARY` | absent only for the 6 pseudo-pure fluids: Air, R404A, R407C, R410A, R507A, SES36 |
| critical-region splines | `EOS[0].critical_region_splines` | in 64 fluids, all of which also have a superancillary, so they are not used by default |
| ancillaries | `ANCILLARIES` | rhoL, rhoV always; pS (used for both sides) or pL + pV; hL, hLV, sL, sLV optional; melting line and surface tension optional |

27 fluids have no hLV ancillary: Chlorine, Dichloroethane, DiethylEther, EthyleneOxide, HeavyWater, HydrogenChloride, MD2M,
the three n-Perfluoroalkanes (butane, pentane, hexane), Novec649, PropyleneGlycol, R1123, R1130(E), R1132(E), R1132a, R115, R1224yd(Z), R1233zd(E),
R1243zf, R1336mzz(E), R1336mzz(Z), R13I1, R245ca, R40, Tetrahydrofuran, VinylChloride. 30 fluids have a melting line.

### 2.1 Which critical point and limits are used

| Quantity | With superancillary (enabled) | Otherwise |
|---|---|---|
| Tc | `meta["Tcrittrue / K"]` | file critical T |
| pc | largest p of the p-expansion | file critical p |
| rhoc | `meta["rhocrittrue / mol/m^3"]` | file critical rho |
| Tmax_sat, pmax_sat | Tc, pc | pseudo-pure: T of `temperature_max_sat`, p of `pressure_max_sat`; pure: Tc, pc |

(`HB:1363-1428`.) These "numerical" critical points differ from the published ones in the last digits.
Water: 647.0959999999873 K, 22063999.999997754 Pa, 17873.72794440601 mol/m3 **[checked]**.
Tr and rhor always come from the file's reducing state.

### 2.2 Settings that change results

| Setting | Default | Effect |
|---|---|---|
| ENABLE_SUPERANCILLARIES | true | off = the ancillary + iterative route everywhere (exceptions: see 11.3) |
| CRITICAL_WITHIN_1UK | true | without superancillary: T within 1e-6 K of Tmax_sat counts as critical in Q,T |
| CRITICAL_SPLINES_ENABLED | true | without superancillary: splines near the critical point in Q,T |
| DONT_CHECK_PROPERTY_LIMITS | false | true skips melting-line and minimum-temperature checks |
| ENABLE_MELTING_CALORIC_HS | true | h,s flash may start from the melting line |
| HSU_D_TWOPHASE_EOS_POLISH | true | rho + h/s/u two-phase results are refined with the EOS |
| CHEBYSHEV_DENSITY_SOLVER | true | mixtures only |
| NORMALIZE_GAS_CONSTANTS | true | mixtures only use R = 8.31446261815324; one component keeps its own R |

Environment variables with the same kind of effect: `COOLPROP_DISABLE_SUPERANCILLARIES_ENTIRELY`,
`COOLPROP_DISABLE_SUPERANC_HSU_D`, `COOLPROP_DISABLE_SUPERANC_HS`, `COOLPROP_DISABLE_MELTING_CALORIC_HS`, `PXFLASH_DIRECT_EOS=0`,
`PXFLASH_INNER_NEWTON`. A new implementation does not need them; the defaults above describe the normal behaviour.

## 3. Numerical solvers

The exact stopping rule matters: many results differ from the true root by up to the tolerance, so bit-near agreement
needs the same rule. All relative-step tests are `|dx/x|` with the NEW x.

| Name | Step | Stop | Source |
|---|---|---|---|
| Newton | `-f/f'` | `\|f\| <= ftol`, or step < 1e-11 | `SOL:108` |
| Halley | `-w 2 f f' / (2 f'^2 - f f'')` | see below | `SOL:159` |
| Householder4 | `-w f (f'^2 - f f''/2) / (f'^3 - f f' f'' + f''' f^2/6)` | see below | `SOL:227` |
| Secant | usual | see below | `SOL:288` |
| Extrapolating secant | usual, may leave the valid range | see below | `SOL:429` |
| Brent | bracketed | see below | `SOL:522` |
| TOMS748 | bracketed, no derivatives | bracket width <= 2^(1-bits) relative to the smaller end | Boost |
| N-dimensional Newton | column-pivoted QR | see below | `SOL:49` |

**Halley.** w = 1. Loop: evaluate f, f', f'' at x; take the step; then return if |dx/x| < 1e-12; count; throw when the count exceeds
the limit; continue while (count < 2 or |f| > ftol). So the returned x is ONE STEP PAST the last evaluated point, and at least two
evaluations happen. If a range is defined, leaving it throws. A non-finite f or f' throws.

**Householder4.** As Halley, but a single evaluation can be enough.

**Secant.** x1 = x0, x2 = x0 + dx. Ends when |f| <= tol after more than 2 evaluations, or |change in x| < 1e-14, or (after more than 2) |change in f| < 1e-14.

**Brent** (R. P. Brent, *Algorithms for Minimization Without Derivatives*, 1973, ch. 4). Parameters: eps_m, t, maxiter. Before the loop:
evaluate f(a) and f(b); if |f(b)| < t return b; if either is NaN throw; if |f(a)| < t return a; same signs -> error "do not bracket".
Note that the x-tolerance t is used as an f-tolerance here. In the loop: `tol = 2 eps_m |b| + t`, `m = (c-b)/2`, end when |m| <= tol or f(b) = 0; extra ends when
|f(b)| < eps or |f(b)| < 2 eps |b|. Interpolated steps are accepted when `2p < 3 m q - |tol q|` OR `p < |0.5 s q|`. The 1973 algorithm uses AND.
Copy the OR for identical iterates; the root is the same within tolerance.

**TOMS748** (Alefeld, Potra, Shi, ACM TOMS 21 (1995) 327). Every caller uses the midpoint of the final bracket. Maximum 100 function evaluations unless noted.

**N-dimensional Newton.** Return if max |step| < 100 eps or max relative change < 1e-12; repeat while the root-sum-square of the residual (evaluated
before the step) exceeds the tolerance; too many iterations sets the first unknown to HUGE.

**Cubic equation** `a x^3 + b x^2 + c x + d = 0` (`NUM:84-150`). |a| < 10 eps falls back to quadratic, and |b| < 10 eps to linear.

    D = 18abcd - 4b^3 d + b^2 c^2 - 4ac^3 - 27a^2 d^2
    P = (3ac - b^2)/(3a^2),  q = (2b^3 - 9abc + 27a^2 d)/(27a^3),  shift = b/(3a)

P = 0: x = cbrt(-q) - shift. D < 0 or P > 0: one real root, found with the cosh form (P < 0, argument of acosh raised to at least 1) or
the sinh form (P > 0). Otherwise three roots `2 sqrt(-P/3) cos(theta - 2 pi k/3) - shift`, k = 0, 1, 2, `theta = acos(argument clamped to [-1, 1])/3`.

## 4. Ancillary equations

Simple curve fits of saturation properties (style of Wagner and Pruss, *J. Phys. Chem. Ref. Data* 31 (2002) 387, and most reference EOS papers). They give starting values. For pseudo-pure
fluids the pL and pV ancillaries also DEFINE the bubble and dew pressures.

With theta = 1 - T/Tr_a (Tr_a is the ancillary's own reducing temperature):

    exponential form:      y = y_r exp( k sum n_i theta^t_i ),  k = Tr_a/T if "using_tau_r", else 1
    non-exponential form:  y = y_r (1 + sum n_i theta^t_i)
    rational polynomial:   y = sum A_i T^i / sum B_i T^i        (hL, hLV, sL, sLV)

T > Tr_a gives NaN (`ANC:54`). Asking an absent ancillary throws.

Enthalpy and entropy are stored as differences: `hL_total = hL(T) + h_anchor`, `hV_total = hL_total + hLV(T)`, same for s. The anchor state is at 1.1 Tc and
0.9 rhoc. Each carries `max_abs_error`, used as an uncertainty band.

**Inverse T(y)** (`ANC:75`): Brent on [Tmin_a - 0.01, Tmax_a] with (eps, 1e-10, 100). If it fails, extrapolating secant from Tmax_a with
dx = -0.01, tolerance 1e-12, 100 iterations.

**Surface tension**: `sigma = sum a_i (1 - T/Tc_a)^n_i` in N/m. T > Tc_a is an error; no data is a "not implemented" error.

**Direct access** (`HB:707`): p from T, T from p, rho from T, T from rho with Q = 0 or 1, and surface tension from T. Other Q is an error.

## 5. Melting line

(`ANC:108-255`.) Three forms, each a list of parts with their own T range:

| Form | p(T) |
|---|---|
| Simon | `p0 + a ((T/T0)^c - 1)` |
| polynomial in Tr | `p0 (1 + sum a_i ((T/T0)^t_i - 1))` |
| polynomial in Theta | `p0 (1 + sum a_i (T/T0 - 1)^t_i)` |

Overall Tmin/pmin are those of the first part, Tmax/pmax of the last part.

- p(T): the first part whose closed T range holds T; otherwise an error.
- T(p), Simon: first part whose closed-form T satisfies T >= T0 and T <= its Tmax (any part if limits are not checked).
- T(p), polynomials: first part whose p range holds p, then Brent on its T range (eps, 1e-12, 100).
- Error text beyond the range, Water: "unable to calculate melting line T(p) for polynomial_in_Theta curve for p=...; bounds are 611.657,2.18447e+09 Pa".

**Melting check**, used by several flashes: if there is a melting line, limits are checked and p > pmin of the line, then T < Tmelt(p) - 0.001 K is an error:
"For now, we don't support T [.. K] below Tmelt(p) [.. K]". The comparison is only made for p,T style inputs; a density or enthalpy inside the solid region
is not always detected.

## 6. Superancillaries

Very accurate piecewise Chebyshev fits of psat(T), rhoL(T), rhoV(T) (the "superancillary equations" of I. H. Bell and co-workers at NIST; method: Bell and Alpert, *Int. J. Thermophys.* 42 (2021) 75 - this citation is from general knowledge, not from the source tree). They reproduce
the exact saturation solution to about 1e-12 relative, so they REPLACE the iterative saturation solver for all pure fluids.

### 6.1 Data and evaluation

Keys `jexpansions_rhoL`, `jexpansions_rhoV`, `jexpansions_p`: lists of pieces `{xmin, xmax, coef}` with T as x (`SAC:43-66`).

    s = (2T - (xmax + xmin)) / (xmax - xmin),   y = sum c_k T_k(s)      (Clenshaw recurrence, SA:306)

The piece is found by binary search (`SA:697`). Outside the total range the first or last piece is extrapolated without any error.

    Tmin_sa = xmin of the first p piece;  pmin = p(Tmin_sa);  pmax = p(end of last piece)

### 6.2 T from p

A second Chebyshev table T(ln p) is built once on first use (`SA:923-951`). Building it on demand and using it, instead of root finding on p(T), is needed to
get the same last digits:

- range ln pmin .. ln pmax; degree of each piece = degree of the p pieces;
- nodes: Chebyshev-Lobatto; node value: root of p(T) - p by the search of 6.3 with (64 bits, 100, 1e-8), end nodes fixed when within 1000 eps;
- split a piece in half when `norm(last 3 coefficients) / norm(first 3 coefficients)` is above 1e-12, at most 26 rounds.

Saturation at p: T from this table, then rhoL(T), rhoV(T). p > pmax is an error (`HB:328`). Saturation at T: T > Tc is an error (`HB:345`). There is **no lower limit** in
either direction (see 17.5).

### 6.3 Finding T from another saturation property

Each expansion is cut at its extrema into monotonic intervals. Extrema: roots of the derivative expansion, as eigenvalues of its companion (colleague) matrix, keeping
|Im| < 1e-15 and real part within [-1, 1]. For a target y, each interval whose y range contains it gives one root:
interval ends are accepted when |residual| is below the given tolerance, otherwise TOMS748 with the stated bits and count.

### 6.4 h, s, u along saturation

Built on first use (`SA:1021`, `HB:361`): for each rho piece a degree-12 Chebyshev interpolation of X(T_node, rho_sat(T_node)), same piece limits. These tables hold the reference state
that was active when they were built. A later reference-state change is handled by shifting the TARGET value, not the table. With (a1, a2) the reference-state
offsets of the ideal part (n1 + n2 tau form):

    h, u: target + R Tr (a2_table - a2_now)
    s:    target - R   (a1_table - a1_now)

A new implementation may instead rebuild the tables; results differ only at rounding level.

## 7. The common update sequence

(`HB:1587-1826`.)

1. If Q is an input it must satisfy 0 <= Q <= 1 (NaN fails): out-of-range error "Input vapor quality [Q] must be between 0 and 1, got %g" (`AS:937`).
2. Clear the old state. Convert mass-based inputs to molar with M. For one component Qmass = Q.
3. Run the flash for the pair.
4. Final checks: p finite, T finite, rho not negative ("rhomolar is less than zero"), rho finite, Q finite, phase known. A failed check is an error such as "p is not a valid number".

Supported pairs: p,T; rho,T; s,T; h,T; T,u; rho,p; h,p; p,s; p,u; rho,h; rho,s; rho,u; h,s; Q,T; p,Q; Q,s; h,Q; rho,Q.
Anything else: "This pair of inputs [..] is not yet supported". In particular s,u.

Quirks **[checked]**:

- h,T and T,u with MASS-based h or u are not converted and end in "not yet supported", although the molar versions work.
- The string interface `PropsSI` cannot build an h,Q or s,Q pair ("Input pair variable is invalid"); the state interface can.
- A pseudo-pure fluid with Qmass takes the mixture route for mass quality, with the same result.

Dedicated entry points without any flash or phase determination: rho,T direct (rejects rho < 0 and T < 0, `HB:1520`), Q,T from the superancillary (`HB:1475`), p,T with a density guess (`HB:1570`), and h,Q with a T guess (`HB:1546`).

**Starting guesses supplied by the caller** are accepted for p,Q; Q,T; p,T; rho,Q; h,Q; Q,s only. For p,T the density guess goes straight into the density solver (`FR:1803`).

## 8. Phase determination

### 8.1 From p and one other property (`HB:1844-2288`)

NaN p is an error. Three pressure regions:

**A. p > pmax_sat.** Q is set to 1e9.

| Other | Rule |
|---|---|
| T | melting check, then T > Tc -> supercritical, else supercritical_liquid |
| rho | rho < rhoc -> supercritical_gas, else supercritical_liquid |
| h, s, u | above the value at the critical point -> supercritical_gas, else supercritical_liquid |

**B. 0.9999 ptriple <= p <= pmax_sat, fluid has a superancillary.** Get Tsat, rhoL, rhoV.

- T: T < Tsat - 100 eps -> liquid (melting check first); T > Tsat + 100 eps -> gas; else error "bad input for other".
- Others: load the saturated states and compute Q by the lever rule.
  - non-finite saturated density -> error;
  - Q not finite, or |rhoV - rhoL| <= 1e-10 |rhoL| -> supercritical_gas or supercritical_liquid by comparing with the critical value;
  - Q < -1e-9 -> liquid (remember Tsat as starting T); Q > 1 + 1e-9 -> gas;
  - otherwise two-phase: T = Tsat, density by the lever rule, Q as computed (it may be slightly outside [0, 1]). The flash is finished.

**C. Same pressure range, no superancillary.** First a cheap test, then the exact one.
TL = inverse of pL(p), TV = inverse of pV(p).

| Other | gas when | liquid when |
|---|---|---|
| T | T > TV + 0.1 | T < TL - 0.1 (after melting check; without melting line T < Tmin - 0.001 is the error "For now, we don't support T [.. K] below Tmin(saturation) [.. K]") |
| rho | rho < 0.95 rhoV_anc(TV) | rho > 1.05 rhoL_anc(TL) |
| h | h > h_vap + band | h < h_liq - band, with h_liq = hL(TL) + anchor, h_vap = h_liq + hLV(TL) |
| s | as h, with s_vap using sLV(TV) | as h |
| u | from h - p/rho_anc, band x 1.5 | same |

The s-band uses the sum of both ancillary errors for the vapour side; so does h. The test is skipped when the hL or sL ancillary is missing. A value strictly between the bands is taken as surely two-phase.

If the cheap test does not decide, solve p,Q at Q = 0 (section 11.2), then compare T with the saturation temperature (100 eps) or use the lever rule with the same
+-1e-9 limits as in B. Two-phase T = Q TV + (1-Q) TL.

**D. p < 0.9999 ptriple.** T input: gas when T > max(Tmin, Ttriple); otherwise "not implemented" error "For now, we don't support p [.. Pa] below ptriple [.. Pa] when T [..] is less than Tmin [..]" (gas if limits are not
checked). Any other input: gas.

### 8.2 From T and one other property (`HB:2350-2736`)

The value must be finite. For p: melting check first.

1. T < Tc and p given with p > pc -> supercritical_liquid.
2. |T - Tc| < 10 eps (absolute): rho or p within 10 eps of critical -> critical_point; larger -> supercritical_liquid; smaller -> supercritical_gas. h, s, u -> error "T=Tcrit; invalid input for other...".
   1e-6 K away from Tc works normally **[checked]**.
3. T < Tc with superancillary. Get psat, rhoL, rhoV.
   - p: |psat/p - 1| < 1e-6 -> error "Saturation pressure [.. Pa] corresponding to T [.. K] is within 1e-4 % of given p [.. Pa]"; p < psat gas; p > psat liquid. **[checked]**: 1e-6 refused, 2e-6 accepted.
   - rho: Q <= 0 liquid; Q >= 1 gas; else two-phase with p = psat.
   - h, s, u: Q < 0 liquid; Q > 1 gas; else two-phase with p = psat and density by the lever rule.
4. T < Tc without superancillary. Cheap tests:
   - p: p < 0.98 pV gas; p > 1.02 pL liquid. Pseudo-pure: p > pL liquid, p < pV gas, between -> error "Two-phase inputs not supported for pseudo-pure for now".
   - rho: rho < 0.95 rhoV_anc gas; rho > 1.05 rhoL_anc liquid; closer cases (rho > 0.95 x 1.05 rhoL_anc or rho < 1.05 x 0.95 rhoV_anc) are also liquid when Q_anc < 0.01 and the EOS at (rho, T) has p > 1.05 pL, dp/drho > 0 and d2p/drho2 > 0.
   - h, s, u: compared with the EOS values at 0.95 rhoV_anc and 1.05 rhoL_anc.

   Undecided: full saturation solve at T (section 10), also for pseudo-pure fluids, then the rules of step 3 with p = Q pV + (1-Q) pL.
5. T > Tc: p -> supercritical if p > pc else supercritical_gas; rho -> supercritical_liquid if rho > rhoc else supercritical_gas; h, s, u by comparison with the critical value.
6. Otherwise error "For now, we don't support T [.. K] below Ttriple [.. K]". Note that T < Tc is caught by step 3 or 4, so this only appears for odd data; with a superancillary T below the triple point is not refused here.

The saturated densities found here are kept as starting values for the density solver.

## 9. Density from T and p

(`HB:3312-3559`.) Residual `(p_eos(T, rho) - p)/p`. The route depends on the phase found (or imposed). rhoLa(T) = liquid density ancillary.

### 9.1 Cubic starting value

Soave-Redlich-Kwong (Soave, *Chem. Eng. Sci.* 27 (1972) 1197), using Tr, pr and acentric factor w of the reducing state (`HB:3561`):

    m = 0.480 + 1.574 w - 0.176 w^2
    b = 0.08664034999649577 R Tr / pr
    a = 0.42748023335403414 (R Tr)^2 / pr * (1 + m (1 - sqrt(T/Tr)))^2
    A = a p/(R T)^2,  B = b p/(R T):   Z^3 - Z^2 + (A - B - B^2) Z - A B = 0,   rho = p/(Z R T)

One root: use it. Exactly one positive root: use it. Otherwise liquid-like phases take the largest density, gas-like phases (including supercritical) the smallest.
The constants are deliberately slightly off the exact SRK ones; keep them.

### 9.2 Liquid

1. Halley from rhoLa(T), tolerance 1e-8, 100. Accept if finite, dp/drho >= 0 and d2p/drho2 >= 0 (both at the last evaluated density).
2. Else Brent on [0.9, 1.3] rhoLa(T), (eps, 1e-8, 100).

### 9.3 Supercritical liquid

1. Householder4 from rhoLa(T), 1e-8, 20. Accept only if 0.99 rhoLa(T) <= rho <= 4 rhoc, |residual| < 1e-8, dp/drho > 0 and d2p/drho2 > 0.
2. Brent on [0.99 rhoLa(T), 4 rhoc], (eps, 1e-8, 100).
3. Brent on [0.99 rhoLa(T), 1.1 rhoLa(Ttriple)].
4. Walk: upper bound 5 rhor, times 1.5 up to 60 times until p_eos >= p; lower bound from there divided by 1.05 up to 400 times until p_eos < p; TOMS748 48 bits.
5. Error "solver_rho_Tp could not find a supercritical_liquid density for T=.., p=..".

### 9.4 Gas, supercritical gas, supercritical, or any call with a guess

Starting value: the guess, or 9.1; if that is negative or not finite for a gas-like phase, p/(R T).

1. Householder4 from the start, 1e-8, 20. The result must be finite and not negative.
2. Liquid with dp/drho < 0 or d2p/drho2 < 0: retry from 3 rhor, 100. Gas with dp/drho < 0 or d2p/drho2 > 0: retry from 1e-6 mol/m3, 100.
3. If the solver throws: supercritical and supercritical_gas use Brent on [1e-10, 3 rhor]; any other phase with T > Tc uses Brent on [1e-10, 5 rhor] and
   then Householder4 from 3 rhor (100); otherwise error "solver_rho_Tp was unable to find a solution for T=.., p=.., with guess value .. with error: ..".

## 10. Saturation solvers

Used when there is no superancillary (or it is switched off), and for pseudo-pure fluids in sections 8.1 C and 8.2 step 4.
Conditions solved, for liquid and vapour at the same T (Akasaka, *J. Therm. Sci. Technol.* 3 (2008) 442):

    J(delta) = delta (1 + delta ar_d)           J_L = J_V      equal pressure
    K(delta) = delta ar_d + ar + ln(delta)      K_L = K_V      equal Gibbs energy

### 10.1 Given T (`VLE:760`)

Try in order: Maxwell, Akasaka, one-dimensional search.

**Maxwell** (`VLE:937`). Newton-like steps on the two specific volumes using the equal-area rule.

Start: T > 0.9999 Tr: ancillary densities at T - 0.1 K. Else ancillaries at T, and pa = pV ancillary:

- "Terrible" guess (rhoL < 0.8 rhoc, or > 1.2 rhoLt, or rhoV > 1.2 rhoc, or < 0.8 rhoVt, limits checked): rhoL linear in T between triple liquid and critical point; rhoV = p_eos(rhoL)/(R T), or pa/(R T) if that pressure is not positive.
- If |pL/pa - 1| > 0.1: up to 6 Halley steps on rhoL for pL = pV.
- If |pV/pa - 1| > 0.1: rhoV from the density solver at pa.

Then rhoL < rhoc is replaced by 1.01 rhoc, rhoV > rhoc by 0.99 rhoc. Iterate with v = 1/rho, `al = dp/dv|T = -rho^2 dp/drho`, a = molar Helmholtz energy:

    pM = (aL - aV)/(vV - vL)
    A = 0.5 alL (alL - alV)
    B = alL (pL - pV - alV (vL - vV))
    C = alV (vL - vV)(pM - pL) + 0.5 (pL - pV)^2
    dvL = -B/(2A) + sign((alL - alV)/alV) sqrt(|B^2/(4A^2) - C/A|)
    dvV = (pL - pV + alL dvL)/alV

`sign(0)` counts as -1. If the bracket is below -10 eps, additionally multiply rhoL by 1.01 and divide rhoV by 1.01.
Error = |(pL - pV)/pL| after the step. Continue while pL < 0, or while (error > 1e-10 and fewer than 4 steps had |dv/v| < 1e-13 on either side and fewer than 6 steps increased the error). More than 30 iterations is an error.

**Akasaka** (`VLE:782`). Start: T > 0.99 Tr: ancillary densities at T - 0.1 K; else ancillaries, with rhoL recomputed by the density solver at the vapour pressure. Newton on (deltaL, deltaV):

    D = J'_V K'_L - J'_L K'_V
    dL = ((K_V - K_L) J'_V - (J_V - J_L) K'_V)/D
    dV = ((K_V - K_L) J'_L - (J_V - J_L) K'_L)/D

Step factor 1, 1/1.1, 1/1.1^2, ... above 0.1 until deltaL > 1 and 0 < deltaV < 1. Stop when sqrt(dK^2 + dJ^2) <= 1e-10; limit 100. Final |(pL-pV)/pL| above 1e-3 is an error.

**One-dimensional** (`VLE:80`). Unknown p, residual gL - gV with densities from the density solver. Secant from p with dx = 1.1 p, 1e-10, 100; else Brent on
[max(0.97 p, ptriple - 1e-6), min(1.03 p, pc + 1e-6)], (eps, 1e-8, 100).

### 10.2 Given p, h, s of one saturated phase (`VLE:166`)

Unknowns tau, deltaL, deltaV; equations J_L = J_V, K_L = K_V and the specification (p: relative; h, s: absolute, in J/mol units).

Starting T:

| Given | Start |
|---|---|
| p | inverse of the pL ancillary |
| hL | inverse of the hL ancillary |
| hV | Brent on hL + hLV over [Tmin_sat - 3, Tmax_sat + 1], (eps, 1e-10, 50); else linear between hV(Tmin) and hV(Tmax) |
| sL | within `max_abs_error` of the reducing entropy: max(0.99 Tr, Tr - 0.1); else inverse of sL on [Tmin_sat, Tmax_sat], then with 3 K more on each side, then Tmax_sat - 0.1 |
| sV | Brent on sL + sLV over [Tmin_sat - 3, Tmax_sat]; else near-critical guess or linear interpolation |

T is limited to Tc - 0.1 K. Densities from the ancillaries, then one Newton step on rhoL toward pL = pV, kept only if the result exceeds rhoV.

Newton step scaled by w (caller) times 1, 1/1.1, ... above 0.1 until tau > 1 and deltaL > deltaV. Stop when the root-sum-square residual (before the step) <= 1e-9 or
max |step| < 1e-10. More than 50 iterations is an error. A final recomputation fails when residual > 1e-8 and max |step| > 1e-9.

Fallback for given p (`VLE:125`): Brent on T for gL = gV within +-2 K of the last estimate, limited to [Ttriple + 1e-6, Tc - 1e-6], (eps, 1e-11, 100).

### 10.3 Given the density of one saturated phase (`VLE:607`)

Unknowns tau and the other delta. Start: inverse density ancillary, and the other density ancillary at that T. Newton with factor w; if delta or tau would become <= 0,
w = 0.5 * (value/step). Stop at residual <= 1e-9; the caller sets the iteration limit; final |(pL-pV)/pL| > 1e-3 is an error.

## 11. Flashes with quality

### 11.1 Q,T (`FR:1184-1274`)

- **Superancillary:** T > Tc is an error ("Temperature to QT_flash [.. K] may not be above the numerical critical point .."). p, rhoL, rhoV from the tables; rho by the lever rule; phase two-phase, also at Q = 0 and 1.
- **Pure, no superancillary:** |T - Tmax_sat| < 1e-6 (or 1e-12 if CRITICAL_WITHIN_1UK is off) -> critical densities. T outside [Tmin_sat - 0.1, Tmax_sat] -> error. Splines if T > their T_min (11.4). Else the Maxwell solver of 10.1 alone; its fallbacks are not tried here. p = (pL + pV)/2, density by the lever rule.
- **Pseudo-pure:** (tests on Q use eps) Q = 0: p = pL ancillary, liquid density from the density solver; Q = 1: p = pV ancillary, vapour density. Only that one saturated phase is filled. Other Q: error "For pseudo-pure fluid, quality must be equal to 0 or 1...".

### 11.2 p,Q (`FR:1490-1601`)

- **Superancillary:** p > pmax is an error; T from 6.2, densities at T.
- **Pseudo-pure:** TL = inverse pL(p), TV = inverse pV(p), a density solve at each; T = Q TV + (1-Q) TL; rho by the lever rule. All Q allowed. The two saturated states have different T (temperature glide).
- **Pure, no superancillary:** T = T of the liquid, p Q-weighted. |p/pmax_sat - 1| <= 1e-10 -> critical point. p outside [0.999999 pmin_sat, 1.000001 pmax_sat] -> error. Section 10.2 with w = 1.0, 0.6, 0.2, then the 1-D fallback.

### 11.3 rho,Q; h,Q; s,Q (`FR:820-1182`)

Q counts as 0 or 1 within 1e-10.

**Superancillary route** (pure fluid, Q is 0 or 1; it is taken even when ENABLE_SUPERANCILLARIES is off): all T with Y_sat(T) = target (64 bits, 100, 1e-10), sorted, duplicates within 1e-6 K removed.

| Roots | Result |
|---|---|
| 0 | out-of-range error |
| 1 | Q,T flash at that T |
| 2 or more | "multiple solutions" error listing the temperatures |

Multiple roots are normal: Water rho = 999.9 kg/m3, Q = 0 gives 275.391 K and 278.942 K; saturated vapour enthalpy has a maximum, so h,Q = 1 is refused over most of the range (Water h = 47519.36 J/mol: 350 K and 609.845 K). Retrograde vapour entropy can even give three (R115 s = 214.477: 211.025, 250 and 350.36 K). **[checked]** With a T guess, the monotonic interval that contains both the guess and the target is
chosen (ties: nearest midpoint); none -> error. A T guess without superancillary is "not implemented".

**Other cases:**

- s,Q within 0.001 J/(mol K) of the reducing entropy returns the critical point; this test comes first, before the superancillary route.
- rho,Q: rho >= rhoc + 1e-12 with Q > 1e-12 -> out of range. Else Brent on Q_flash(T) density over [Tmin + 0.1, Tc - 0.1], (eps, 1e-10, 100).
- With superancillaries switched off, h,Q = 1 failed for all four pure fluids tried (Water and R115 "p is not a valid number", R40 "The saturation properties are needed..", HeavyWater "matrix is singular") **[checked]**, so there is no working reference for that route.
- h,Q: |Q - 1| > 1e-10 -> error "non-unity quality not currently allowed for HQ_flash" (tested BEFORE the superancillary route, so h,Q=0 never works). Else section 10.2 with hV.
- s,Q: Q = 0 or 1: section 10.2. Other Q: error "non-zero or 1 quality not currently allowed for QS_flash".

### 11.4 Critical-region splines (`CPF:61-125`)

T as a cubic in density for each side: `cL0 rho^3 + cL1 rho^2 + cL2 rho + cL3 = T` and the same with cV. Accept the root in (rhoc, rho_max) for liquid and (rho_min, rhoc) for vapour; exactly one must qualify. Pressure is the mean of the two EOS pressures.

## 12. p with another property

### 12.1 p,T (`FR:563-627`)

1. T and p both within 1e-10 relative of the critical point: return it exactly (phase 4). The density solve is ill-conditioned there.
2. Phase, unless imposed: if T < 0.9 Ttriple + 0.1 Tmax_sat use 8.1 (isotherms are too steep for 8.2), else 8.2. A two-phase answer is an error.
3. Density from section 9. Report the INPUT p, not the EOS pressure. Q = -1. The phase is the one found in step 2 (no relabel).

There is no check against Tmax or pmax at this level **[checked: R134a at 5000 K is accepted]**; the string interface may add its own.

### 12.2 rho,p (`FR:696-797`)

Phase by 8.1; a two-phase result is final. An imposed phase is ignored. Otherwise solve T at fixed rho, residual (p_eos - p)/p.

Start: liquid -> saturation T (or TL ancillary); supercritical_liquid -> 1.1 Tc; else the Peng-Robinson temperature:

    k = 0.37464 + 1.54226 w - 0.26992 w^2,  a = 0.457235 R^2 Tc^2/pc,  b = 0.077796 R Tc/pc
    v = 1/rho,  den = v^2 + 2 b v - b^2
    A = R Tc/(v - b) - a k^2/den,   B = 2 a k (1 + k)/den,   C = -a (1 + k)^2/den - p
    sqrt(T/Tc) = (-B + sqrt(B^2 - 4AC))/(2A)

A non-finite start is an error. Halley (1e-10, 100); accept when 0 < T <= 1.5 Tmax and |residual| < 1e-7. Else TOMS748 (30 bits) on [Tmin, 1.5 Tmax]; no sign change -> error.
T > 1.5 Tmax -> out-of-range error "DP yielded T > 1.5Tmax ..". Q = -1, relabel.

### 12.3 p with h, s or u (`FR:3176-3814`)

Phase by 8.1; two-phase is final. Bracket for T:

| Phase | Tlo | Thi |
|---|---|---|
| gas, p < ptriple | max(Tmin, Ttriple) | 1.5 Tmax |
| gas | Tsat (superancillary), or solved TV, or TV ancillary - 0.01 | 1.5 Tmax |
| liquid | Tmelt(p) - 0.001 if p is above the melting line's pmin, else Tmin - 0.001 | Tsat, or solved TL, or TL ancillary + 0.01 |
| supercritical (all) | as liquid | 1.5 Tmax |

Residual X(T, p) - target, with the density solved at each T. For liquid and gas the phase is imposed during the solve and cleared on every exit.
Density inside the residual: the first two evaluations, any evaluation after a density change above 5 %, and all evaluations at p > pc use the full p,T flash. The rest start from the last density and
run a Householder iteration (15 steps, |p_eos - p| < 1e-12 p or relative step < 1e-12); dp/drho <= 0 falls back to the guessed density solve. This only affects the last digits and speed; at p > pc a carried density could jump to a wrong branch.

1. Evaluate both ends. Opposite signs: TOMS748, 30 bits, 100; evaluate at the midpoint. Relative T tolerance is therefore 9.3e-10 - round trips agree to about 1e-9, not to rounding.
2. Same signs: Halley from the end with the smaller |residual| (1e-12, 100); T must stay in the bracket and the phase must match.
3. If that fails and p > pc: TOMS748 on [Tlo, 1.05 Tc] if the sign changes, else 2-D Newton in (T, rho) from (Tlo, rho(Tlo)), 1e-12, 20.
   If 0.95 pc < p <= pc: 2-D Newton from the better end, phase must match. Accept with p and X (scaled by max(|X|, 1)) within 1e-6.
4. Else error: "unable to solve 1phase PY flash with Tmin=.., Tmax=.. due to error: ..", with "is above the maximum value of" or "is below the minimum value of" when that is the reason.

Q = -1, relabel.

## 13. T with another property

(`FR:4263-4679`.)

1. Phase by 8.2. If the phase is imposed: T > Tc nothing more; T < Tc liquid, gas, supercritical_liquid accepted as they are; two-phase uses the saturated states and lever rule; other phases -> error "Temperature specified is not the imposed phase region.".
2. Two-phase: finished.
3. rho: evaluate p directly. h, s, u: solve for density as below, then evaluate p.
4. Q = -1; relabel unless the phase was imposed.

For imposed two-phase with a value outside the dome, Q is set to -1 (or 1) and the state is not completed.

**Density at fixed T for h, s, u** (`FR:3983-4261`). Entropy contains -R ln(rho), so it is solved on ln(rho); h and u on rho.

- T > Tc: evaluate the value yc at rhoc and y0 at 1e-10 mol/m3. Target between: Brent (s: 1e-12 on ln rho; h, u: 1e-9 on rho; 100). Target beyond yc: multiply the upper density by 1.1 until it brackets (about 31 times, then error "Even by increasing rhoc, not able to bound input.."), then Brent.
  Otherwise error "input .. is not in range ..".
- Liquid or supercritical liquid: start by linear interpolation in the property between the triple-point liquid density and rhoL(T). Halley 1e-8, 100; else secant with dx = 1e-4 rho, 1e-12, 100.
- Gas: Halley 1e-8, 100, from 0.5 (1e-14 + rhoV) for h, u, or from ln sqrt(1e-14 rhoV) for s; else Brent on [1e-14, rhoV], 1e-12, 100; else an error with an EMPTY message.

h(rho) and u(rho) at fixed T have a minimum, so h,T and T,u can have two solutions. CoolProp returns whichever branch the rules above reach.
Compressed-liquid h,T inputs often come back as a different, two-phase or gas, state **[checked]**; a round-trip test on h,T must allow for this. Near-ideal supercritical states can fail with "not in range" because h(1e-10) and h(rho) differ less than rounding.

## 14. rho with h, s or u

(`FR:2045-2867`.) The hardest pair: the lowest-temperature solution is not always the wanted one.

### 14.1 Pure fluids with superancillary

1. Find all T where rho equals rhoL(T) or rhoV(T) (48 bits, 100, 1e-13), sorted.
2. Cut temperature into intervals at: Tmin_sa, those roots, Tc, 1.5 Tmax. Skip intervals narrower than 1e-10 K.
3. From low T upward, decide at the interval midpoint whether (rho, T) lies inside the dome (T < Tc and rhoV < rho < rhoL) and solve:
   - **single phase**: X(rho, T) = target on the interval;
   - **two-phase**: Q from X minus Q from rho = 0, using the tables of 6.4, on the interval but at most to Tc - max(1e-6, 1e-9 Tc).

   An end with |residual| < 1e-12 is taken directly; no sign change means no solution here; else TOMS748, 44 bits.
4. Two-phase polish: secant on T with the residual evaluated from the EOS, second point T (1 + 1e-7) (inside the interval), at most 4 iterations, stop at |residual| < 1e-12 or |dT| <= 1e-13 T. Require -1e-8 <= Q <= 1 + 1e-8, clamp to [0, 1], finish with the Q,T flash.
5. Accept the first interval whose state reproduces rho within 1e-7 relative and X within 1e-6 |X| + 1e-3. Single-phase results must not lie inside the dome. Then p from the EOS, relabel.
6. None accepted: section 14.2.

### 14.2 Fallback, and pseudo-pure fluids

(a) If 0 < rho < 2 rhoc and the target is above X(Tc, rho): TOMS748 (44 bits) on [Tc, 1.5 Tmax], same acceptance.

(b) rhoVt <= rho <= rhoLt:
  - "solid" test: a line in 1/rho between the triple-point liquid and vapour values; a target below it is an error "Other input [..] is solid".
  - Saturation T at rho by 10.3 (liquid if rho > rhoc, else vapour), w = 1 and 200 iterations; 7 tries, each halving w and doubling the limit.
  - Target above the saturated value: single phase. Halley from the middle of [Tsat, 1.5 Tmax], 1e-10, 100; else Brent (eps, 1e-12, 100).
  - Else two-phase: Brent on Q_X - Q_rho over [Tmin_sat, Tmax_sat - 0.01] (both also less 1e-13), (eps, 1e-12), 20 iterations, then the Q,T flash.

(c) rho < rhoVt: target must exceed X(T of triple vapour, rho), else error "D < DLtriple ..". Halley from the middle of [Tt, 1.5 Tmax] (tolerance eps), else Brent.

(d) rho > rhoLt: target above X(Ttriple, rho): as (c), liquid. Otherwise allowed only with a melting line: the lower limit is the lowest melting temperature (scan of 100 logarithmic pressure steps, then 200 linear steps around the best).
A target below the value there (margin 1e-8 |X| + 1e-10) is an error "D+X below melting line"; else Halley/Brent between that temperature and Ttriple.

T must end in [Tmin, Tmax]. Q is reported as 10000 for single-phase results of 14.1 and 14.2 (a), (b); do not rely on Q as a phase flag.

## 15. h and s together

(`FR:4681-5520`.)

### 15.1 Pure fluids with superancillary

**Step 0 - two-phase screen.** f(T) = Q from h minus Q from s, from the tables. 40 equal steps between Tmin + 0.001 and Tc - max(0.5, 0.001 Tc); each sign change solved with TOMS748 (40 bits, 60). Any root with 1e-6 < Q < 1 - 1e-6 starts the two-phase solve:
Brent on the EOS-based difference, same limits as 14.2 (b), 20 iterations, then the Q,T flash. Accept when |dh| <= 1e-6 |h| + 1e-3 and |ds| <= 1e-6 |s| + 1e-5.

**Step 1 - single phase.** Try four starting states in turn and correct each with the solver below. A result counts when it passes the acceptance test and is not inside the dome.

| Leg | Starting state |
|---|---|
| 1 Saturation | temperatures where the saturated s equals the target (48 bits, 100, 1e-12), up to Tcap = Tc - max(1e-4, 1e-6 Tc); choose the one with the nearest h. If the only roots are above Tcap, skip this leg. No root and s > sL(Tcap): rho = 1e-4 rhoc and T from h (30 bits, 60). Otherwise saturated liquid at Tmin + 0.001 |
| 2 Isentrope | T = Tmax; rho from s on [1e-6, 6] rhoc, upper limit doubled up to 12 times (40 bits, 80); no bracket: nearer end |
| 3 Departure | ideal-gas state first: T from h_ideal at rhor on [0.3 Tmin, 3 Tmax], rho from s on [1e-8, 50] rhor; then the residual part is switched on in N = 1, 2, 4 ... 256 steps |
| 4 Melting line | point on the melting line with the same h (15.3); lower T limit = 0.999 x lowest melting temperature |

**Corrector.** The target (h, s) is approached along a straight chord in N = 1, 2, 4 ... 128 steps. Each step is a Newton solve in (T, ln rho), at most 40 iterations, residuals scaled h/(R Tc) and s/R. T limits 0.98 Tmin and 1.5 Tmax.
Norm < 1e-11 is converged; the best point is accepted if its norm < 1e-8. |determinant| < 1e-300 stops. A step is halved while T leaves the limits or |change in ln rho| > 2, and then up to 8 more times until dp/drho > 0.

**Acceptance test.** T in [Tmin (1 - 1e-6), Tmax (1 + 1e-6)], |dh| <= 1e-6 R Tc, |ds| <= 1e-6 R, cv > 0, dp/drho > 0.

**Step 2.** Nothing found and step 0 found no two-phase root: try the two-phase solve anyway. Then 15.4.

### 15.2 Pseudo-pure fluids

Legs 2, 3, 4 of step 1, WITHOUT the check "not inside the dome", because no saturation table exists. This is wrong for two-phase inputs; see 17.1. Then 15.4.

### 15.3 Melting line in terms of h (`MC`)

For each melting-line part, T, rho, h and s along the line are fitted in ln p with degree-8 Chebyshev pieces, tolerance 1e-10, two splitting rounds. The h fit is inverted for the target h. It only supplies a starting point, so another method with a similar start gives the same final result.

### 15.4 Last fallback (`FR:5421-5519`)

Residual h(T, s) - h, each evaluation being an s,T flash. Lower limit from Ttriple upward in 0.5 K steps until it can be evaluated, upper limit from 1.01 Tmax downward in 0.1 K steps. Same sign at both ends and smaller at the upper end: error "HS inputs correspond to temperature above maximum temperature of EOS".
Scan 50 equal intervals for a sign change, TOMS748 (30 bits, 100); else Brent (eps, 1e-10, 100).

## 16. Chebyshev all-roots density solver

(`CDS`, `CB`, `HB:3067-3235`.) It finds ALL densities at (T, p) and picks the stable one. **It is never used for a pure p,T flash**, only for mixtures and through the mixture density routine. It is described here so the mixture work can use it.

Solve `G(delta) = delta Z(tau, delta) - t = 0`, `t = p/(rhor R T)`.

- Each residual term is split into a tau factor and a delta factor. Terms with the same delta factor phi are grouped. `delta phi'(delta)` is fitted once per group with degree-16 Chebyshev pieces on [0, 4]; pieces are halved while the last two coefficients times the group's largest factor exceed the 1e-6 budget, minimum width 1e-3, at most 4096 pieces. At run time G on each piece is a weighted sum of coefficient lists (degree 17).
- Non-analytic critical terms do not separate and use 2-D tables (16 x 16), refined toward tau = 1 and delta = 1.
- Some term types are declined (association, cubic, and two special fluid forms); the ordinary solver is then used. Also declined: T < max(60 K, 0.3 x largest Tr), and tau above 1.02 x largest mixture Tr / that temperature.
- Roots: convert to Bernstein form, isolate by sign changes (Descartes) and halving, refine by bracketed Newton (1e-12, 100). A certified error margin decides whether an answer may be used; else "no answer" and the ordinary solver runs.
- Choice: vapour branch = up to the first local maximum of delta Z, liquid branch = beyond the last local minimum. Of the mechanically stable roots, take the lowest `ln delta + ar + t/delta`. Final Newton polish on the exact EOS, step <= 2 eps delta, 30 iterations, accepted when dG/ddelta > 0 and |G| <= 1e-10 of its scale.

An exact copy of the tables is not needed: the final polish uses the EOS, so any solver that finds all roots and applies the same choice gives the same density.

## 17. Proven defects

Each was shown by running the official 8.1.0 DLL. State the choice (fix or reproduce) in the C# code where it applies.

### 17.1 h,s of a two-phase pseudo-pure state returns a negative pressure

`FR:5376-5413`. The single-phase search has no dome check for pseudo-pure fluids, so it accepts a metastable liquid.
Input: state p = pL(280 K), Q = 0.3; feed its h and s back.

| Fluid | Expected T | Returned T | Returned p |
|---|---|---|---|
| R404A (h = 25136.6999, s = 117.645445 molar) | about 280.15 K | 307.11 K | -1.823 MPa |
| R507A | about 280 K | 306.39 K | -1.73 MPa |
| R407C | about 280 K | 314.37 K | -3.13 MPa |
| SES36 | about 280 K | 327.0 K | -3.44 MPa |

R410A and Air returned the right state in this test. Fix: reject p <= 0 and states inside the dome.

### 17.2 rho,p near saturated liquid at very low pressure gives the wrong temperature

`HB:2012` and the matching test in branch C of 8.1. The limit "liquid when Q < -1e-9" is absolute, but for a dense liquid with a very thin vapour Q is about -(d rho/rho)(rhoV/rhoL). When rhoV/rhoL is tiny, a clearly compressed liquid has |Q| < 1e-9 and is
returned as saturated.

| Fluid | True state | rho, mol/m3 | Returned |
|---|---|---|---|
| n-Dodecane | 274.78853 K, 2.5070704 Pa | 4479.70844231866 | 276.65377 K, Q = -4.46e-10, h = -91885.6 (true -92567.0) |
| EthylBenzene | 200 K, 1 Pa | 8934.386715619938 | 214.02 K |
| Methanol | 191.814 K, 2.897 Pa | (same T, p) | 194.205 K |

h,p on the same states is correct. Fix: compare rho with rhoL and rhoV relatively.

### 17.3 rho,Q never works for pseudo-pure fluids

`FR:805-811, 896-898, 1252-1261`. The Q,T flash fills only one saturated phase; the caller then reads the other. Air, R410A, R404A, R407C: "p is not a valid number" (Q = 0) or "do not bracket" (Q = 1). R507A and SES36: density solver errors.

### 17.4 rho with h, s or u never works for two-phase pseudo-pure states

`FR:2059-2081`, same cause: each trial fills only the liquid state. Repairing that alone is not enough, because the last step asks for Q,T with 0 < Q < 1, which 11.1 refuses for these fluids. Observed: "do not bracket" for five fluids; SES36 "Brent's method reached maximum number of steps of 20", also for some single-phase vapour states (T = 229.295 K, p = 2033.6 Pa and T = 256.75 K, p = 9956.9 Pa).

### 17.5 Q,T and p,Q have no lower limit with superancillaries

`FR:1190-1209, 1494-1514`. The tables are extrapolated silently.

| Call | Result |
|---|---|
| p(T = 270 K, Q = 0), Water | 484.69 Pa |
| p(0.8 Ttriple, Q = 0), CarbonDioxide | 48974 Pa |
| p(0.8 Ttriple, Q = 0), n-Propane | -1.09e-6 Pa |
| p(200 K, Q = 0), Water | error "rhomolar is less than zero" |

With superancillaries off the same Water call gives a range error, [273.06, 647.096] K. Mild extrapolation may be wanted by users (CoolProp has always allowed 0.1 K), but a negative pressure is wrong.

### 17.6 rho,s can return a state with negative cv

`FR:2453-2476`. The lowest-T interval is accepted without a stability or melting check. Helium rho = 96894.37646845757, s = 24.562641304526206 (from T = 163.83136 K, p = 9.786e8 Pa) returns T = 2.35429 K, p = 9.19e7 Pa, cv = -229.9 J/(mol K). Fix: require cv > 0 and dp/drho > 0, then try the next interval.

### 17.7 h,Q and s,Q for pseudo-pure fluids

h,Q fails for the fluids tried (Air: "did not converge after 50 iterations"; R410A: "p is not a valid number"; R404A: "The saturation properties are needed.."). s,Q uses the equal-Gibbs solver while Q,T uses the ancillary pressures, so they disagree: sV of R404A at 280 K returns 277.40 K; sV of Air at 100 K returns 97.68 K.

The same mixture of two saturation definitions shows in T,rho: two-phase Air gives p = 649887 Pa where p,Q uses 663129 Pa; SES36 at 280 K 22477 against 34404 Pa.

### 17.8 Interface gaps

Mass-based h,T and T,u, and h,Q / s,Q through the string interface (section 7).

## 18. Suspected, not proven

| Where | What | How to test |
|---|---|---|
| `SOL:589` | Brent accepts interpolation with OR instead of AND; may cost iterations, not accuracy | count evaluations with both rules on the residuals of section 9 |
| `VLE:916` | the "step is tiny" exit compares the step with itself, so it never acts | read; force a case where the residual stalls just above 1e-10 and see 100 iterations |
| `VLE:422` | the ln(delta) form of one derivative has "+1" once too often; that form is never switched on | finite-difference check |
| `SA:523, 539` | the derivative's last non-zero coefficient is dropped when trailing coefficients are exactly zero, and the matrix is not balanced; an extremum might be missed | compare extrema with a dense scan for all 131 fluids |
| `FR:850` | rho,Q, h,Q and s,Q ignore ENABLE_SUPERANCILLARIES = false | switch it off and compare with the iterative answer to the last digits |
| `HB:2016` against `2073`, `HB:2422` against `2435` | the marker Q = -1000/+1000 has opposite signs for the same phase in two branches; no effect seen | print Q straight after phase determination |

## 19. Reference values for tests

Water, molar units, produced by the 8.1.0 DLL:

| Input | Output |
|---|---|
| T = 373.15 K, Q = 0 | p = 101417.9966600156 |
| p = 101325, Q = 0 | T = 373.12429584766636 |
| T = 400, Q = 0 | p = 245769.3455657737, rho = 52038.41760182553 |
| same, superancillaries off | p = 245769.3455742288, rho = 52038.41760182588 |
| that rho with T = 400 | p = 245769.34556853835, Q = -1, liquid |
| p = 1e6, Q = 0 | T = 453.02800788167445 |
| T = 647, Q = 0 | p = 22038405.726921394 |
| p = 101325, T = 272 | melting error |
| p = 1e8, T = 265 | supercritical_liquid (3) |
| p = 100, T = 260 | error, p below ptriple |
| p = 100, T = 280 | gas |
| critical T and p | critical_point (4) |
| critical T and rho | gas (5) |

Round-trip test done: 13 fluids, about 60 random p,T points each, back through rho,T; s,T; rho,p; h,p; s,p; u,p; rho,h; rho,s; rho,u; h,s. All agreed within 1e-6 except the cases of section 17 and one R410A rho,h point (T = 217.09 K, p = 2.70e7 Pa, "Secant reached maximum number of iterations").

## 20. Accuracy to expect

The last column is a recommendation based on the tolerances, not a measured limit.

| Path | Tolerance in the original | Sensible comparison limit |
|---|---|---|
| Q,T with superancillary | direct evaluation | 1e-13 relative |
| p,Q with superancillary | table of T(ln p), 1e-12 | 1e-11 |
| p,T density | 1e-8 on p, but the last step is applied, so usually near rounding | 1e-10, looser near critical |
| p with h, s, u | 30 bits on T | 2e-9 on T |
| rho with h, s, u | 44 bits on T | 1e-11 on T |
| h,s | 1e-11, worst 1e-8 scaled | 1e-8 |
| T with h, s, u | 1e-8 absolute residual (Halley), 1e-9 on rho (Brent) | 1e-8 |

Solving more tightly than the original is safe: its answer then differs only within these limits.

## 21. Not covered

- Mixture flashes, stability analysis, phase envelopes (see 08).
- The mass-quality iteration body for mixtures, conversion tables of the Chebyshev-Bernstein step, and the superancillaries of the cubic equations of state.
- Not exercised against the DLL: imposed phases, caller-supplied guesses, and the non-default settings other than ENABLE_SUPERANCILLARIES.
