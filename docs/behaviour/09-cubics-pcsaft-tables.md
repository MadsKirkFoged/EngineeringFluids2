# 09 - Cubic equations, PC-SAFT and table methods

Behaviour specification for a fresh C# implementation of CoolProp 8.1.0. It says what the original computes and why, not how its code is organised.

- Paths are relative to the source root `coolprop-8.1.0`. `path:line` marks where a statement can be checked.
- Short names: `CB` = `src/Backends/Cubics/CubicBackend`, `GC` = `src/Backends/Cubics/GeneralizedCubic`, `PC` = `src/Backends/PCSAFT/PCSAFTBackend.cpp`, `TAB` = `src/Backends/Tabular/TabularBackends`, `SVD` = `src/Backends/SVDSBTL/SVDSBTLBackend.cpp`, `PRE` = `src/SBTL/SurfacePresets.cpp`.
- Units are SI and molar unless stated. ln is the natural logarithm. eps is the double spacing at 1 (2.220446049250313e-16).
- "Verified" means a number was checked against the original DLL with the probe described in section 6.

Contents: 1 shared numerics, 2 cubics, 3 PC-SAFT, 4 TTSE and BICUBIC tables, 5 SVDSBTL, 6 reference values, 7 suspected bugs, 8 choices for the C# version.

---

## 1. Shared numerical tools

These solvers decide the last digits of a result, so their stopping rules matter.

| Tool | Behaviour | Source |
|---|---|---|
| Closed-form cubic | See 1.1 | `src/CPnumerics.cpp:84` |
| Secant | x1=x0, x2=x0+dx, then secant steps. Runs while iteration count <= 2 or \|f\| > tol. Returns the current x if \|x2-x1\| < 1e-14, or (from the third evaluation) if \|f2-f1\| < 1e-14. Otherwise it returns the point *after* the last evaluated one. More than maxiter evaluations: SolutionError. Non-finite f: ValueError | `src/Solvers.cpp:288` |
| BoundedSecant | Same idea, at least three evaluations. A step outside [xmin, xmax] is replaced by half the distance from x2 to the violated bound. No small-step exit. Returns the point after the last evaluated one | `src/Solvers.cpp:373` |
| Brent | Brent (1973) ALGOL version. Exits first if \|f(b)\| < t (b wins), then if \|f(a)\| < t. Same sign at both ends: ValueError. Loop tolerance 2·macheps·\|b\|+t. Extra exits: \|f(b)\| < macheps, and \|f(b)\| < 2·macheps·\|b\| | `src/Solvers.cpp:522` |
| TOMS 748 | Alefeld, Potra and Shi (1995), the Boost implementation; bits and iteration limits are given where it is used | - |
| 4-point cubic | Lagrange polynomial through four points, and its analytic first derivative | `include/CoolProp/numerics/numerics.h` |

### 1.1 Closed-form cubic a x³ + b x² + c x + d = 0

1. If |a| < 10 eps (absolute, not scaled): if also |b| < 10 eps the answer is x0 = -d/c, N=1. Otherwise the quadratic formula, "+" root first, N=2 (roots may be NaN).
2. Discriminant D = 18abcd - 4b³d + b²c² - 4ac³ - 27a²d². Depressed form t³+pt+q with p=(3ac-b²)/(3a²), q=(2b³-9abc+27a²d)/(27a³), shift s=b/(3a).
3. Any non-finite p, q, s or a NaN D: N=3 and three NaN roots.
4. p = 0: N=1, x = cbrt(-q) - s.
5. D < 0 or p > 0: N=1. For p<0, t = -2 sgn(q) sqrt(-p/3) cosh(acosh(max(1, -3|q|/(2p)·sqrt(-3/p)))/3). For p>0, t = -2 sqrt(p/3) sinh(asinh(3q/(2p)·sqrt(3/p))/3).
6. Otherwise N=3: t_k = 2 sqrt(-p/3) cos(theta - 2 pi k/3), k=0,1,2, with theta = acos(clamp(3q/(2p)·sqrt(-3/p), -1, 1))/3.
7. For N=1 all three outputs hold the same root.

---

## 2. Cubic equations (SRK, PR, VTPR)

### 2.1 Published basis

The source names the methods but not always the paper. Entries marked * are the usual citations for a named method, added here and not taken from the source.

| Topic | Reference |
|---|---|
| Cubic written as a Helmholtz energy, all derivatives | Bell and Jäger, J. Res. NIST 121 (2016) |
| SRK alpha | Soave (1972) |
| PR | Peng and Robinson (1976)* |
| Three-parameter alphas | Mathias and Copeman (1983)*; Twu et al. (1991)* |
| Volume translation | Péneloux et al. (1982)*; linear mixing: Privat, Jaubert, Le Guennec, Fluid Phase Equilib. 427 (2016) 414 |
| Saturation superancillary | Bell and Deiters, Ind. Eng. Chem. Res. (2021) |
| Mixture PT flash | Michelsen (1982) parts I and II; Michelsen and Mollerup (2007) |

### 2.2 Constants (`src/Backends/Cubics/CubicConstants.h:15-42`)

| | SRK | PR |
|---|---|---|
| Delta1, Delta2 | 1, 0 | 1+sqrt2, 1-sqrt2 |
| Omega_a | 0.42748023354034140439 = 1/(9(2^(1/3)-1)) | 0.45723552892138218938 |
| Omega_b | 0.08664034996495772158 = (2^(1/3)-1)/3 | 0.07779607390388845597 |
| Zc | 1/3 | 0.30740130869870384800 |
| m(omega) | 0.480 + 1.574 w - 0.176 w² | 0.37464 + 1.54226 w - 0.26992 w² for **all** w (no special high-w formula) |

a0_i = Omega_a R² Tc_i²/pc_i, b_i = Omega_b R Tc_i/pc_i (`GC.cpp:829-860`). R is the configuration value `R_U_CODATA`, default 8.31446261815324.

### 2.3 Equation

With c the volume translation (v = v_EOS - c):

p = R T/(v + c - b) - a(T) / ((v + c + Delta1 b)(v + c + Delta2 b))

As a residual Helmholtz energy with tau = Tr/T and delta = rho/rhor (`GC.cpp:793`):

- alphar = psi_minus - tau a/(R Tr) · psi_plus
- psi_minus = -ln(1 - (b - c) rho). All tau derivatives are zero (`GC.cpp:408`).
- psi_plus = ln[(1+(Delta1 b+c)rho)/(1+(Delta2 b+c)rho)] / (b(Delta1-Delta2)) (`GC.cpp:612`)
- d psi_plus/d delta = rhor/Pi12, Pi12 = (1+(Delta1 b+c)rho)(1+(Delta2 b+c)rho) (`GC.cpp:514`). Higher delta derivatives follow by differentiating 1/Pi12.

The standalone cubic models use constant reducing values Tr = 1 K and rhor = 1 mol/m³, also for the ideal-gas part. So tau = 1/T and delta = rho numerically. Tau and delta derivatives are needed to order 4, first and second composition derivatives to delta order 4, third composition derivatives to delta order 1.

**Mixing** (sums run from last component to first; this only affects rounding):

- a = sum_i sum_j x_i x_j (1 - k_ij) sqrt(a_ii a_jj), b = sum x_i b_i, c = sum x_i c_i.
- Tau derivatives of sqrt(a_ii a_jj) come from u = a_ii a_jj and the chain rule to order 4 (`GC.cpp:376-407`).
- Composition derivatives exist in two forms: all x independent (da/dx_i = 2 sum_j x_j a_ij), or x_N = 1 - sum of the others.
- For derivatives of A = b(Delta1-Delta2) psi_plus: K_i = b_i(1+c rho) - b c_i rho and dA/dx_i = rho (Delta1-Delta2) K_i/Pi12 (`GC.h:772-841`).

### 2.4 Alpha functions

Let T_r = T/Tc_i. The same formula is used above and below Tc.

| Type | a_ii(T) | Selected by |
|---|---|---|
| Default | a0 [1 + m(1 - sqrt(T_r))]² | nothing set |
| Mathias-Copeman | a0 [1 + c1 D + c2 D² + c3 D³]², D = 1 - sqrt(T_r) | `MC`, `mc`, `Mathias-Copeman` |
| Twu | a0 T_r^(N(M-1)) exp(L (1 - T_r^(M N))), constants in order L, M, N | `TWU`, `Twu`, `twu` |

Analytic derivatives in tau to order 4 are required. A fluid can bring its own alpha in the data file (`alpha.type`, `alpha.c`).

### 2.5 Volume translation rules

- Per-component c [m³/mol], default 0. Parameter names `c`, `cm`, `c_m`; `c_all` sets all components (write only).
- Every setter (c, Tc, pc) must keep b_i - c_i > 0. Otherwise it restores the old value and throws ValueError (`CB.cpp:314`).
- Translation does not change psat. Verified for propane at 300 K with c = 1e-6: psat identical, 1/rho_L shifts by exactly -c.
- Other parameters: `Tc`/`Tcrit`, `pc`/`pcrit`; for VTPR `Q`, `Qk`, `Q_k`. Binary parameter `kij`/`k_ij`, symmetric, by index only. Changes must also reach the stored saturated-liquid and vapour states.

### 2.6 Limits and critical values (`CB.h:135-245`)

| Quantity | Value |
|---|---|
| rho_max | 0.9/(b - c) |
| p_max | 100 · max(pc_i) |
| T_min, T_max | 0.3 · min(Tc_i), 10 · max(Tc_i) |
| p_triple | 0.01 · min(pc_i) |
| Tc, pc, omega of a pure fluid | straight from the data file |
| rho_c, pure SRK/PR | 1/(Zc R Tc/pc - c) |
| rho_c otherwise | v_c [L/mol] = 2.14107171795 (Tc/pc·1000) + 0.00773144012514, with pc in Pa |

The mixture critical-point search uses Tr = sum x_i Tc_i and v_r = sum x_i (v_c,i - c_i) with the fit above, search radii five times those of the Helmholtz models, and stops tracing when v < 1.1(b - c) (`CB.cpp:145`).

### 2.7 Density from T and p (`CB.cpp:450-566`)

With d1 = c-b, d2 = c+Delta1 b, d3 = c+Delta2 b, the density polynomial has coefficients:

| Power | Coefficient |
|---|---|
| rho⁰ | -p |
| rho¹ | R T - p(d1+d2+d3) |
| rho² | R T(d2+d3) - p(d1(d2+d3)+d2 d3) - a |
| rho³ | R T d2 d3 - p d1 d2 d3 - d1 a |

1. Solve with 1.1.
2. Polish each root by Newton on p_EOS(rho) - p: at most 20 iterations, up to 40 halvings per step, a step is accepted only if |residual| drops. A root may not move more than half the gap to the nearest root that differs by more than 1e-3 relative. It must stay in its own branch (rho <= 0; physical; or beyond the pole rho(b-c)=1) unless its residual is already <= 1e-10 of scale.
3. A root whose residual still exceeds 1e-12(|p|+|rho R T|) and lies within 1e-3 relative of a converged root is replaced by that root.
4. Sort ascending.

**Choosing the root, phase imposed** (`CB.cpp:803`)

- Pure: p must be > 0. Only roots with 0 < rho < 1/(b-c) count. One root: use it. Gas or supercritical gas: smallest. Liquid or supercritical liquid: largest. Any other phase: ValueError.
- Mixture: one root: use it. Three roots: gas takes the smallest positive, liquid the largest.

**Choosing the root, no phase imposed** (`CB.cpp:859`)

- Pure, p < pc, several physical roots: inside the superancillary range compare p with psat(T) (p < psat: smallest, else largest); outside the range take the lower Gibbs energy. Then label the phase by the single-phase rule.
- Pure, p >= pc: exactly one physical root must exist.
- Mixture: go through stability analysis and the general mixture flash. When only a label is needed, "gas" if rho < 1 mol/m³ (the reducing density), else "liquid".
- The global mixture density solver takes the root with the lowest Gibbs energy (`CB.cpp:756`).

### 2.8 Saturation of a pure cubic: superancillaries

Use the dimensionless temperature Tt = R T b/a(T). Each EOS has piecewise Chebyshev expansions in Tt for rho_L·b, rho_V·b and p·b²/a.

- Data: `include/CoolProp/superancillary/cubicsuperancillary.h`. Tables start at SRK p line 72, SRK rho_L 109, SRK rho_V 230, PR p 370, PR rho_L 407, PR rho_V 528. 19 coefficients per interval (degree 18). Intervals: 6, 20, 23 (SRK) and 6, 20, 24 (PR).
- Range: SRK 0.020267685653535945 to 0.20267685653535944; PR 0.01701444200703503 to 0.1701444200703503.
- Evaluate: find the interval by bisection, map to [-1, 1] by (2x-(max+min))/(max-min), sum by Clenshaw.
- Convert: rho = 1/(b/rho_tilde - c), p = p_tilde a/b².
- Tt up to 1e-12 (relative) above the top of the range is clamped to it. T > Tc(1+4 eps): ValueError. Outside the table: ValueError.
- T from p (`CB.cpp:1203-1311`): find T at both table ends by TOMS 748 (brackets grow from 0.5 Tc by halving or 2 Tc by doubling, up to 20 times; 50 bits; 100 iterations). Then solve ln psat(T) = ln p by TOMS 748 and use the bracket midpoint. A pressure above the table end by less than 1e-10 in ln, and not above pc(1+4 eps), counts as the end. The reported p is the input p.
- Saturated phases carry exactly the saturation pressure, not the EOS pressure recomputed from density. Mixture density: 1/rho = Q/rho_V + (1-Q)/rho_L.

A secant fallback exists only for cubics without a superancillary (`CB.cpp:691-737`): Ts guess = Tc/(1+theta), theta = -log10(p/pc)(1/0.7-1)/(omega+1), Secant dx=-0.1, tol 1e-10, 100 iterations; p guess = pc·10^(-(omega+1)/(1/0.7-1)·(Tc/T-1)), BoundedSecant in [1e-10, pc], dx=-0.01 p, tol 1e-5. Residual: Gibbs energy difference between the smallest and largest density root.

### 2.9 Input pairs (`CB.cpp:335-448`)

- PT, QT, PQ and DmolarT are solved here. ST, DP, DH, DS, DU, HP, PS, PU, HS, QS, HQ and DQ use the general Helmholtz flash.
- HmolarT is refused for pure fluids. UmolarT is refused where u no longer depends on density: |a - T a'| <= 1e-8 |a(Tc)|. For the default alpha this is near T* = Tc(1+1/m)².
- After pure S,T or U,T the density must lie in (0, 1/(b-c)), else ValueError.
- D,T for a pure fluid: T >= Tc is single phase. Otherwise compare with rho_L,sat and rho_V,sat. Inside the dome Q = rho_V(rho_L-rho)/(rho(rho_L-rho_V)) and p = psat.
- Quality outside [0,1] is refused before anything is changed.
- Mass and volume fractions cannot be set. Saturation ancillaries accept only T and return p or molar density.

### 2.10 Data and lookup

- `dev/cubics/all_cubic_fluids.json`: Tc [K], pc [Pa], acentric, molemass [kg/mol], optional rhomolarc, alpha, alpha0 (ideal gas), name, CAS, aliases. Schema: `dev/cubics/cubic_fluids_schema.json`.
- Lookup: upper-case name, then alias as stored. Replacing an existing fluid needs `OVERWRITE_FLUIDS`.
- Ideal-gas terms from alpha0 are evaluated with the same reducing values of 1.

### 2.11 VTPR (PR with a UNIFAC excess Gibbs energy)

Needs `VTPR_UNIFAC_PATH`, a folder path that ends in a slash, holding `group_data.json`, `interaction_parameters.json` and `decompositions.json`.

- b_ij = [(b_i^(3/4) + b_j^(3/4))/2]^(4/3), b = sum sum x_i x_j b_ij.
- a = b [ sum x_i a_ii/b_i + gE_R/(-0.53087) ], gE_R = R T sum x_i ln gamma_i(residual); zero for a pure fluid.
- UNIFAC residual part: Psi_mn = exp(-(a_mn/T + b_mn + c_mn T)); ln Gamma_k = Q_k[1 - ln(sum_m Theta_m Psi_mk) - sum_m Theta_m Psi_km/(sum_n Theta_n Psi_nm)]; ln gamma_i = sum_k nu_ki (ln Gamma_k - ln Gamma_k,pure i).
- Tau derivatives of ln gamma use nested central differences with a step of 1 % of tau (`src/Backends/Cubics/UNIFAC.cpp:216-219`). Results depend on that step.
- Source check (Poling et al.): acetone(0.047)+n-pentane at 307 K gives gamma = 4.99 and 1.005.

---

## 3. PC-SAFT

### 3.1 Published basis (`PC:13-53`)

Gross and Sadowski (2001, 2002): base model, association. Gross and Vrabec (2006): dipoles. Kleiner and Sadowski (2007) and de Villiers et al. (2011): polar parameters. Huang and Radosz (1990, 1991, 1993): association schemes. Cameretti et al. (2005), Held et al. (2008, 2014): ions. Archer and Wang (1990): dielectric constant of water. Watson et al. (2017): flash.

### 3.2 Constants and parameters

- k = 1.380649e-23 J/K, NA = 6.02214076e23, pi = 3.141592653589793, e = 1.6021766208e-19 C, eps0 = 8.854187817e-22 C/(V Angstrom). R = k NA, **not** the configured gas constant.
- Per fluid: m, sigma [Angstrom], u [K], and optionally u_AB [K], kappa_AB, association scheme; dipole mu [Debye] and count n_mu; charge z.
- Data: `dev/pcsaft/all_pcsaft_fluids.json` (180 fluids: 18 associating, 66 dipolar, 27 with a charge entry) and `dev/pcsaft/mixture_binary_pairs_pcsaft.json` (140 pairs).
- k_ij(T) = kij + kijT·T. Only water with K+ and Na+ have a kijT.
- **Every pair in a mixture must be in the pair file, in either order. A missing pair is a ValueError, not k_ij = 0.** Methane+propane is missing, for example.
- Lookup: CAS, name, alias, upper-case alias. The query text itself is not upper-cased.

### 3.3 Helmholtz energy

rhoN = rho NA/1e30 [1/Angstrom³].

| Quantity | Formula |
|---|---|
| Diameter | d_i = sigma_i(1 - 0.12 exp(-3u_i/T)); ions: 0.88 sigma_i |
| zeta_n | (pi/6) rhoN sum x_i m_i d_i^n, n = 0..3; eta = zeta_3 |
| sigma_ij, u_ij | (sigma_i+sigma_j)/2; sqrt(u_i u_j)(1-k_ij(T)); u_ij = 0 for two ions of like charge |
| D_ij | d_i d_j/(d_i+d_j) |
| g_ij | 1/(1-z3) + 3 D_ij z2/(1-z3)² + 2 D_ij² z2²/(1-z3)³ |
| Hard sphere | a_hs = [3 z1 z2/(1-z3) + z2³/(z3(1-z3)²) + (z2³/z3² - z0) ln(1-z3)]/z0 |
| Hard chain | m_bar a_hs - sum x_i(m_i-1) ln g_ii |
| Dispersion | -2 pi rhoN I1 M1 - pi rhoN m_bar C1 I2 M2; M1 = sum sum x_i x_j m_i m_j (u_ij/T) sigma_ij³; M2 same with (u_ij/T)² |

I1 = sum a_n(m_bar) eta^n and I2 = sum b_n(m_bar) eta^n, n=0..6, with a_n = a0n + (m-1)/m a1n + (m-1)(m-2)/m² a2n. The 42 constants are at `PC:328-333`.

1/C1 = 1 + m_bar(8 eta - 2 eta²)/(1-eta)⁴ + (1-m_bar)(20 eta - 27 eta² + 12 eta³ - 2 eta⁴)/((1-eta)(2-eta))².

**Dipoles** (`PC:360-430`, constants 367-377)

- mu*_i² = 7242.702976750923 mu_i²/(m_i u_i sigma_i³).
- m_ij = min(sqrt(m_i m_j), 2), m_ijk = min((m_i m_j m_k)^(1/3), 2). Coefficients vary with m as a_n does.
- J2_ij = sum_n (a_n + b_n u_ij/T) eta^n, J3_ijk = sum_n c_n eta^n, n = 0..4.
- A2 = -pi rhoN sum sum x_i x_j (u_i/T)(u_j/T) sigma_i³ sigma_j³/sigma_ij³ n_i n_j mu*_i² mu*_j² J2_ij. Here u_i is the diagonal u_ii.
- A3 = -(4/3) pi² rhoN² triple sum of x_i x_j x_k (u_i u_j u_k/T³) sigma_i³ sigma_j³ sigma_k³/(sigma_ij sigma_ik sigma_jk) n_i n_j n_k mu*_i² mu*_j² mu*_k² J3_ijk.
- a_polar = A2/(1 - A3/A2), or 0 if A2 = 0.

**Association** (`PC:432-492`, schemes `PC:2994-3072`)

| Scheme | Sites (0 = both kinds) |
|---|---|
| 1, 2A, 3A, 4A | one, two, three, four sites of type 0 |
| 2B | -, + |
| 3B | -, -, + |
| 4B | +, +, +, - |
| 4C | -, -, +, + |

- Two sites bond if either is 0 or the signs differ, both within one species and across species.
- u_AB,ij = arithmetic mean; kappa_ij = sqrt(kappa_i kappa_j) (sqrt(sigma_i sigma_j)/sigma_ij)³.
- Delta = g_ij (exp(u_AB,ij/T) - 1) sigma_ij³ kappa_ij.
- X_A = 1/(1 + rhoN sum_B x_B X_B Delta_AB). Start: (-1 + sqrt(1+8 rhoN Delta_AA))/(4 rhoN Delta_AA), or 0.02 if not finite (this is what 2B, 3B and 4C sites get, because Delta_AA = 0).
- Iterate at most 100 times. The next guess is the average of old and new; stop when sum|new - old| <= 1e-15 (1e-14 when computing Z). The value used is the last *undamped* result. No error if it does not converge.
- a_assoc = sum over sites x (ln X - X/2 + 1/2).

**Ions** (`PC:494-520`)

- kappa = sqrt(rhoN e²/(k T eps_r eps0) sum z_i² x_i); skip the term if kappa = 0.
- chi_i = 3/(kappa d_i)³ [1.5 + ln(1+kappa d_i) - 2(1+kappa d_i) + 0.5(1+kappa d_i)²].
- a_ion = -kappa/(12 pi k T eps_r eps0) sum x_i q_i² chi_i, q_i = z_i e.
- A mixture with ions must contain water (CAS 7732-18-5), else ValueError at construction.

**Water** (`PC:3074-3101`)

- sigma(T) = 3.8395 + 1.2828 exp(-0.0074944 T) - 1.3939 exp(-0.00056029 T), 273 to 473.16 K, else ValueError. The data file holds the placeholder -1.
- eps_r = 7.6555618295e-4 T² - 0.81783881423 T + 254.19616803 for 263.15 to 368.15 K; 5.003272124e-4 T² - 0.6285556029 T + 220.4467027 up to 443.15 K; else ValueError. **It is evaluated whenever water is present, even without ions**, so all PC-SAFT water results are limited to 273-443.15 K.

### 3.4 Properties

- Z = 1 + rhoN d(a)/d(rhoN), written term by term. p = Z k T rhoN 1e30.
  - Z_hs = z3/(1-z3) + 3 z1 z2/(z0(1-z3)²) + (3 z2³ - z3 z2³)/(z0(1-z3)³); chain part -sum x_i(m_i-1) rhoN g'_ii/g_ii.
  - Dispersion: -2 pi rhoN d(eta I1)/d eta M1 - pi rhoN m_bar [C1 d(eta I2)/d eta + C2 eta I2] M2, C2 = dC1/d eta.
  - Ion: -kappa/(24 pi k T eps_r eps0) sum x_i q_i² s_i, s_i = -2 chi_i + 3/(1+kappa d_i).
  - Association: derivatives of X with respect to partial densities from a linear system (LU).
- h_res = R T(-T (da/dT) + Z - 1); s_res = R(-T (da/dT) - a); g_res = R T(a + Z - 1). These are at fixed T and density, so g = h - T s holds. There is no -ln Z term.
- ln phi_i = a + Z - 1 + da/dx_i - sum_j x_j da/dx_j - ln Z, with x_i treated as independent.
- Not available: ideal-gas part, absolute h and s, cp, cv, speed of sound, transport, derivatives. The single-component `fugacity_coefficient(i)` output is also not implemented; the list output is.

### 3.5 Density from T and p (`PC:2760-2874`)

1. Scan packing fraction nu: 1e-13; then 10^(-8+0.35 i), i=0..19; then 0.1+0.032025 i, i=0..19. rho = 6 nu/(pi NA) 1e30/sum x m d³ (here d uses the normal formula also for ions).
2. Record each sign change of (p_EOS - p)/p.
3. One bracket: Brent (macheps eps, t = 1e-8, 200). Two or three: last bracket for liquid or supercritical liquid, first for gas, supercritical gas or supercritical. Any other phase leaves an infinite density, which later fails.
4. More than three: solve all, take the lowest g_res - R T ln Z (Privat et al., Fluid Phase Equilib. 295 (2010) 76).
5. None: take the best of 25 evenly spaced packing fractions between 1e-8 and 0.7405. That point is **not** a solution.

Because one bracket ignores the requested phase, a "liquid" request can return the gas root.

### 3.6 Flash calculations

Supported pairs: PT, QT, PQ, DmolarT and their mass forms.

**Pressure estimate at given T and Q** (`PC:2652`). Try p = 1e4, then add 2e5 while p < 1e7. At p, find liquid and vapour density; if they differ by less than 1e-4 mol/m³ go to the next p. K_i = phi_L/phi_V (0 for ions), split at Q, normalise, solve again, form r = sum x phi_L/sum y phi_V. Repeat r at 0.99 p with the same compositions. Extrapolate log r against log p to r = 1. No usable p: SolutionError.

**Temperature estimate at given p and Q** (`PC:2586`). From T = 571 K downward by 30 K to 1 K (with ions: 350 K, 15 K, 264 K), take the pressure estimate at T and T-50 and draw a line through log10 p against 1/T.

**QT flash** (`PC:2007`, `PC:2356`), inside-out method:

1. p' = 1.01 p (0.995 p if p > 1e6), p_ref = 0.99 p. K at p and p' with fixed compositions.
2. Weights w_i proportional to y_i (K'_i - K_i)/(p'-p)/(1+Q(K_i-1)), normalised. ln Kb = sum w_i ln K_i; the same for Kb'. Kb0 = Kb'. u_i = ln(K_i/Kb).
3. Model ln Kb = A + B(1/p - 1/p_ref). B < 0: SolutionError.
4. Loop to 200 or until max(|dA|, |du_i|) <= 1e-8: R from R0 = Kb Q/(Kb Q + Kb0(1-Q)); if (L+Q-1)² > 1e-8 refine R by BoundedSecant in [0,1] with dx = eps; L = (1-R) sum x_i/(1-R+Kb0 R e^(u_i)). New Kb = sum pp/sum e^u pp, p = 1/(1/p_ref + (ln Kb - A)/B), new compositions, densities, K and u. B is updated only in the first pass, A in every pass.
5. Fail if p is negative or not finite, or the last change exceeds 0.1.
6. Ions stay in the liquid: x_ion/(1-Q). The other liquid fractions are scaled by 1 - sum x_ion/(1-Q).

If the first attempt fails, restart from p = 10^k, k = -6 to 9 in steps of 0.1, and take the first that converges.

**PQ flash** (`PC:2049`, `PC:2095`): the same with T_ref = T-1, T' = T+1 and 1/T; B > 0 fails; the limit on the last change is 1e-3. Fallback: T from 800 K down by 10 K (with ions 350 to 264 K).

**PT without an imposed phase** (`PC:1897`): p_est from the pressure estimate at Q=0. p > 1.6 p_est: liquid. p < 0.5 p_est: gas. Otherwise bubble pressure by full flash (p above: liquid; flash failure: supercritical), then dew pressure (below: gas; between: two-phase). Quality is 0 after the quick test, also for gas.

**D,T without an imposed phase**: bubble flash, then dew flash; between the two densities p = p_bubble and Q = 1 - (rho-rho_V)/(rho_L-rho_V).

Saturated-phase compositions are kept between calls and seed the next estimate, so results can depend on call history at the 1e-8 level.

---

## 4. TTSE and BICUBIC tables

Named `TTSE&<source>` and `BICUBIC&<source>`; not available through the simple property function. The source here is HEOS.

### 4.1 Options

`TABULAR_NX`, `TABULAR_NY` (default 200; values <= 1 mean 200). Per instance: JSON `{"grid":{"Nx":..,"Ny":..}}`, both required, 2 to 100000, product <= 1,000,000. Unknown keys are refused. `schema`, if given, must be 1.

### 4.2 Single-phase tables (`TAB.h:802-899`, `TAB.cpp:229-359`)

| | PH table | PT table |
|---|---|---|
| x, linear | molar enthalpy | temperature |
| y, logarithmic | pressure | pressure |
| x_min | h of saturated liquid at T0 = max(T_triple, T_min) | T0 |
| x_max | larger of h(rho=1e-10, 1.499 Tmax) and h(p_max, 1.499 Tmax) | 1.499 Tmax |
| y_min, y_max | psat(T0), Q=0; p_max | same |

- Node spacing is constant in x and in ln y.
- Each node stores T, p, rho, h, s, u, viscosity, conductivity, and for the six thermodynamic properties the exact derivatives f_x, f_y, f_xx, f_xy, f_yy in **physical** x and p.
- Nodes that are two-phase (0 <= Q <= 1) or fail are holes.
- A hole's substitute is the first valid neighbour in the order (-1,0), (1,0), (0,1), (0,-1), (-1,-1), (1,-1), (1,1), (-1,1), and it must be strictly inside the table (index > 0 and < N-1).

### 4.3 Saturation table (`TAB.cpp:116-227`, `TAB.h:227-583`)

- 1000 points. Points 0..998 are logarithmic in p from psat(T0) to 0.9999 pc: p_i = exp(ln p_min + i(ln p_max - ln p_min)/999). The last point is pc with vapour = liquid and no cp, cv, speed of sound or transport.
- Stored for both sides: T, p, ln p, h, s, u, rho, ln rho, viscosity and its log, conductivity, cp, cv, speed of sound.
- **Inside test** (given p or T and one more property): outside the end values: false. Bracket by bisection (separately for liquid and vapour). Reject if outside the min/max of the four bracketing values. Then 4-point cubic on indices i-2..i+1 (upper index at least 3), in ln p or T, and check that the value lies between the two saturation values.
- **Evaluate**: 4-point cubic on i-2..i+1 with i clamped to 2..998, against ln p.

| Property | Mixing by Q |
|---|---|
| T, p, h, s, u, conductivity, cp, cv, speed of sound | linear |
| rho, viscosity | interpolate the logarithm, then mix 1/rho or 1/viscosity |

- Derivatives along saturation: slope of the 4-point cubic through raw (not logarithmic) values. Only within 1e-6 of Q = 0 or 1, not for mixtures.

For mixtures the original stores a phase envelope instead of this table, and composition is fixed once tables exist.

### 4.4 BICUBIC interpolation

- Cell (i,j) has corners (i..i+1, j..j+1). It is valid only if all four corners are valid for every tabulated property. An invalid cell gets a substitute cell by the same order as above. No substitute: ValueError.
- xh = (x-x_i)/(x_{i+1}-x_i), yh = (p-p_j)/(p_{j+1}-p_j). **yh is linear in p**, though the nodes are logarithmic.
- f = sum_{l,m=0..3} alpha_lm xh^l yh^m. The 16 coefficients are the standard bicubic patch from f, f_x dx, f_y dy, f_xy dx dy at the corners in order (0,0), (1,0), (0,1), (1,1) (`TAB.cpp:1779-1807`).
- Partial derivatives are those of the polynomial.
- **Inversion**: collapse to a cubic in the unknown coordinate, solve by 1.1, and take the root with the smallest |xh| (or |yh|); on a tie the later root. No check that it lies in [0,1].

### 4.5 TTSE interpolation

- Use the nearest node (midpoint in x, geometric midpoint in p), or its substitute.
- f = f0 + dx f_x + dp f_p + dx²/2 f_xx + dp²/2 f_pp + dx dp f_xp. First derivatives: f_x + dx f_xx + dp f_xp, and likewise for p.
- **Inversion for x**: a = f_xx/2, b = f_x + dp f_xp, c = f0 - target + dp f_p + dp²/2 f_pp; two roots. Take the only root with |root| < node spacing. Else the first (plus) root if it is the smaller one and below 10 spacings. Else ValueError.
- **Inversion for p**: with r = p_1/p_0, take the first root whose p/p_j lies in (1/r, r), testing the plus root first. Else the one with p/p_j nearer 1. Tie or NaN: ValueError.

### 4.6 Transport properties

Both methods use bilinear interpolation in x and p on nodes (i,j)..(i+1,j+1). TTSE requires four valid corners, else ValueError. Because its (i,j) is the *nearest* node, the point may lie outside the interpolation cell (extrapolation).

### 4.7 Updates (`TAB.cpp:1108-1600`)

Supported: HP, PT, PU, PS, DP, ST, DT, PQ, QT (molar, and mass forms after conversion). Others: ValueError.

| Pair | Steps |
|---|---|
| HP | Must be in table range (tolerance 10 eps). Inside the dome: Q = (h-h_L)/(h_V-h_L). Else PH table |
| PT | In range; two-phase is refused. PT table with the correction below |
| PU, PS, DP | Inside test at p; Q by lever rule (on 1/rho for D). Else find the cell in the PH table along the pressure row and invert for h |
| ST, DT | Inside test at T; p from the saturation table. Else find the cell in the PT table along the temperature column and invert for p |
| PQ, QT | Saturation table: T = Q T_V + (1-Q) T_L, or the same for p |

Search along a row with holes: bisect between the first and last valid entries; when the midpoint is a hole, step left and right to valid entries. If that fails, take the node with the smallest absolute difference (`TAB.h:728`).

**PT below pc, no phase imposed**: after locating cell (i,j), clamp to the last cell and compute T_sat(p). If T_i < T_sat < T_{i+1}, move one cell left when T < T_sat, else one cell right; replace it if invalid. This correction is not sufficient, see bug B1.

**PT with imposed liquid**: move i left while rho(i+1, j) < rho_c. Imposed gas: move i right while rho(i, j+1) > rho_c. If the final density is on the wrong side of rho_c: ValueError.

Phase label: p > pc: supercritical (T > Tc) or supercritical liquid. Else T > Tc: supercritical gas. Else liquid if rho > rho_c, gas otherwise.

### 4.8 Outputs

- Single phase: cp = (dh/dT)_p, cv = (du/dT)_rho, w = sqrt((cp/cv)(dp/drho)_T/M). Any (df/dg)_k comes from a Jacobian ratio in the table's own (x, p). Second derivatives are not offered.
- cp0 and surface tension come from the source model.
- Two-phase: cp, cv, w are mixed linearly by Q; viscosity and conductivity are refused for 1e-9 < Q < 1-1e-9; single-phase derivatives are refused.
- Two-phase (drho/dh)_p = -rho²(1/rho_V - 1/rho_L)/(h_V-h_L). (drho/dp)_h = -rho² [v_L' + x'(v_V-v_L) + Q(v_V'-v_L')], x' = (Q h_V' + (1-Q)h_L')/(h_L-h_V), primes = d/dp along saturation.
- Splined form for Q <= x_end (`TAB.cpp:787-918`): with D = Q(h_V-h_L), D_e = x_end(h_V-h_L), rho = a D³ + b D² + c D + rho_L, c = rho'_L, a = [2(rho_L-rho_e)+D_e(rho'_L+rho'_e)]/D_e³, b = 3(rho_e-rho_L)/D_e² - (rho'_e+2 rho'_L)/D_e. rho' = (drho/dh)_p of the **source model** in liquid and at x_end. The p derivative differentiates the same expression, using source second derivatives at both ends.

### 4.9 Vectorised evaluation

Only HP and PT; outputs T, p, rho, h, s, u, viscosity, conductivity. It uses the table cell directly: no dome test and no near-saturation correction. Per-point flags: ok, out of range, internal error (values NaN).

### 4.10 Files

Folder `~/.CoolProp/Tables/` or `ALTERNATIVE_TABLES_DIRECTORY`; one subfolder per `backend(fluid[fraction with 10 decimals]&...)`; four files in zlib-compressed MessagePack. Cached tables are rejected when the grid differs, the revision is older, or a limit differs by more than 1e-6 relative. Folder size limit `MAXIMUM_TABLE_DIRECTORY_SIZE_IN_GB` (default 1): warning above 1x, error above 1.5x. The format need not be copied; numbers do not depend on it.

---

## 5. SVDSBTL

A property surface is split into regions bounded by smooth curves. Each region is mapped to a unit square, sampled, and stored as a truncated singular value decomposition. Idea and name follow spline-based table look-up (SBTL).

### 5.1 Scope and options

- Pure fluids only. Source HEOS or IF97 (fluid "Water" only). Refused by the simple property function unless `ALLOW_SVDSBTL_IN_PROPSSI`.
- Options (`include/CoolProp/schemas/SVDSBTLOptions.h`), unknown keys refused:

| Key | Meaning, default |
|---|---|
| grid.NT, grid.NR | nodes across and along a region: 200, 800; each >= 2; product <= 1e6 |
| grid.rank | 20 |
| pmin | lower pressure, >= p_triple |
| prebuild | build all four surfaces at once; default false |
| critical_patch.mode | auto (default), fixed, off |
| critical_patch.source, .bbox | source inside the patch; [T_lo, T_hi, p_lo, p_hi] as multiples of Tc, pc, only for fixed |
| properties.transport, critical_patch.tolerance, .metric | accepted by the schema; no effect on results was found |

- PT and HP surfaces are built at construction, DT and PS on first use (never DT for IF97).

### 5.2 Surfaces

| Surface | Primary | Secondary | Stored |
|---|---|---|---|
| PH | p | h | rho, T, s, u, w |
| PT | p | T | rho, h, s, u, w |
| PS | p | s | rho, T, h, u, w |
| DT | T | rho | p, h, s, u, w |

Mass units. ln is stored for rho, p, viscosity, conductivity. Viscosity and conductivity are added if the source returns finite values at T = 0.85 Tc, p = 0.5 pc (`PRE:35`).

### 5.3 Mapping to the unit square

Primary coordinate xi over [a_lo, a_hi]:

| Name | xi |
|---|---|
| LINEAR, LOG | (g(a)-g(a_lo))/(g(a_hi)-g(a_lo)), g = identity or ln |
| POWER (fine near a_hi) | 1 - cbrt((a_hi-a)/(a_hi-a_lo)) |
| POWER_LO (fine near a_lo) | cbrt((a-a_lo)/(a_hi-a_lo)) |

Secondary coordinate eta = (g(b)-g(b_lo(a)))/(g(b_hi(a))-g(b_lo(a))), where b_lo and b_hi are the boundary curves. NaN if the span <= eps(1+|g_lo|+|g_hi|).

### 5.4 Regions, HEOS source

First region that contains the point wins; bounds are inclusive.

| p-based region | Pressure | Scale | Lower, upper curve |
|---|---|---|---|
| LIQUID | p_triple (or pmin) to min(0.999, 0.9) pc = 0.9 pc | LOG | floor, saturated liquid |
| VAPOR | same | LOG | saturated vapour, ceiling |
| NC_LIQUID, NC_VAPOR | 0.9 pc to (1-1e-10) pc | POWER | as above |
| NC_SUPER | (1+1e-10) pc to 1.1 pc | POWER_LO | floor, ceiling |
| SUPER | 1.1 pc to 0.99 p_max | LOG | floor, ceiling |

- Floor: property on the isotherm max(T_triple, T_min), raised in 0.5 K steps (at most 1000) until the source accepts the state. Ceiling: isotherm Tmax - 0.5 K. Both are natural cubic splines through 64 points even in ln p.
- For h and s the saturation curves use the source fluid's saturation superancillaries. For the PT surface, T_sat(p) is a 64-point natural spline in ln p.

| DT region | Temperature | T scale | Density range, scale |
|---|---|---|---|
| LIQUID | max(T_min, 1.001 T_triple) to 0.99 Tc; split where rho_L,sat has an extremum | LINEAR | rho_L,sat to high-pressure envelope, linear |
| VAPOR | same | LINEAR | rho at p_low to rho_V,sat, log |
| SUPER | 1.01 Tc to Tmax-0.5 | LOG | rho at p_low to envelope, log |
| NC_LIQUID, NC_VAPOR | 0.99 Tc to (1-1e-6) Tc | POWER | as above, log |
| NC_SUPER | (1-1e-6) Tc to 1.01 Tc | POWER_LO | isobar to isobar, log |

p_low = 1.01 psat(1.001 T_triple); the envelope targets 0.99 p_max. Where the source refuses that pressure, halve it up to 50 times and bisect back to 1e-6 relative; never below 1.001 psat (or 1.001 pc) (`PRE:1356-1570`).

### 5.5 Regions, IF97 source

- No NC regions; subcritical up to 0.999 pc; supercritical from 1.001 pc to 100 MPa in three parts: region 1 (T <= 623.15 K), region 3 (up to the B23 line), region 2. Region 5: 700 Pa to 50 MPa, just above 1073.15 K to 2273.15 K. The PT surface uses one supercritical region plus region 5.
- Sampling (`PRE:535-696`, `859-953`): start from the backward equation, then TOMS 748 within +-0.5 K, clamped to 273.16-2273.15 K, 40 bits, 30 iterations. If that fails, try region 5 (h >= 3e6 J/kg or s >= 5.9e3 J/(kg K), p <= 50 MPa), then region 3 (16.529 to 100 MPa).

### 5.6 Building a region (`src/SBTL/SVDSurfaceFactory.cpp:49`, `src/SVD/SVDBuilder.cpp`)

1. Nodes: eta_i = 0.001 + 0.998·(1-cos(pi i/(NT-1)))/2; xi_j = j/(NR-1).
2. Sample the source. Two-phase, failed or non-finite samples are holes.
3. Fill holes along xi: end holes take the nearest value, inner holes linear interpolation. A fully empty row takes the median (element n/2 of the sorted finite values). Nothing finite: error.
4. Thin SVD of the (transformed) matrix, keep `rank` terms, multiply the singular values into the second factor.
5. Slopes of each mode at the nodes come from a natural cubic spline through that mode.
6. Evaluation: cubic Hermite in eta and xi per mode, sum of products, exp if ln was stored. The end polynomials are used beyond the first and last eta node (0 to 0.001 and 0.999 to 1).

Sign and order of singular vectors do not matter, so another SVD routine gives the same result to rounding level.

### 5.7 Saturation without superancillaries

For IF97: 96 Chebyshev-Lobatto temperatures from T_triple(1+1e-6) to 0.9999 Tc; natural splines of p, rho, h, s, u for both phases against T, and of T against ln p. Outside this range the source model is asked.

### 5.8 Critical patch (`SVD:414-790`)

A box around the critical point where the source model is evaluated directly.

- Default box: 0.95-1.05 Tc and 0.75-1.15 pc; upper T capped at Tmax-0.5 K. `fixed` uses bbox.
- `auto`: per side in order T_lo, T_hi, p_lo, p_hi, if the default passes, shrink toward 1 with 6 bisections. Test: 12 points 0.5 % outside the side; allowed errors 1 % for rho, h, s and 5 % for w; pass with at least one finite point and at most 2 outliers.
- For PH and PS the box is translated to the envelope of h or s over 25 points on the box edge. DT has no patch.
- A failing source call inside the patch counts as out of range.

### 5.9 Resolving a state (`SVD:1121-1628`)

1. PQ, QT: straight from the saturation functions.
2. Convert molar input to mass units.
3. Inside the critical patch: use the source model.
4. DT with T < Tc and rho_V < rho < rho_L: two-phase; Q from the lever rule on 1/rho; p from the source.
5. Find the region. For PH and PS with eta < 0.01 or > 0.99, check against saturation with a quality tolerance of 1e-9 and switch to two-phase if inside.
6. No region: PH and PS try the dome; PT within 3.3e-5 relative of T_sat is "two-phase not allowed"; otherwise out of range.

Supported pairs: HP and PS and DT (mass and molar), PT, PQ, QT. Q is -1 in single phase.

**Out of range does not throw.** The outputs are NaN. Verified: water at 1e5 Pa, 5000 K gives NaN density.

Two-phase: rho from the lever rule on 1/rho, h and s linear, u from the end values of h - p/rho. Speed of sound and transport throw in two-phase. cp, cv and derivatives are never available.

### 5.10 Caches

- Memory: least recently used, limited by `SVDSBTL_SURFACE_CACHE_MAX_ENTRIES` (16) and `SVDSBTL_SURFACE_CACHE_MAX_SIZE_MB` (512).
- Disk: `~/.CoolProp/SVDTables/` or `ALTERNATIVE_SVDTABLES_DIRECTORY`; name `<fluid>.<source>.<pair>.<hash>.svd.bin.z`, hash = 16 hex digits of 64-bit FNV-1a over the canonical options without `prebuild`. Zlib-compressed MessagePack, revision 20, about 14 MB per water surface. Any other revision or a damaged file is rebuilt. The format need not be copied.
- `SVDSBTL_SAMPLING_THREADS`: 1 = serial (default), <= 0 = automatic. Building water took about 115 s here for the first two surfaces including patch calibration.

---

## 6. Reference values

Produced with the original 8.1.0 DLL by the probe in `...\scratchpad\probe-09-cubics-pcsaft-tables`.

**Cubics, propane** (Tc 369.89 K, pc 4251200 Pa, omega 0.1521)

| Quantity | SRK | PR |
|---|---|---|
| psat(300 K) [Pa] | 1008665.2308375492 | 997429.7988407919 |
| rho_L, rho_V at 300 K [mol/m³] | 10165.727287377482, 491.1611221953069 | 11535.257504654994, 490.49734239045176 |
| Tsat(1e5 Pa) [K] | 230.97733694319558 | 230.66186457243901 |
| rho(300 K, 1e5 Pa) | 40.70979009298176 | 40.75466192090785 |
| rho(300 K, 1e7 Pa) | 10985.878812928797 | 12378.300198541556 |
| rho(400 K, 1e7 Pa) | 6685.168762868821 | 7313.087837840014 |
| cp, cv (300 K, 1e5 Pa) [J/(mol K)] | 74.25812699460944, 65.45474728659192 | 74.24159513603766, 65.44353856778794 |
| speed of sound (same) | 249.45196409426262 | 249.17138197360677 |
| h_res (same) [J/mol] | -108.97462656792429 | -110.91236577356285 |
| rho_L(300 K) with c = 1e-6 m³/mol | 10270.130634614716 | 11669.872488860487 |
| CH4(0.6)+C3H8, gas, 300 K, 1e5 Pa: rho | 40.31357870925152 | 40.34428846761568 |
| same: phi of CH4, C3H8 | 0.9993468675042958, 0.9872643569191968 | 0.9988243828090299, 0.9861683141347265 |
| same mixture: bubble T at 1e6 Pa [K] | 158.99993974147176 | 159.64840737612406 |

**PC-SAFT.** Source tests: `src/Tests/CoolProp-Tests.cpp:3857-4174` (pressure, density, h_res, s_res, g_res, vapour pressure; most to 1e-5). From the DLL: toluene liquid 320 K, 101325 Pa: 9033.11435970623 mol/m³; toluene psat(300 K) 4177.1803639034915 Pa; Tsat(1e5 Pa) 383.0684440542228 K; water psat(362 K) 66925.90681624952 Pa; methane gas 300 K, 1e5 Pa: 40.164617343832695 mol/m³.

**Tables against HEOS**

| State | Relative density error |
|---|---|
| BICUBIC propane, 280 K, 1e5 Pa | -1e-8 |
| TTSE propane, same | 2e-6 |
| BICUBIC propane, HP input, within 10 K of saturation, 400 states | worst 3.2e-4 |
| TTSE propane, same | worst 2.4e-3 |
| SVDSBTL water, liquid and vapour examples | 1e-9 or better |
| SVDSBTL water, 700 K, 30 MPa | -4.5e-4 |

---

## 7. Suspected bugs in the original

"Proven" means shown numerically with the original DLL. The rest comes from reading only.

### Proven

**B1. BICUBIC and TTSE with P,T input are badly wrong near saturation** (`TAB.cpp:1315-1354`). A cell can straddle the saturation line with liquid at some corners and vapour at others. It counts as valid because no corner is two-phase. The correction checks T_sat only at the requested p and moves one cell, although T_sat changes by about one cell width between the two pressure rows.
Evidence: propane 1e6 Pa, 300.1023 K: BICUBIC -170.2 kg/m³, HEOS 21.68. In a scan of 400 states 0.05 to 10 K from saturation, 107 (propane) and 46 (water) were off by more than 5 %; TTSE propane 49. The same states by H,P are within 3.2e-4 (BICUBIC).
Fix: choose a cell whose four corners are all on the same side of saturation as the requested state.

**B2. PC-SAFT water by P,T can return the gas root in the liquid region** (`PC:1800-1812`, `2652`). The P,T update sets water's sigma(T) only on the main state. The phase estimate uses the saturated-phase states, which still hold sigma = -1.
Evidence: fresh state, 280 K, 101325 Pa: 50.675 mol/m³; after a QT update, or with imposed liquid: 55504.587 mol/m³. At 298.15 K a fresh state throws.
Fix: refresh both saturated-phase states before the estimate.

**B3. PC-SAFT P,T fails for every supercritical pure fluid without an imposed phase** (`PC:1912`). The error from the pressure estimate is not caught, while the same failure in the full flash is treated as "supercritical".
Evidence: methane at 300 K and 1e5 or 5e7 Pa throws; with imposed gas 40.16 mol/m³. Propane works at 369 K and throws at 371 K.

**B4. PC-SAFT dipole term: wrong temperature derivative in mixtures** (`PC:705` uses u_jj where `PC:702` uses u_ij).
Evidence: mixture with dimethyl ether and acetone parameters, 300 K, 11000 mol/m³: h_res differs from the finite difference of its own Helmholtz energy by 8.7e-5 relative. Pure control: 9e-9.

**B5. PC-SAFT association: wrong temperature derivative for cross-association** (`PC:783` uses sigma_jj³ where `PC:781` uses sigma_ij³).
Evidence: methanol(0.4)+1-octanol, 300 K, 9000 mol/m³: h_res off by 2.6e-3. Control methanol+cyclohexane: 1e-8.

**B6. PC-SAFT temperature derivative ignores sigma(T) and eps_r(T) of water, and kijT** (`PC:530`, `588`, `842`).
Evidence: water 325 K, 54794 mol/m³: h_res -42723.66 against -42903.55 J/mol from finite differences (0.42 %). NaCl solution at 298.15 K: 1.2 %. Applies to s_res as well. The kijT part alone was not isolated.

**B7. PC-SAFT fugacity coefficients wrong for mixtures of dipolar fluids** (`PC:1127-1185`). The composition derivatives of A2 and A3 collect only terms where the first index is the differentiated component.
Evidence: the mixture of B4 at 14500 mol/m³: ln phi = (-2.7984, -5.8559); numerical dn(a)/dn_i gives (-2.8899, -5.7949). Controls (methane+butane, methanol+cyclohexane, methanol+1-octanol, NaCl solution, pure dipole) agree to 1e-8. The sum x_i ln phi_i is right even here, so it cannot serve as the test. Phase equilibria of such mixtures are affected.

**B8. Dielectric constant ignores its temperature argument** (`PC:3094-3096`). During a PQ flash the main state has no valid T, so the ion term is wrong.
Evidence: NaCl solution, bubble pressure at 298.15 K is 2930.86 Pa; the PQ flash at that pressure returns 298.719 K. Without ions the round trip closes to 2e-7 K.

**B9. Splined two-phase derivative returns a stale value for a new x_end** (`TAB.cpp:795-810`; the HEOS version behaves the same). The cache ignores x_end.
Evidence: water, 1e6 Pa, Q=0.1: x_end 0.3 then 0.5 gives -5.8813 twice; a fresh state gives -2.8102 for 0.5.

### Not proven

| Id | Location | Suspicion | How to prove | Confidence |
|---|---|---|---|---|
| S1 | `TAB.cpp:1316` | T_sat is computed with the "no quality" marker -1000 as Q, giving 1001 T_L - 1000 T_V. Harmless for pure fluids, but for R410A, R407C or air with glide the B1 correction never acts | Compare near-saturation P,T errors of R407C with T_sat taken at Q=0 or 1 | high (reading) |
| S2 | `src/Backends/Cubics/VTPRCubic.h:137` | Second composition derivative of a uses component i twice instead of i and j, and lacks a term | Central difference of da/dx_i with UNIFAC data | medium |
| S3 | `src/Backends/Tabular/TTSEBackend.cpp:77` | Log-x branch reads the wrong node. Not reachable, both tables are linear in x | Unit test with a log-x table | high (reading) |
| S4 | `TAB.cpp:949-1106` | Vectorised HP inside the dome returns single-phase table values with status ok | Compare with the normal update at Q=0.5 | medium |
| S5 | `TAB.cpp:132-202` | If the first saturation point fails, `DONT_CHECK_PROPERTY_LIMITS` stays true for the whole process | Read the setting after building such a table | low |
| S6 | `TAB.cpp:857` | The splined derivative leaves the source state's phase imposed as two-phase | Use the source state afterwards | low |

---

## 8. Notes for the C# version

- Decide per proven bug whether to correct it. Compare corrected results with finite differences, not with the original.
- For B1 the comparison tests should avoid states within about 10 K of saturation, or compare those with HEOS.
- Numerical derivatives inside VTPR and the averaged association iteration must keep their step sizes and limits to match digits.
- Tabulated results depend on the source equation at every node; match the Helmholtz model first.
- Comparison harness: building propane tables overflowed the default main-thread stack of a .NET program. Calls to the DLL worked on a thread with a 256 MB stack. Point both table folders away from the user profile.
- The table and surface file formats are private caches and need not be compatible.
