# 08 - Multi-fluid mixtures and the GERG-2004 / GERG-2008 models

Behaviour of CoolProp 8.1.0, written for a fresh implementation. It describes what is computed, in which
order, with which tolerances, and why. It does not describe the C++ class layout.

Path abbreviations used in references (all relative to the source root `coolprop-8.1.0`):

| Short | Path |
|---|---|
| `Red.cpp`, `Red.h` | `src/Backends/Helmholtz/ReducingFunctions.cpp`, `.h` |
| `Exc.h` | `src/Backends/Helmholtz/ExcessHEFunction.h` |
| `Par.cpp` | `src/Backends/Helmholtz/MixtureParameters.cpp` |
| `Der.cpp`, `Der.h` | `src/Backends/Helmholtz/MixtureDerivatives.cpp`, `.h` |
| `Vle.cpp`, `Vle.h` | `src/Backends/Helmholtz/VLERoutines.cpp`, `.h` |
| `Flash.cpp` | `src/Backends/Helmholtz/FlashRoutines.cpp` |
| `Mix.cpp`, `Mix.h` | `src/Backends/Helmholtz/HelmholtzEOSMixtureBackend.cpp`, `.h` |
| `Env.cpp` | `src/Backends/Helmholtz/PhaseEnvelopeRoutines.cpp` |
| `Gerg.cpp`, `Gerg.h` | `src/Backends/GERG/GERGBackend.cpp`, `.h` |

Units are SI and molar throughout: K, Pa, mol/m3, J/mol, J/(mol K). `eps` means the double machine epsilon
2.220446049250313e-16. `N` is the number of components; indices run 1..N in the mathematics.

---

## 1. The model

For composition x, temperature T and molar density rho:

    delta = rho / rho_r(x)        tau = T_r(x) / T
    alpha = alpha0(T, rho, x) + alphar(tau, delta, x)
    alphar = sum_i x_i alphar_oi(tau, delta) + sum_{i<j} x_i x_j F_ij alphar_ij(tau, delta)

`alphar_oi` is the pure-fluid residual Helmholtz energy evaluated at the MIXTURE tau and delta.
Because each pure term depends on x only through its factor x_i, d/dx_i of the first sum is alphar_oi and its higher composition derivatives are zero (independent convention).
The ideal part is described in section 5. Source: Kunz and Wagner, J. Chem. Eng. Data 57 (2012) 3032 (GERG-2008);
Kunz, Klimeck, Wagner, Jaeschke, GERG TM15 (2007) (GERG-2004 monograph); Gernert, Jaeger, Span,
Fluid Phase Equilib. 375 (2014) 209, and Gernert's thesis for the composition derivatives.

## 2. Reducing functions

### 2.1 Formula

The same function Y_r(x) is used for Y = T (reducing temperature) and Y = v = 1/rho (reducing molar volume)
(`Red.cpp:375`):

    Y_r = sum_i x_i^2 Y_c,i + sum_{i<j} c_ij f_ij(x_i, x_j)
    c_ij = 2 beta_ij gamma_ij Y_c,ij
    f_ij = x_i x_j (x_i + x_j) / (beta_ij^2 x_i + x_j)
    T_c,ij = sqrt(T_c,i T_c,j)
    v_c,ij = (1/8) (rho_c,i^(-1/3) + rho_c,j^(-1/3))^3
    T_r = Y_r[T],   rho_r = 1 / Y_r[v]

`T_c,i` and `rho_c,i` are the REDUCING constants of the pure equation of state, not necessarily the critical
point (`Red.h:224`). `beta_ji = 1/beta_ij`, `gamma_ji = gamma_ij`, both for T and v.

### 2.2 Absent components

`f_ij` and its first derivatives are 0/0 when both mole fractions are exactly zero. The value is then defined as 0
(the true limit, since f is homogeneous of degree 2). The test is exact equality with zero, not a tolerance
(`Red.cpp:462`). Second and third derivatives have no limit there and are left as NaN. Consequence: with two or more
exactly zero mole fractions, densities, enthalpies and fugacities work, but anything needing composition
Hessians (Newton phase-split step, TPD minimiser, criticality) does not.

### 2.3 Derivatives of f

With `b = beta_ij^2`, `D = b x_i + x_j`, `s = x_i + x_j` (i is the first index of the pair, j the second):

| Derivative | Expression |
|---|---|
| df/dx_i | `x_j s/D + (x_i x_j/D)(1 - b s/D)` |
| df/dx_j | `x_i s/D + (x_i x_j/D)(1 - s/D)` |
| d2f/dx_i2 | `(1/D)(1 - b s/D)(2 x_j - 2 b x_i x_j/D)` |
| d2f/dx_j2 | `(1/D)(1 - s/D)(2 x_i - 2 x_i x_j/D)` |
| d2f/dx_i dx_j | `s/D + (x_j/D)(1 - s/D) + (x_i/D)(1 - b s/D) - (x_i x_j/D^2)(1 + b - 2 b s/D)` |
| d3f/dx_i3 | `6 b x_j^3 (b - 1)/D^4` |
| d3f/dx_j3 | `6 b x_i^3 (1 - b)/D^4` |
| d3f/dx_i2 dx_j | `-6 b x_i x_j^2 (b - 1)/D^4` |
| d3f/dx_i dx_j2 | `6 b x_i^2 x_j (b - 1)/D^4` |
| df/dbeta | `-2 beta x_i^2 x_j s/D^2` |

(`Red.cpp:771-859`.) Then dY_r/dx_i = 2 x_i Y_c,i + sum_k c df/dx_i, d2Y_r/dx_i2 = 2 Y_c,i + sum c d2f, and mixed
second derivatives are `c_ij d2f_ij/dx_i dx_j`. A mixed third derivative with three different indices is zero.

Density derivatives follow from rho_r = 1/v_r:

    rho_i   = -rho_r^2 v_i
    rho_ij  = 2 rho_r^3 v_i v_j - rho_r^2 v_ij
    rho_ijk = -rho_r^2 v_ijk + 2 rho_r^3 (v_k v_ij + v_j v_ik + v_i v_jk) - 6 rho_r^4 v_i v_j v_k

Parameter derivatives: dY_r/dgamma (a single shared gamma) = sum_{i<j} 2 beta Y_c,ij f_ij; dY_r/dbeta adds
`c_ij df/dbeta + 2 gamma Y_c,ij f_ij`. They are used only by fitting tools and tests.

### 2.4 Two composition conventions

Every composition derivative exists in two forms.

* **Independent**: all N mole fractions vary freely. All partial derivatives above are of this form.
* **Dependent**: x_N = 1 - sum_{i<N} x_i. Then `d/dx_i|dep = d/dx_i|indep - d/dx_N|indep` for i < N, and the
  derivative with respect to x_N is defined as 0. Second and third derivatives apply the same operator repeatedly.

The source has separately written expressions for the dependent form (Gernert supplement Table S1,
`Red.cpp:515-556, 650-706, 734-766`). They are algebraically identical to the rule above, so a new implementation
only needs the independent set plus this transformation. Results then agree to rounding.

### 2.5 Mole-number derivatives

For X = T_r or rho_r, with the sum running over all N components (independent) or the first N-1 (dependent)
(`Red.cpp:12-243`; GERG-2004 eqs. 7.54-7.56):

    nX_i          := n dX/dn_i      = X_i - sum_k x_k X_k
    (nX_i)_j      := d(nX_i)/dx_j   = X_ij - X_j - sum_k x_k X_jk
    (nX_i)_jk                       = X_ijk - 2 X_jk - sum_m x_m X_jkm
    Psi_rho,i     = 1 - nrho_i / rho_r            Psi_T,i = nT_i / T_r
    dPsi_rho,i/dx_j = -(1/rho_r) [ (nrho_i)_j - rho_j (1 - Psi_rho,i) ]
    dPsi_T,i/dx_j   =  (1/T_r)   [ (nT_i)_j   - T_j Psi_T,i ]
    d2Psi_rho,i/dx_j dx_k = -(1/rho_r) [ (nrho_i)_jk - rho_k (nrho_i)_j/rho_r + rho_j dPsi_rho,i/dx_k
                              - (rho_jk - rho_k rho_j/rho_r)(1 - Psi_rho,i) ]
    d2Psi_T,i/dx_j dx_k   =  (1/T_r)  [ (nT_i)_jk - T_k (nT_i)_j/T_r - T_j dPsi_T,i/dx_k
                              - (T_jk - T_k T_j/T_r) Psi_T,i ]

The original has factor 1 instead of 2 for (nT_i)_jk in the dependent convention only; see section 14.

A "constant" reducing function (T_r and rho_r independent of x) is used by the cubic backends: Psi_rho = 1, Psi_T = 0,
all composition derivatives 0.

## 3. Excess (departure) terms

### 3.1 Shapes

`alphar_ij` is one of three published shapes (`Exc.h:108-214`). The first `Npower` coefficients are the plain or
exponential terms, the rest are the bell-shaped ones.

| Type in the data | Terms k <= Npower | Terms k > Npower |
|---|---|---|
| `GERG-2008` | `n delta^d tau^t` | `n delta^d tau^t exp(-eta (delta - epsilon)^2 - beta (delta - gamma))` |
| `Gaussian+Exponential` | `n delta^d tau^t exp(-delta^l)` (l = 0: no exponential) | `n delta^d tau^t exp(-eta (delta - epsilon)^2 - beta (tau - gamma)^2)` |
| `Exponential` | all terms `n delta^d tau^t exp(-delta^l)` (l = 0: no exponential) | none |

Note the GERG shape: the second bracket is LINEAR in (delta - gamma), and tau does not appear in the exponential.
All coefficient arrays must have equal length and Npower must not exceed it, otherwise a value error is raised.

A pair with |F| < eps gets an identically zero term. Its derivative values are all 0.

### 3.2 Composition derivatives

With `E_ij = F_ij alphar_ij` (or any tau/delta derivative of it), independent convention:

    excess              = sum_{i<j} x_i x_j E_ij
    d excess / dx_i     = sum_{k != i} x_k E_ik
    d2 excess / dx_i dx_j = E_ij  (i != j),  0 (i == j)
    all third derivatives = 0

The dependent convention follows from the operator of section 2.4. Several dependent mixed derivatives are
not implemented in the original and raise "xN_flag is invalid" (`Exc.h:489-771`); none is needed by the solvers below.

## 4. Binary-pair data

### 4.1 Files

| File (under `dev/mixtures`) | Content |
|---|---|
| `mixture_binary_pairs.json` | one record per pair and model: `CAS1, CAS2, Name1, Name2, BibTeX, F, function` and either `betaT, gammaT, betaV, gammaV` or `xi, zeta` |
| `mixture_departure_functions.json` | named departure functions: `Name, aliases, BibTeX, type, n, d, t` plus `Npower, eta, epsilon, beta, gamma` and/or `l` |
| `predefined_mixtures.json` | named blends: `name, fluids, mole_fractions` |

All three are compiled into the original library.

### 4.2 Loading rules (`Par.cpp:127-241`)

1. The key is the pair of CAS numbers sorted by ordinal string comparison.
2. If sorting swapped the pair, the names are swapped and `betaT`, `betaV` are replaced by their reciprocals.
   gammas are symmetric.
3. `function` is only required and stored when |F| > eps.
4. If `xi` and `zeta` are both present the record is of type `Lemmon-xi-zeta`; otherwise, if the four GERG
   parameters are present it is `GERG-2008`; otherwise a message is printed and the record is skipped.
5. The shipped file deliberately holds more than one model for a few pairs. **The LAST record in document
   order is the one in force.** Earlier ones are kept but never read.
6. Data supplied at run time first forces the shipped data to load. A pair that already exists is then an error
   unless the setting `OVERWRITE_BINARY_INTERACTION` is on, in which case the new record replaces everything.

Departure functions are stored under their name and every alias. A repeated name is an error unless
`OVERWRITE_DEPARTURE_FUNCTION` is on. Text containing `#MXM` is parsed as a REFPROP HMX.BNC file
(`Par.cpp:694-838`): the `#BNC` block gives betaT, gammaT, betaV, gammaV, Fij and a three-letter model per pair;
each `#MXM` block gives a departure function (3 power columns: GERG shape with zero bell parameters unless special terms exist;
4 power columns: exponential shape).

### 4.3 Lemmon xi/zeta records

From Lemmon et al., J. Phys. Chem. Ref. Data 29 (2000) 331 (dry air) and Lemmon and Jacobsen, 33 (2004) 593 (HFC blends);
converted exactly to the GERG form (`Red.h:754-773`):

    beta_T = beta_v = 1
    gamma_T = (T_c1 + T_c2 + xi) / (2 sqrt(T_c1 T_c2))
    gamma_v = (v_c1 + v_c2 + zeta) / ( (1/4) (v_c1^(1/3) + v_c2^(1/3))^3 )

with xi in K, zeta in m3/mol and the pure-fluid reducing constants.

### 4.4 Building a mixture (`Par.cpp:604-692`)

For each ordered pair (i, j): sort the CAS numbers, look up the record in force (missing pair: error
`Could not match the binary pair [CAS1,CAS2] - for now this is an error.`), apply the reciprocal of beta if the CAS of
component i is not the first of the sorted pair, set F_ij, and attach the departure function named `function`.
Parameters are resolved when the mixture is created; later changes to the library do not affect existing mixtures.

### 4.5 Estimation rules for missing pairs (`Par.cpp:243-328`)

| Rule name | gamma_T | gamma_v | betas | F |
|---|---|---|---|---|
| `linear` | `0.5 (T_c1 + T_c2)/sqrt(T_c1 T_c2)` | `4 (1/rho_c1 + 1/rho_c2)/(rho_c1^(-1/3) + rho_c2^(-1/3))^3` | 1 | 0 |
| `Lorentz-Berthelot` | 1 | 1 | 1 | 0 |

`linear` uses the pure-fluid T_critical and rhomolar_critical outputs, not the reducing constants. Fluids can be given by name or
by CAS number (an identifier with exactly two hyphens is taken as a CAS number). An existing pair is an error unless
overwriting is enabled. Any other rule name is an error.

### 4.6 Reading and writing single parameters

`get_mixture_binary_pair_data(CAS1, CAS2, key)` returns text, numbers as `%0.16g`; keys are `name1, name2, BibTeX,
function, type, F, xi, zeta, gammaT, gammaV, betaT, betaV`. The CAS numbers must be in sorted order; otherwise the error text says the
order is backwards. `set_mixture_binary_pair_data` only changes numeric keys that already exist in the record.
On a live mixture, setting betaT or betaV for (i, j) also sets the reciprocal for (j, i). For `F` and the departure function see section 5.

### 4.7 Predefined mixtures

Each blend is available as `NAME.mix` and as its fully upper-cased form. Composition is in mole fractions.

Setting F or the departure function on a live mixture also updates the saturated-phase states and invalidates the density solver tables. The live-mixture form of the simple mixing rules (`Mix.cpp:423-452`) sets
only the betas and gammas; unlike the library form in 4.5 it leaves F unchanged.

## 5. Ideal part, gas constant, limits (`Mix.cpp:665-687, 1453-1473, 4089-4271`)

    alpha0 = sum_i x_i (R_i/R) [ alpha0_oi(tau_i, delta_i) + ln x_i ]
    tau_i = tau T_c,i/T_r = T_c,i/T        delta_i = delta rho_r/rho_c,i = rho/rho_c,i

`T_c,i`, `rho_c,i` here are the CRITICAL constants of the component, not the reducing constants used in section 2. ln x_i is replaced by 0 when |x_i| <= eps.
Derivatives: each tau derivative multiplies the term by T_c,i/T_r and each delta derivative by rho_r/rho_c,i. The third order is available one derivative at a time only.

Mixture gas constant: `R_U_CODATA` = 8.31446261815324 when `NORMALIZE_GAS_CONSTANTS` is on (default), else sum x_i R_i. A pure fluid keeps its own R. R_i/R therefore differs slightly from 1 for most
components, and alphar carries no such ratio.

Molar mass, Tmin, Tmax and pmax of a mixture are mole-fraction weighted sums over the components. Mole fractions are not normalised by the library.

**Fugacity coefficient** in the two-phase region: Q = 0 or 1 (within eps) gives the saturated phase; any other Q is an error. **Fugacity and chemical potential** there: Q-weighted mean of both phases.

    mu_i = R T [ alpha0_oi(T_c,i/T, rho/rho_c,i) + 1 + ln x_i + alphar + na_i ]

(no R_i/R factor, see section 14.)

**Excess properties** at (T, p): mixture value minus sum x_i (pure value at T, p), plus the ideal mixing term: `g: - x_i (g_i + R T ln x_i)`, `s: - x_i (s_i - R ln x_i)`; h, u and v without one; excess a = u_E - T s_E.

## 6. Composition derivatives needed by the solvers

All functions are of (tau, delta, x) or (T, rho, x). Subscripts d, t, x_i mean partial derivatives of alphar.
Sums over k run over all N components (independent convention).

### 6.1 Fugacity and volume derivatives

    na_i := n d(alphar)/dn_i|T,V = delta a_d Psi_rho,i + tau a_t Psi_T,i + a_xi - sum_k x_k a_xk
    ln phi_i = alphar + na_i - ln(1 + delta a_d)
    f_i     = x_i rho R T exp(alphar + na_i)

    dp/dT|v,n      = rho R (1 + delta a_d - delta tau a_dt)
    dp/drho|T,n    = R T (1 + 2 delta a_d + delta^2 a_dd)
    n dp/dV|T,n    = -rho^2 dp/drho|T,n
    n dp/dn_i|T,V  = rho R T [ 1 + delta a_d (1 + Psi_rho,i)
                       + delta ( delta a_dd Psi_rho,i + tau a_dt Psi_T,i + a_dxi - sum_k x_k a_dxk ) ]
    vhat_i         = -(n dp/dn_i)/(n dp/dV)            (partial molar volume)

    (na_i)_t = delta a_dt Psi_rho,i + (tau a_tt + a_t) Psi_T,i + a_txi - sum_k x_k a_txk
    (na_i)_d = (a_d + delta a_dd) Psi_rho,i + tau a_dt Psi_T,i + a_dxi - sum_k x_k a_dxk

    d ln phi_i/dT|p,n = -(tau/T)(a_t + (na_i)_t) + 1/T - vhat_i/(R T) dp/dT|v,n
    d ln phi_i/dp|T,n = vhat_i/(R T) - 1/p
    d ln f_i/dT|p,n   = d ln phi_i/dT|p,n
    d ln f_i/dp|T,n   = d ln phi_i/dp|T,n + 1/p
    d ln f_i/dT|rho,n = (1/T)(1 - tau a_t - tau (na_i)_t)
    d ln f_i/drho|T,n = (1/rho)(1 + delta a_d + delta (na_i)_d)

(`Der.cpp:6-273, 495-513, 717-734`; GERG-2004 eqs. 7.29-7.64.)

### 6.2 Composition derivative at constant T and p

    (na_i)_j|tau,delta = delta a_dxj Psi_rho,i + delta a_d dPsi_rho,i/dx_j
                       + tau a_txj Psi_T,i + tau a_t dPsi_T,i/dx_j
                       + a_xixj - a_xj - sum_k x_k a_xjxk
    delta_xj = -(delta/rho_r) rho_j        tau_xj = T_j / T          (at constant T, V)
    L_ij = (na_i)_j|tau,delta + delta_xj (na_i)_d + tau_xj (na_i)_t
         + a_d delta_xj + a_t tau_xj + a_xj
    dp/dx_j|T,V = rho R T [ delta_xj a_d + delta ( a_dd delta_xj + a_dt tau_xj + a_dxj ) ]
    d ln phi_i/dx_j|T,p = L_ij - vhat_i/(R T) dp/dx_j|T,V

(`Der.cpp:175-216, 308-331`; Gernert thesis eqs. 3.115-3.134.)

`d ln f_i/dx_j|T,p` adds the ideal term: independent convention `delta_ij/x_i`; dependent convention `delta_ij/x_i` for i < N
and `-1/x_N` for i = N. **Do not** use the fugacity derivative where a mole-number Hessian is built; use
the coefficient derivative with the projection `n d ln phi_i/dn_j = d ln phi_i/dx_j - sum_k x_k d ln phi_i/dx_k`.
The original once made this mistake and published false splits (`Der.cpp:56-88`).

`d ln f_i/dx_j|T,rho` (dependent convention only, `Der.cpp:89-119`):

    = T_j/T ( -1/tau + a_t + (na_i)_t ) - (rho_j/rho_r)(1 + delta a_d + delta (na_i)_d)
      + rho_j/rho_r + T_j/T_r + ideal term + a_xj + (na_i)_j|tau,delta

### 6.3 Criticality matrices L* and M*

Defined in Gernert et al. (2014) and Bell and Jaeger, J. Res. NIST 121 (2016) 238. Independent convention:

    nA_ij   = n d ln f_i/dn_j|T,V = delta_ij/x_i + na_j + n d(na_i)/dn_j       (delta term 0 if x_i <= eps)
    n d(na_i)/dn_j = (na_i)_d nd_j + (na_i)_t nt_j + (na_i)_j - sum_k x_k (na_i)_k
    nd_j = n d delta/dn_j = delta Psi_rho,j          nt_j = n d tau/dn_j = tau Psi_T,j
    n2A_ijk = n d(nA_ij)/dn_k - nA_ij

    L*  = [nA_ij]           (upper triangle computed, mirrored)
    M*  = L* with its last row replaced:  M*_{N,i} = trace( adj(L*) . [n2A_jki]_{jk} )

`n d(G)/dn_k` of any G(tau, delta, x) is `G_t nt_k + G_d nd_k + G_k - sum_m x_m G_m`. All needed tau, delta and x derivatives of (na_i),
nd and nt follow by differentiating the expressions above; the source writes each one out
(`Der.cpp:339-838`). They need alphar derivatives up to fourth order. The derivative dM*/dX (X = tau or delta) has last row

    trace( [n2A_jki] . d adj(L*)/dX + adj(L*) . [d n2A_jki/dX] )

`adj` is the adjugate matrix, not inverse times determinant, so it is valid when det(L*) = 0.
Evaluate shared sums once per row: the naive nesting costs N^7 (`Der.h:293-304`).

### 6.4 Helmholtz energy density

`psi = rho R T alpha` and its first and second derivatives with respect to delta, tau and x_i are provided (`Der.cpp:1224-1312`). They
are plain derivatives of `R rho_r T_r (delta/tau) alpha(tau, delta, x)`. They are used by tests and tracing tools, not by the flashes here.

---

## 7. Building blocks for phase equilibrium

### 7.1 Wilson K-factors (`Vle.h:68`)

    ln K_i = ln(p_c,i/p) + 5.373 (1 + omega_i)(1 - T_c,i/T)

### 7.2 Rachford-Rice

    g(beta) = sum_i z_i (K_i - 1)/(1 - beta + beta K_i),  beta = vapour mole fraction
    g0 = sum z_i (K_i - 1),   g1 = sum z_i (1 - 1/K_i)
    x_i = z_i/(1 - beta + beta K_i),   y_i = K_i x_i   (then each normalised to sum 1)

If g0 < 0 then beta = 0; else if g1 > 0 then beta = 1; else solve. The Michelsen paths use exactly 100 bisections on
[0, 1] and return the last midpoint (`Vle.cpp:1906`). The legacy path uses Brent (x tolerance eps, y tolerance 1e-10, 100 iterations).

### 7.3 First guess for a saturation state (`Vle.h:271-378`)

Preconditioner from mole-fraction weighted averages of T_c, p_c, T_triple and p_triple:

    T given: p = exp( ln(pc/pt)/(Tc - Tt) (T - Tt) + ln pt )
    p given: T = 1/( 1/Tc - (1/Tt - 1/Tc)/ln(pc/pt) ln(p/pc) )

If a triple value is missing the result is the "huge" sentinel. Wilson then refines:

* T given and |Q| < 1e-12: `p = sum z_i p_c,i exp(5.373 (1+omega_i)(1 - T_c,i/T))`.
* T given and |Q-1| < 1e-12: `p = 1 / sum( z_i / (p_c,i exp(...)) )`.
* Otherwise solve g(Q) = 0 with Brent, on p in [1, 1e9] Pa or T in [50, 10000] K, tolerances 1e-10 and 1e-10, 100 iterations;
  if that throws, use a secant from the preconditioner (step 0.001, tolerance 1e-10, 100 iterations), or rethrow if the preconditioner is invalid or negative.

The K-factors at the solution are kept.

### 7.4 Successive substitution at fixed vapour fraction (`Vle.cpp:1142`)

Used by PQ and QT. Liquid is imposed on the x phase, gas on the y phase.

1. x, y from K, normalised. Starting densities from the SRK cubic; the liquid one is volume-shifted (Peneloux, as in Horstmann et al., 2005):
   `1/rho = 1/rho_SRK - sum_i z_i 0.40768 (R T_c/p_c)(0.29441 - p_c/(rho_c R T_c))` with R = 8.3144598.
2. Solve both densities at (T, p) from those guesses.
3. Loop: refine densities from the previous ones; `K_i = phi_i^L/phi_i^V`;
   `f = sum z_i (K_i-1)/(1-Q+Q K_i)`; `df = sum K_i z_i/(1-Q+Q K_i)^2 (dlnphi_i^L - dlnphi_i^V)` with the derivative in T (p given)
   or in p (T given). Step = -f/df. If |df| <= 1e-14: step = -f when |f| <= 1e-12, else error.
   T is updated with the full step. p is updated with the full step, or with a tenth of it when |step| > 0.05 p.
   Recompute x and y from K.
4. Stop when |f| <= 1e-12 or when the counter (starting at 1) reaches the caller's step limit. More than 50 is an error.
5. Refine both densities once more and return T, p, densities, x, y.

### 7.5 Newton solver for bubble and dew points (`Vle.cpp:1354-1582`)

Unknowns: the first N-1 mole fractions of the incipient phase (vapour for a bubble point, liquid for a dew point) and one more
variable. Dependent composition convention. Residuals `r_i = ln f_i^L - ln f_i^V`.

| Imposed | Extra unknown(s) | Jacobian columns |
|---|---|---|
| p | T | composition: +/- d ln f_i/dx_j at T,p of the incipient phase; T: difference of d ln f_i/dT at p |
| T | p | the same, with d ln f_i/dp at T |
| rho_vapour | T and rho_liquid | composition at T,rho; d ln f_i/dT at rho (difference); d ln f_i^L/drho; extra row p^L - p^V with its derivatives |

After the densities are solved, p is replaced by the mean of the two phase pressures. Full Newton steps (column-pivoted QR), no damping.
Loop while `norm2(r) > 1e-7` AND `min |relative step| > 1000 eps`, at most Nstep_max (default 30); reaching the limit is an error.
Because the second test uses the SMALLEST relative step and the residual is that of the state before the last step, the loop
can stop with a residual slightly above 1e-7. Matching this rule matters for matching envelope points in the last digits.

### 7.6 Newton solver for an interior vapour fraction (`Vle.cpp:1584-1882`)

Unknowns ln K_i and T (p given) or p (T given). x and y are always rebuilt from K, so the material balance holds identically; this
keeps trace components accurate. With `D_i = 1 - Q + Q K_i`:

    r_i = ln K_i - (ln phi_i^L - ln phi_i^V),   r_{N+1} = sum z_i (K_i - 1)/D_i
    J_ij = delta_ij - [ dlnphi_i^L/dx_j (-x_j Q K_j/D_j) - dlnphi_i^V/dx_j y_j (1 - Q K_j/D_j) ]
    J_i,N+1 = -(d ln f_i^L/dS - d ln f_i^V/dS),  S = T or p
    J_N+1,j = z_j K_j/D_j^2,   J_N+1,N+1 = 0

* The seed must have strictly positive x and y (error otherwise); K_i = y_i/x_i.
* One common damping factor limits |d ln K_i| to 2 and the relative change of S to 0.2. Update K_i by `exp(step)`.
* Loop while `norm2(r) > 1e-9` and the LARGEST relative step > 1000 eps; reaching Nstep_max is an error.
* Re-evaluate at the end; a non-finite residual or norm above 1e-7 is an error.
* Reject the trivial solution: error unless max|ln K_i| > 1e-6.
* Normalise x and y, re-solve both densities at (T, p) and publish those.

### 7.7 Successive substitution at fixed T and p with density guesses (`Vle.cpp:1921`)

Per step: solve both densities near their guesses; new K = phi^L/phi^V; if any K or ln K is not finite restore the last densities and stop;
Rachford-Rice; new x and y normalised; stop (not on the first step) when max|change of ln K| < tol.

### 7.8 Wilson split seed (`Vle.cpp:1984`)

K from Wilson. If "require bracket" is set, return "no split" unless g0 > 0 and g1 < 0. beta from Rachford-Rice, or 0.5 when not bracketed. Densities
of x and y from the global density solver (failure means "no split"). Then section 7.7 with the given number of steps, tol 1e-6.
Return "split" only if max|x_i - y_i| >= 1e-6.

### 7.9 Guarded density solve (`Vle.cpp:2162-2293`)

*Guarded global solve*: take the global (lowest Gibbs energy) density root. If dp/drho <= 0 there, also solve the liquid-imposed and
gas-imposed roots, keep those with dp/drho > 0 and |p(rho)/p - 1| <= 1e-6, and take the one with the lowest molar Gibbs energy; if none qualifies keep the
global root. Record that a replacement took place.

*Warm solve*: if a previous density exists, run the local solve from it. Accept the result if it is within a factor `max_jump` (2.0 by default,
1.5 in flash-first and in the phase-split solver) of the previous one, has dp/drho > 0, and all fugacity coefficients are finite and positive with a finite logarithm. Otherwise use the
guarded global solve. A root rejected only for dp/drho counts as a guard replacement.

*Same branch*: two densities are on the same branch when their ratio is below 1.5 either way; an unknown density counts as the same.

---

## 8. Stability analysis

Selected by the integer setting `MIXTURE_STABILITY_ALGORITHM`: 0 = legacy, anything else = Michelsen (see 8.6 for the default).
References: Michelsen, Fluid Phase Equilib. 9 (1982) 1 and 21; Michelsen and Mollerup, *Thermodynamic Models*, 2007, ch. 9 and 12;
Gernert et al. (2014) section 3.1.

### 8.1 Feed (`Vle.cpp:2413-2479`)

Density from the guarded global solve; if that throws, solve with gas imposed. `d_i = ln z_i + ln phi_i(z)`, or -1e30 when z_i = 0. Wilson K gives g0, g1, and
the least (Kmin) and most (Kmax) volatile components among those with z_i > 0.

### 8.2 Flash first

Only if g0 > 0 and g1 < 0. Three steps: K must still bracket (else give up); beta by bisection; x, y normalised; warm guarded densities (max_jump 1.5; liquid
imposed on x, gas on y); K = phi^L/phi^V. Then

    tpdL = sum x_i (ln x_i + ln phi_i^L - d_i),  tpdV likewise,  dG = (1 - beta) tpdL + beta tpdV

If dG, tpdL or tpdV < -1e-7 the feed is **unstable**; the split phases, their densities and beta are returned as the start for the split solver. Any
failure just moves on.

### 8.3 Trial phases

1. Vapour-like Y_i = z_i K_i. 2. Liquid-like Y_i = z_i/K_i.
3. Only if Kmax/Kmin > 1e3: one nearly pure trial, Y = 1 for one component, 1e-6 for the other present ones. If g0 <= 0 it is the most
   volatile component as vapour, otherwise the least volatile as liquid.

Densities are warm-started per trial (max_jump 2.0). The nearly pure vapour trial starts from p/(R T). The nearly pure liquid trial has liquid imposed and starts
from the liquid-imposed root.

For each Wilson trial: up to 4 loops of two substitution steps plus one extrapolation. A nearly pure trial does one single step.
One step, with y = Y/sum(Y):

    e_i  = d_i - ln phi_i(y) - ln Y_i                 (ln Y uses max(Y, 1e-300))
    tm   = 1 + sum Y_i ( ln Y_i + ln phi_i - d_i - 1 )
    E    = sum Y_i e_i^2                               (old Y)
    Y_i <- exp( d_i - ln phi_i(y) )

Decisions in this order:

1. Y not finite, or sum(Y) not positive: trial aborted, verdict "uncertain".
2. Density solve fails: leave the substitution and go to the minimiser.
3. tm < -1e-7: **unstable**. The updated, normalised Y is the new phase and z the other. Both densities are recorded.
4. max|e_i| < 1e-7: trial stable (if everything is finite).
5. With the updated Y: `dist2 = |sum(Y_i + z_i - 2 sqrt(Y_i z_i))|`, `curv = -sum (Y_i - sqrt(Y_i z_i)) e_i`. If the trial density is on the feed's branch and
   sqrt(dist2) < 0.1 and curv > 0 and tm/curv > 0.8: trivial solution, trial stable.

Extrapolation after two steps: `r = sqrt(E2/E1)`, replaced by 0.95 when not finite, negative or >= 0.95; `ln Y_i += r/(1-r) e_i` (skipped if E1 = 0).

A trial not decided: nearly pure ones are dropped; the others go to the minimiser (8.4).

### 8.4 Second-order minimiser (`Vle.cpp:2865`)

Variables a_i = 2 sqrt(Y_i). At most 20 outer iterations, at most 20 inner.

    s_i = ln Y_i + ln phi_i - d_i   (0 if z_i = 0)
    g_i = -s_i a_i/2,   obj = 1 + sum Y_i (s_i - 1)
    H_ij = (a_i/2)(a_j/2)/sum(Y) [ dlnphi_i/dx_j - sum_k y_k dlnphi_i/dx_k ] + delta_ij (1 + s_i/2)

(lower triangle computed, mirrored). Converged when max|g_i| < 1e-7: unstable if obj < -1e-7. Otherwise solve `(H + lambda I) da = g`, trust radius initially 0.25, lambda = 0:

* a component that would become non-positive is moved by -0.9 a_i instead;
* if |da| > radius and lambda = 0: lambda = |da|/radius - 1, retry;
* density failure, or obj increases by more than 1e-12: radius = |da|/3, lambda = 0, retry;
* new obj < -1e-7: unstable, stop;
* otherwise accept. ratio = actual/predicted change with predicted = da.H.da/2 - da.g. ratio < 0.25: radius = |da|/2; ratio > 0.75 and lambda > 0: radius = 2|da|; else radius = |da|. lambda = 0.

Failure (no accepted step, density failure at the start, 20 iterations) makes the trial "uncertain". The densities of the phases are not recorded on this path.

### 8.5 Opposite-branch trial (`Vle.cpp:2317-2411, 2812-2849`)

Runs only when the setting `CHEBYSHEV_DENSITY_SOLVER` is on and nothing was found. Take the Wilson trial that stands for the other phase (vapour trial if rho_feed > rho_r(z),
else liquid trial). If its substitution ended on the feed's branch, and the feed's isotherm does not lack a root on the other branch,
repeat the substitution with the density forced to the other branch (all-roots Chebyshev solver only). At most 3 evaluations, with one extrapolation
after two. Any missing, unstable or same-branch root, p mismatch above 1e-6, or tm < -1 means "no evidence". tm < -1e-7 means unstable.

If nothing is found the verdict is stable, flagged "uncertain" if any trial was uncertain.

### 8.6 Legacy algorithm (`Vle.cpp:2051-2143, 3077-3217`)

Wilson split, three substitution steps with global densities, then: if beta is strictly between eps and 1 - eps, evaluate the tangent plane distances of x and y against the feed and the Gibbs
change; any below -eps means unstable. Otherwise iterate the trials z K and z/K up to 100 times: stable if either sum|X_i - z_i| < 1e-2 (X before normalisation);
unstable if either tpd < -1e-12; after 100 steps unstable if either sum exceeds 0.25.

Setting defaults: `MIXTURE_STABILITY_ALGORITHM` = 1, `CHEBYSHEV_DENSITY_SOLVER` = on, `PHASE_ENVELOPE_STARTING_PRESSURE_PA` = 100, all `OVERWRITE_...` off, `HENRYS_LAW_TO_GENERATE_VLE_GUESSES` off (`include/CoolProp/detail/configuration_keys.h`).

---

## 9. PT flash of a mixture (`Flash.cpp:45-562`)

### 9.1 Order of decisions

1. **A closed phase envelope exists and no single phase is imposed**: classify the point with the envelope (section 12.5).
   Outside: gas if T is above the closest envelope point, else liquid; solve that root, on failure the other one. Inside: start the split solver (9.4) from the
   x, y and densities of the closest envelope point. Any exception falls through to step 2.
2. **A phase is imposed**: solve the density on that root and report the imposed phase, Q = -1.
3. **Blind flash**: stability test (8).
   * Stable: try the Wilson seed (7.8) with 10 steps; the bracket is required unless the verdict was uncertain. If it yields a split, go to 9.2, else single phase (9.5).
   * Unstable: run the split solver from the phases the test returned, using the recorded densities as warm starts, and beta if flash-first found it (else 0.5).

### 9.2 Speculative split (Wilson seed)

beta seed = (z_k - x_k)/(y_k - x_k) for the component k with the largest |y - x|, if it lies in (0, 1). Solve; accept if verified at 1e-7. Otherwise restore the seed and
accept it if verified at 1e-4. Otherwise single phase.

**Verification at tolerance t**: max|x_i - y_i| >= max(1e-6, t); |(1-beta) x_i + beta y_i - z_i| <= 1e-6 for every i; both phase pressures within 1e-3 (relative) of p; and
max |ln f_i^L - ln f_i^V| <= t over components with x_i and y_i >= 1e-12.

### 9.3 Proven instability whose split solver fails

1. If the instability came from flash-first: rerun the stability test without flash-first. If that finds a trial, solve from it with beta = 0.5; success is published. If it finds
   none, keep the flash-first split for step 3.
2. If the failure was not the "did not converge" kind and the instability does not depend on the nearly pure trial, the opposite-branch trial, the density guard or an unreproduced flash-first split: **rethrow**.
3. Recovery: refine the phases with 7.7 (80 steps, tol 1e-11, no phase imposed), beta from the seed formula, accept if 0 < beta < 1 and verified at 1e-4.
4. Otherwise single phase.

### 9.4 Split solver

Input: x, y (phases of the seed), beta, optional warm densities, T, p. `Vle.cpp:3276-4291`. The legacy setting uses 9.4.6 instead.
A failure is one of two kinds, and section 9.3 treats them differently: **non-convergence** (flagged) and **any other error**.

#### 9.4.1 Start

`ln K_i = ln max(y_i / max(x_i, 1e-300), 1e-300)`. A non-finite x, y or ln K is non-convergence.

#### 9.4.2 Rachford-Rice in this solver

Newton with a bisection safeguard, at most 50 iterations, starting from the current beta (0.5 when it is not in [0, 1]).
`K_i = exp(min(ln K_i, 350))`. Move the lower bound up when g > 0, otherwise the upper bound down. Stop when |g| < 1e-11. A Newton step that is not finite or
not strictly inside the bracket is replaced by the midpoint. Stop (without applying the step) when |change| < 1e-11.
Then compute x and y and normalise each. Outside the two-phase window beta drifts to a bound; there is no early exit.

#### 9.4.3 Stage 1: substitution with extrapolation

Densities: warm guarded solve with max_jump 1.5 (7.9). If that throws, use the lowest-Gibbs qualified phase-specified root; if there is none, the density is lost.

At most 4 loops. Each loop:

1. Two steps: Rachford-Rice, densities, `e_i = ln phi_i^L - ln phi_i^V - ln K_i`, `E = sum z_i e_i^2`, ln K_i += e_i. Finished when max|e_i| < 1e-7.
   A NaN is non-convergence; a lost density is another error.
2. If E1 > 0 and `r = sqrt(E2/E1)` is in (0, 1): try `ln K_i += r/(1-r) e_i` and one further step. Keep it only if its E is less than E2; otherwise restore ln K, x, y, beta and densities (including the warm starts).

After the loops: one more Rachford-Rice and density evaluation.

#### 9.4.4 Stage 2: Gibbs energy minimisation

Variables: vapour amounts v_i = beta y_i; l_i = z_i - v_i. V = beta, L = 1 - beta.

    G    = L sum x_i (ln x_i + ln phi_i^L) + V sum y_i (ln y_i + ln phi_i^V)
    g_i  = V L (ln f_i^V - ln f_i^L)
    H_ij = V [P_ij^L] + L [P_ij^V] - 1 + delta_ij (V/x_i + L/y_i),   P_ij = dlnphi_i/dx_j - sum_k x_k dlnphi_i/dx_k
    D_i  = sqrt( z_i / max(x_i y_i, 1e-300) )       (1 if it underflows)
    solve (H_ij/(D_i D_j) + lambda I) u = -g_i/D_i,    dv_i = u_i/D_i

Two passes with initial trust radius 1.0 and then 0.2; at most 50 outer and 40 inner iterations each. Converged when max|ln f_i^V - ln f_i^L| < 1e-9 (tested before
each step).

Inner iteration, starting from lambda = 0:

* smallest eigenvalue of the shifted matrix m < 1e-8: lambda += 2e-8 - m, retry;
* |u| > radius: lambda = 3 lambda if lambda > 0, else (|u|/radius - 1) max(m, 1e-3), retry;
* scale the whole step so that each amount stays inside (0, z_i), going at most 99 % of the way to a bound;
* if a phase vanishes or the trial is not finite: give up this outer step;
* densities by the guarded global solve (no warm start). Accept when G_new < G_old + 1e-12; if |u| > 0.8 radius then radius = min(2 radius, 1000);
* rejected: radius = |u|/2 (stop when < 1e-10), lambda = 0.

If no step is accepted, that pass ends.

#### 9.4.5 Stage 3: Newton on the minority phase

Only if stage 2 did not converge. It exists because the stage 2 gradient vanishes with beta (1 - beta).
References: Michelsen (1982b) eqs. 14-17; Murray (1972).

* The minority phase is the liquid if beta >= 0.5, else the vapour. Its first composition w is the ORIGINAL seed phase; if max|w_i - z_i| < 1e-3 use Wilson, w ~ z/K (liquid) or z K (vapour).
* Unknown amounts a_i of the components with z_i > 0. Start: a_i = c w_i with c = min(1e-3, 0.5 min z_i/w_i); a_i = 1e-6 z_i when w_i = 0.
* Every evaluation uses cold guarded densities for both phases. All of 0 < a_i < z_i is required.
* Gradient `ln f_i^min - ln f_i^maj`; Hessian `(1/A)[F_ij^min - sum_k x_k F_ik^min] + (1/B)[same for the majority]`, F = d ln f_i/dx_j (independent), A = sum a, B = 1 - A; symmetrised.
* Direction from the eigen-decomposition with every eigenvalue replaced by max(|lambda|, 1e-10 |lambda|max).
* Scale to the boundary times (1 - 1e-10); Armijo backtracking (constant 1e-4, halving, at most 40 tries).
* At most 100 iterations and 500 evaluations. Stop when the residual < 1e-9; or when it is < 1e-5 and its best value has not improved by 0.1 % in 3 iterations; or when A or B <= 1e-14; or A < 1e-6 with residual > 1e-5.
* Accept only if ALL hold: residual <= 1e-5; max|x-y| >= 1e-4; 1e-10 < beta < 1 - 1e-10; G < G(feed) - 1e-10 with G(feed) from the lowest-Gibbs feed root (it must exist); rho_L > rho_V. Otherwise restore the state from stage 2.

#### Final gate (all stages)

If rho_L < rho_V swap the phases and set beta = 1 - beta. Recompute the residual on the state to be returned. Non-convergence when max|x-y| <= 1e-7, or when the residual is >= 1e-9 and
not (residual <= 1e-5 and max|x-y| >= 1e-4).

#### 9.4.6 Legacy solver (`Vle.cpp:4293-4398`)

Newton on the first N-1 mole fractions of both phases (dependent convention): N equations ln(f_i^L/f_i^V) = 0 and N-2 equations
stating that (z_i - x_i)/(y_i - x_i) is equal for all components. Stops when the residual norm <= 1e-9 or the smallest relative step <= 1000 eps; 30 iterations at most. beta from the component with
the largest |y_i - x_i|, or 0 if that is below 10 eps.

### 9.5 Publishing

beta < 1e-10: single phase at the liquid density. beta > 1 - 1e-10: single phase at the vapour density. Both get Q = -1 and are labelled gas if rho < rho_r, else liquid.
Otherwise two-phase with Q = beta and `1/rho = beta/rho_V + (1 - beta)/rho_L`.

**Single phase density**: with the Chebyshev solver on, take its stable root. If it has no answer: solve the SRK cubic for a gas and a liquid root. If both exist and differ by more than
1e-3 relative, solve both EOS roots and keep the one with the lower Gibbs energy (liquid on a tie), or the only one that solved. Otherwise solve one side: liquid if the SRK root exceeds
the SRK critical density `3 Omega_b / b` (Omega_b = 0.086640349964957721589, b = SRK covolume), else gas, and the other side if that throws. Label by rho versus rho_r.

## 10. PQ and QT flashes of a mixture (`Flash.cpp:1275-1383, 1602-1740`)

Order of attempts. Each fallback records a warning text in the global string `warnstring`; none of them throws.

1. If a phase envelope has been built (closed or not): the envelope-guided solve (10.1). On failure restore T and p and continue.
2. Preconditioner, then Wilson (7.3), then successive substitution at fixed Q (7.4) with at most 10 steps for PQ and 20 for QT.
3. If 1e-10 < Q < 1 - 1e-10: the two-phase Newton solver (7.6), 30 steps. It enforces the material balance.
4. Otherwise, or if step 3 failed: the bubble/dew Newton solver (7.5), 30 steps, bubble point if Q < 0.5. For an interior Q this fallback answers a
   different question (no material balance), hence the warning.
5. Result: two-phase; T from the liquid state; p from the vapour state; `1/rho = Q/rho_V + (1-Q)/rho_L`.

Q outside [0, 1] is an input error. The result pressure of a PQ flash is the EOS pressure of the vapour, so it differs from the input in the last digits.

If `HENRYS_LAW_TO_GENERATE_VLE_GUESSES` is on and |Q - 1| < 1e-10 (PQ only), the K-factors are first replaced by estimates from Henry's constants in water (Fernandez-Prini et al.,
J. Phys. Chem. Ref. Data 32 (2003) 903): `k_H = p_sat,water(T) exp( A/Tr + B t^0.355/Tr + C Tr^-0.41 exp(t) )`, Tr = T/647.096, t = 1 - Tr, x_i = y_i p/k_H. A, B, C per gas are in `Flash.cpp:1386-1489`.
They change only the starting point.

**With user guesses** (`Flash.cpp:1743-1826`): only Q = 0 or 1 (within 1e-10); the bubble/dew Newton is started directly from the guessed x, y, densities and T or p. For PT with a density guess, one
local density solve is done; a mixture is always labelled gas.

### 10.1 Envelope-guided solve (`Flash.cpp:1828-2044`)

Needs at least 4 envelope points. Find the envelope segments that contain the given p or T (12.5).

* |Q| or |Q-1| < 100 eps: exactly one segment whose two end points both carry that Q is required. Interpolate (four-point cubic on the points i-1..i+2, i clamped to [1, n-3]) first
  rho_V as a function of the given variable, then T or p, rho_L and x as functions of rho_V. For a bubble point the envelope's "liquid" is the incipient vapour: exchange roles. Then 7.5.
* Interior Q: exactly one segment with Q = 0 and one with Q = 1 are required. Interpolate both, mix the two states linearly with weight Q, do 5 steps of 7.7 and then 7.6.

### 10.2 Other input pairs

Density/quality, enthalpy/quality, entropy/quality, and density/pressure inputs raise "not ready for mixtures". See the flash document for the rest.

---

## 11. Phase envelope data

One list of points per quantity: T, p, ln p, rho, h, s of both phases, x_i, y_i, K_i, ln K_i and Q. All points are DEW points in the solver's sense: the "vapour" always has composition z and the "liquid" is the
incipient phase. Past the critical point the "vapour" is denser than the "liquid": these points form the bubble line.

## 12. Phase envelope construction (`Env.cpp`)

### 12.1 Start

p0 = setting `PHASE_ENVELOPE_STARTING_PRESSURE_PA`, Q = 1. Preconditioner, Wilson, successive substitution (at most 20 steps), then the dew-point Newton at fixed p. Afterwards every
point is solved with the vapour density imposed (7.5, third row).

### 12.2 March

`rho_V` is multiplied by `factor` (first value 1.05) at each step. n = points stored so far. First guess for T, rho_L and x_1..x_{N-1} as functions of rho_V:

| n | Guess |
|---|---|
| 0, 1 | previous solution unchanged (at n = 0, rho_V is not multiplied) |
| 2 | linear through the last 2 points |
| 3 | quadratic through the last 3 points |
| >= 4 | natural cubic spline through ALL points |

With the spline, if T differs from the linear extrapolation by more than 10 %, or any x_i leaves [0, 1], undo the density step, halve (factor - 1), count a failure and retry.

After the solve, reject the point when a value is not finite, |rho_L - rho_V| < 1e-3 mol/m3, p < 0, or T jumped by more than 100 K. On rejection: undo the density step; if fewer than 4 points exist, error
"Unable to calculate at least 4 points in phase envelope; quitting"; otherwise re-guess rho_L quadratically, halve (factor - 1), count a failure, retry.
**More than 5 consecutive failures end the construction silently**, leaving the envelope not "built".

After an accepted point with n >= 5, adapt the step from the number of Newton steps k: k > 10: (factor-1)/10; k > 5: (factor-1)/3; k <= 4: 2 (factor-1); k = 5: unchanged. Minimum factor 1.01. When |rho_L/rho_V - 1| < 4 the maximum is 1.1.
Then the failure count is reset.

### 12.3 End

When n > 4 and (p < p of the first point, or 1 - max x_i < 1e-9 in absolute value). The envelope is then "built", and "closed" only in the first case. Critical points are not used.

### 12.4 Refinement

Level "none": nothing. Otherwise every gap between neighbours with a density ratio change >= 0.25 or a pressure ratio change >= 0.5 (both 0.1 for "veryfine") is filled at 5 geometric steps, cubic guesses, Newton with density imposed. Failed
points are skipped.

**Finalisation** (called after building): "type I" if the last pressure is below the maximum. For type I, the points of maximum p and maximum T are located: cubic through four points around the largest value, root of its derivative as centre, then
Brent (tolerances eps and 1e-12, 100 iterations) within +/- 5 % in rho_V on dp/dT = 0 (or dT/dp = 0) along the line, and inserted in density order. If this fails, no point is inserted. The indices of the largest T and p are stored.

    dT/dp (sat) = sum_i x_i (d ln f_i/dp^V - d ln f_i/dp^L) / sum_i x_i (d ln f_i/dT^L - d ln f_i/dT^V)        x = incipient phase

### 12.5 Lookup

*Intersections of p or T (or h, s)*: all neighbours (i, i+1) that enclose the value, ends included.

*Inside test* for (A, B), here (p, T): if A exceeds its maximum: outside, with no closest point. No intersections: error. An odd number, or more than two: error. With two: take the four end-point values of B. If B is outside their range: outside, closest point = the nearest of the four.
Otherwise interpolate B on both branches (four-point cubic, with ln p as abscissa when A = p). B between them: inside, closest point = nearer branch. Else: outside, with no closest point. The PT flash treats "no closest point" and every error as "use the blind flash".

### 12.6 Pure fluids

40 temperatures from the triple point to T_c - 0.001 K on the vapour side, then 40 back down on the liquid side. Pseudo-pure fluids use extra breakpoints at the maximum saturation temperature and pressure (`Env.cpp:19-93`).

## 13. Critical points and spinodal (`Mix.cpp:4709-5057`, `Mix.h:345-354`)

L1 = det L*, M1 = det M* (6.3, independent convention). A critical point has L1 = M1 = 0. The spinodal is the curve L1 = 0.

### 13.1 One critical point from a guess

Newton in (tau, delta) from (T_r/T0, rho0/rho_r); tolerance 1e-10, 100 iterations, with the analytic Jacobian `dL1/dX = tr(adj(L*) dL*/dX)`, and likewise for M1. The pressure comes from the EOS. Stability: false if p < 0; true if the setting `ASSUME_CRITICAL_POINT_STABLE` is on; else the result of the
stability test (section 8) at that state.

### 13.2 All critical points

1. Start at delta0 = setting `SPINODAL_MINIMUM_DELTA` (0.5), tau0 = 0.66. While dL1/dtau > 0, multiply tau0 by 1.1, at most 3 times. Then Halley on L1(tau) = 0 at fixed delta0 (1e-10, 100).
2. Follow the curve L1 = 0 for at most 300 steps. New point: `tau' = tau + R_tau cos(theta)`, `delta' = delta + R_delta sin(theta)`; solve L1(theta) = 0.
   * first step: both radii 0.001, Brent on [0, pi] (eps, 1e-10, 100), i.e. towards higher density;
   * later: R_tau = 0.1, R_delta = 0.025, Newton from the previous theta (1e-10, 100). A failure is ignored (theta keeps its value), except that once a critical point is known and delta > 1.5 delta_c1 the step is skipped;
   * if theta turned by more than pi/2: skip when a critical point is known and delta > 1.2 delta_c1, otherwise Brent on theta_last +/- pi/3.5.
   A skipped step changes nothing, so the remaining steps repeat it: in effect the search ends.
3. Stop when p > 500 MPa, delta > 5 or tau > 5.
4. When M1 changes sign between two points, solve 13.1 from the midpoint and record the result, stable or not.
5. The points (tau, delta, M1) are kept as the spinodal data.

"Build spinodal" runs the same trace without step 4. T_critical, p_critical and rhomolar_critical of a mixture require exactly ONE stable point; otherwise an error reports the count.
Cubic backends override the starting values, radii and stop test.

### 13.3 Tangent plane distance query

For a trial composition w at (T, p): density by the global solver, then `sum w_i [ln f_i(w) - ln f_i(feed state)]`. The feed values are those of the current state, whatever T and p are passed.

## 14. Suspected defects in the original

"Proven" means checked against the original DLL or by finite differences; the rest follow from reading only.

| # | Where | Defect | Evidence | Status |
|---|---|---|---|---|
| 1 | `Mix.cpp:4010-4015` | Mixture chemical potential omits the factor R_i/R on the ideal part, while alpha0 (and g) has it. So sum x_i mu_i is not g. | DLL, HEOS, T = 400 K, rho = 0.5 mol/m3: (sum x_i mu_i - g)/(R T) = 4.817286E-5 (methane/ethane 50/50), 1.374250E-4 (nitrogen/argon 40/60). Prediction sum x_i (1 - R_i/R)(alpha0_i + ln x_i) gives the same 7 digits. GERG2008, where R_i = R: 2E-15. | proven, about 1E-4 R T |
| 2 | `Mix.cpp:4720`, `Gerg.cpp:98-176` | With a GERG backend the critical-point search stops with "Temperature [53.7931 K] is outside the GERG range" because a spurious root at low temperature is evaluated through the range-checked update. T_critical, p_critical and the list of critical points then fail. | GERG2008 methane/ethane 50/50. With `DONT_CHECK_PROPERTY_LIMITS` on, the same call returns one stable point (263.0516499633 K, 6.782714 MPa) and an unstable one at 53.4325 K. | proven |
| 3 | `Red.cpp:56` | Second composition derivative of n dT_r/dn_i, dependent convention: second-order term has factor 1 instead of 2 (independent branch, line 44, and the density version, line 76, have 2). | Finite difference on a binary example: 618.811; factor 2 gives 618.810; factor 1 gives 547.517. | formula proven wrong; not used by the flashes |
| 4 | `Red.cpp:491-493` | dY_r/dbeta returns 0 for the WHOLE sum as soon as one pair has both x below 10 eps. | Finite difference in beta for a mixture with two absent components. | not run |
| 5 | `Exc.h:530-542` | One dependent fourth-order excess derivative (d x_i d x_j d delta d tau) returns the formula for a single x_i. | Finite difference. | not run; no use seen in the solvers read |
| 6 | `Vle.cpp:4386-4396` | Legacy split solver: Jacobian of the material-balance rows is wrong. The derivative of (z_i-x_i)/(y_i-x_i) with respect to x_i is (z_i-y_i)/(y_i-x_i)^2 and is zero for other components. | Calculus or finite difference, 3 or more components. | affects convergence only |
| 7 | `Vle.cpp:1517-1519, 1572-1579` | Vapour-density-imposed Newton and dT/dp along the saturation line use the liquid phase as the incipient phase even for bubble points. | Finite difference along a bubble line. | not reached: both are used only in the dew formulation of the envelope |
| 8 | `Flash.cpp:1661-1669` | Henry's-law start values set x_water to the SUM of the other fractions instead of 1 minus that sum. | sum x_i = 1 is violated. | start value only; off by default |
| 9 | `Par.cpp:660-661` | An error message reads keys `Name1`/`Name2` although they are stored as `name1`/`name2`. | Force a binary-pair record with an unknown type; the lookup of the missing key raises a different error. Not possible with shipped data. | not run |
| 10 | `src/Helmholtz.cpp:1460-1540`, `Mix.cpp:4154, 4246` | The sinh/cosh ideal-gas terms rescale by T_c/T_r while the mixture branch already passes T_c,i/T, so the argument is scaled twice in a mixture. The source itself documents this (`Gerg.cpp:1549-1559`). | At zero density, mixture cp0 must equal sum x_i cp0_i. | no shipped fluid uses these terms; only user-supplied fluids |

Not a defect, but easy to misread: with many shared solver paths, a mixture state labelled "gas" or "liquid" is only a comparison of rho with rho_r.

## 15. GERG-2004 and GERG-2008 backends

Names: `GERG2004`, `GERG2008` (also `GERG2004Backend`, `GERG2008Backend`). The solvers are exactly those above; only the parameters differ. All parameters come from the published tables, never from the general fluid or mixture library.

### 15.1 Components

18 in GERG-2004: methane, nitrogen, carbon dioxide, ethane, propane, n-butane, isobutane, n-pentane, isopentane, n-hexane, n-heptane, n-octane, hydrogen, oxygen, carbon monoxide, water, helium, argon.
GERG-2008 adds hydrogen sulfide, n-nonane and n-decane, and changes carbon monoxide and isopentane. A name is accepted if it is the internal GERG name, or if the general fluid library resolves it to a CAS number in the table
(`src/Backends/GERG/GERGData.h:162`). Otherwise a value error; a 2008-only component in the 2004 model has its own message.

### 15.2 Where the numbers are

| Data | Location | Published table |
|---|---|---|
| rho_c, T_c, M | `GERGData.h:122-156` (mol/dm3, K, g/mol) | A3.5 |
| Residual coefficients | `Gerg.cpp:290-455` | A3.2 |
| Ideal-gas coefficients | `Gerg.cpp:736-798` | A3.1 |
| beta, gamma (153 pairs; 72 replaced or added in 2008) | `Gerg.cpp:471-722`; order betaV, gammaV, betaT, gammaT | A3.8; A8 of the 2008 paper |
| F_ij (15 pairs, both models) | `Gerg.cpp:820-838` | A3.6 |
| Departure coefficients (7 specific, 1 general shared by 8 pairs) | `Gerg.cpp:840-985` | A3.6 and following |
| Saturation ancillaries, low-temperature end state | `GERGAncillaries.h` | fitted for CoolProp |
| Acentric factors | `GERGAcentric.h` | derived: `omega = -1 - log10(p_sat(0.7 T_c)/p_c)` |

A 2008 lookup uses the 2008 value if there is one, else the 2004 value. A pair stored in the other order gives reciprocal betas and equal gammas. F and departure functions are symmetric.
**Do not take GERG pairs from the general library**: the source states (`Gerg.cpp:192-205`) that 16 of its 210 GERG pairs carry later refits, and four hydrogen pairs have a second record that wins.

### 15.3 Pure-component model

    alphar_oi = sum n delta^d tau^t exp(-delta^l)      (no exponential when l = 0)

    alpha0_oi = ln(rho/rho_c,i) + (R*/R) [ n1 + n2 th + n3 ln th + n4 ln|sinh(th4 th)| + n6 ln|sinh(th6 th)|
                                           - n5 ln|cosh(th5 th)| - n7 ln|cosh(th7 th)| ]
    th = T_c,i/T,   R = 8.314472,   R* = 8.314510 J/(mol K)

Terms with n = 0 are skipped (helium and argon have none of n4..n7). The minus signs belong to the formula, not to the coefficients.
For large arguments use `ln|sinh x| = x + ln(1 - e^(-2x)) - ln 2` and `ln|cosh x| = x + ln(1 + e^(-2x)) - ln 2` with x = |th_k th|.

The published n1 and n2 are DISCARDED and recomputed so that the ideal gas has h = 0 and s = 0 at T0 = 298.15 K and p0 = 101325 Pa (rho0 = p0/(R T0)). With th0 = T_c/T0:

    B  = (R*/R) [ n3 + n4 th4 th0/tanh(th4 th0) + n6 th6 th0/tanh(th6 th0) - n5 th5 th0 tanh(th5 th0) - n7 th7 th0 tanh(th7 th0) ]
    n2 = -(1 + B) / ( (R*/R) th0 )
    A  = ln(rho0/rho_c) + (R*/R)[ n3 ln th0 + n4 ln|sinh(th4 th0)| + n6 ln|sinh(th6 th0)| - n5 ln|cosh(th5 th0)| - n7 ln|cosh(th7 th0)| ]
    n1 = ( -1 - A )/(R*/R) - n2 th0

Critical = reducing = the table state; its pressure is the EOS pressure at tau = delta = 1. R = 8.314472 for pure fluids and mixtures, regardless of the gas constant setting. No triple point (T = 0). No superancillaries.

Ancillaries, theta = 1 - T/T_r: rho_L = rho_r (1 + sum n theta^t); rho_V and p = X_r exp( (T_r/T) sum n theta^t ). NaN above T_r. They are starting values only.

### 15.4 Differences in behaviour

* After every update, with or without guesses, T must lie in [60, 700] K for every component (the narrowest range over the components), else an out-of-range error. Skipped when `DONT_CHECK_PROPERTY_LIMITS` is on. Pressure
  (70 MPa) and density are not checked. The reported Tmin and Tmax remain mole-fraction weighted sums.
* Changing beta, gamma, F, departure functions or the EOS of a component is an error. Changing the reference state is an error.
* Viscosity, conductivity and surface tension raise "not implemented".
* Helium and hydrogen as pure fluids are supercritical in the whole range, so they have no saturation states.

---

## 16. Numbers from the original DLL (8.1.0)

Methane/ethane/propane, x = 0.7/0.2/0.1, default settings.

| Quantity | HEOS | GERG2008 (GERG2004 is identical) |
|---|---|---|
| rho(5 MPa, 300 K) mol/m3 | 2447.3867904782155 | 2447.1763104482693 |
| h, same state, J/mol | 15519.694660861855 | -1530.5501937870406 |
| s, J/(mol K) | 78.63662494133824 | -29.38436367917818 |
| cp, J/(mol K) | 57.06319944862507 | 57.124507164524026 |
| speed of sound, m/s | 343.39571830818886 | 343.40386223985143 |
| Q(2 MPa, 200 K) | 0.6037584550078635 | 0.6039604474729509 |
| x_methane in the liquid, same state | 0.35542643773775473 | 0.3551211021541679 |
| bubble T at 2 MPa, K | 176.68637176640144 | 176.67980912845317 |
| dew T at 2 MPa, K | 249.6083558716196 | 249.6219815516662 |
| p(Q = 0.5, 200 K), Pa | 2529396.0160355363 | 2530687.748987564 |
| envelope, level "none": points | 98 | 97 |
| envelope maximum T, K | 270.75566878635567 | 270.7420574060314 |
| envelope maximum p, Pa | 8273009.389028561 | 8289829.34260945 |
| stable critical T, K | 254.3470480678204 | 254.3546208061289 (limit checks off) |
| stable critical p, Pa | 8232371.982193668 | 8252425.324680535 (limit checks off) |

HEOS methane/ethane 50/50 critical points: 262.5286424489317 K, 6761718.32212401 Pa, 9016.626310648331 mol/m3 (stable), plus two unstable points at negative pressure.

Reducing state at x = 0.35/0.65, recomputed from the JSON file with section 2 and equal to the DLL to 15 digits: nitrogen/hydrogen 66.23181815769448 K and 15392.7274712432 mol/m3; carbon dioxide/hydrogen 140.25588531078265 K and 14288.2215103646 mol/m3
(both only with the LAST record); methane/ethane 267.4222528651816 K and 7755.586334909291 mol/m3.

Equality of fugacities on 24 saturation points of methane/propane (0.1 to 5 MPa): worst |ln f_L/f_V| = 1.25E-7. This is the accuracy to expect from the stopping rule of 7.5, so compare saturation results at about 1E-7, not 1E-12.

## 17. What this document does not cover

* The density solvers themselves (SRK seed, local and global root search, Chebyshev all-roots solver): `Mix.cpp:2816-3640`. Sections 7 to 9 only state how they are called and checked.
* Pure-fluid saturation and flash routines, and mixture flashes with enthalpy, entropy or internal energy as input.
* Overrides made by the cubic backends.
* Bodies of the long derivative routines for L* and M* are summarised by their defining equations, not term by term.