# Behaviour specification 02: Reduced Helmholtz energy, properties and partial derivatives

Describes the behaviour of CoolProp 8.1.0. Paths are relative to the CoolProp source root (`coolprop-8.1.0`), written `path:line`.
The text states what is computed and why. It deliberately does not describe how the C++ code is organised.

Contents

1. Definitions, units and constants
2. Residual term types
3. Ideal-gas term types
4. From JSON to terms
5. Evaluating alpha0 and alphar for a state (pure and mixture)
6. Reference-state offsets
7. Thermodynamic properties
8. Partial derivatives in the homogeneous region
9. Derivatives along the saturation line and inside the dome
10. Errors
11. Numerical parity notes
12. Reference values
13. Suspected bugs
14. What was not covered

---

## 1. Definitions, units and constants

| Symbol | Meaning | Unit |
|---|---|---|
| T, rho | temperature, molar density | K, mol/m3 |
| Tr, rhor | reducing temperature and molar density | K, mol/m3 |
| tau = Tr/T, delta = rho/rhor | reduced variables | - |
| a/(RT) = alpha = alpha0(tau, delta) + alphar(tau, delta) | reduced Helmholtz energy | - |
| R | molar gas constant, see section 5.3 | J/mol/K |
| M | molar mass | kg/mol |

Subscripts denote partial derivatives: `alphar_dt` = d2 alphar / d delta d tau (`d` = delta, `t` = tau).

* All numbers are 64-bit doubles. The library's own floating type is an alias of `double` in the released build (`include/CoolProp/detail/tools.h:45`).
* `eps` below is 2.220446049250313e-16.
* A number is "valid" when it is finite: `-DBL_MAX <= x <= DBL_MAX`; NaN and infinities are invalid (`include/CoolProp/numerics/numerics.h`, function `ValidNumber`).
* Every term must supply the value and **all partial derivatives up to total order 4** (15 numbers) for alphar. For alpha0 the public evaluation uses orders 0 to 3.
* Fourth-order alphar derivatives are used only inside density solvers and mixture critical-point code. No keyed output returns them.

### Why total order 4

p needs order 1, cp and w order 2, second partial derivatives and derivatives of cv, cp and w need order 3. The density solver uses `d3p/drho3`, which needs `alphar_dddd`.

---

## 2. Residual term types

Source: `src/Helmholtz.cpp:138-1264`, `include/CoolProp/fluids/Helmholtz.h:333-910`.

Contributions are summed in this fixed order (`Helmholtz.h:901-909`): generalized exponential, non-analytic, SAFT association, cubic, Xiang-Deiters, Gao B. The order matters only for the last bits.

### 2.1 Generalized exponential (covers seven JSON types)

    alphar = sum_i n_i * delta^d_i * tau^t_i * exp(u_i)

    u = - c*delta^l - omega*tau^m
        - eta1*(delta - eps1) - eta2*(delta - eps2)^2
        - beta1*(tau - gamma1) - beta2*(tau - gamma2)^2

Parameters that a JSON type does not mention are zero, which switches that part off.

| JSON type | Parameters it sets | Remark |
|---|---|---|
| `ResidualHelmholtzPower` (n,d,t,l) | l; c = 1 if l > 0 else 0 | |
| `ResidualHelmholtzExponential` (n,d,t,g,l) | l; c = g | |
| `ResidualHelmholtzGaussian` (n,d,t,eta,epsilon,beta,gamma) | eta2=eta, eps2=epsilon, beta2=beta, gamma2=gamma | |
| GERG-2008 Gaussian (mixture departure functions only, `ExcessHEFunction.h:139`) | eta2=eta, eps2=epsilon, **eta1=beta, eps1=gamma** | "beta" and "gamma" act on delta, not tau |
| `ResidualHelmholtzLemmon2005` (n,d,t,l,m) | l with c=1 when l > 0; m with omega=1 when m != 0 | Lemmon and Jacobsen 2005 form for R125; m may be fractional (R125 uses 1.7) |
| `ResidualHelmholtzDoubleExponential` (n,d,t,gd,ld,gt,lt) | c=gd, l=ld, omega=gt, m=lt | |

When a contribution is active:

* `c*delta^l` is included only if l is a valid number, l > 0 and |c| > eps.
* `omega*tau^m` is included only if |m| > 0.
* `delta^l`: if l is within 1e-14 of an integer the power is formed by repeated multiplication (`src/CPnumerics.cpp:42`), otherwise as exp(l ln delta). `tau^m` is always exp(m ln tau).
* The prefactor is computed as `n * exp(t ln tau + d ln delta + u)`. So tau and delta must be positive. At delta = 0 the result is not finite.

**Derivatives of u** (the four parts are independent, sum them):

    u_d    = -c*l*delta^(l-1) - eta1 - 2*eta2*(delta-eps2)
    u_dd   = -c*l*(l-1)*delta^(l-2) - 2*eta2
    u_ddd  = -c*l*(l-1)*(l-2)*delta^(l-3)
    u_dddd = -c*l*(l-1)*(l-2)*(l-3)*delta^(l-4)

and the same in tau with (omega, m, beta1, beta2, gamma2).

**Term derivatives.** Because u separates into a delta part and a tau part, each derivative is a product of a delta factor and a tau factor:

    d^(i+j) alphar / d delta^i d tau^j = (1 / (delta^i tau^j)) * sum_k  T_k * Bd_i,k * Bt_j,k
    T_k = n exp(t ln tau + d ln delta + u)

where Bd_0 = 1 and Bd_i = delta^i * (d^i/d delta^i of delta^d exp(u)) / (delta^d exp(u)). They follow the recurrence
`Bd_(i+1) = delta * dBd_i/d delta + (Bd_1 - i) * Bd_i`, `Bd_1 = d + delta*u_d`. Written out (x = delta, B = Bd_1):

    B    = x u' + d            B'   = x u'' + u'
    B''  = x u''' + 2 u''      B''' = x u'''' + 3 u'''
    B2   = x B' + (B-1) B      B2'  = x B'' + 2 B B'
    B3   = x B2' + (B-2) B2
    B3'  = x^2 B''' + 3 x B B'' + 3 x B'^2 + 3 B (B-1) B'
    B4   = x B3' + (B-3) B3

The tau factors are identical with t for d. The division by delta^i tau^j is done once, after the sum.

A cheaper "delta only" evaluation (order 0 to 4 in delta, none in tau) is used when no tau derivative is asked for (`Helmholtz.cpp:306-397`, `:678-757`). It is the same mathematics and agrees to rounding. A rewrite may treat it purely as an optimisation.

### 2.2 Non-analytic term (IAPWS-95 critical-region form)

JSON `ResidualHelmholtzNonAnalytic` (n,a,b,beta,A,B,C,D). Used by Water and CarbonDioxide only. Source `Helmholtz.cpp:455-662`.

    alphar = sum n * delta * Delta^b * psi
    theta  = (1 - tau) + A * ((delta-1)^2)^(1/(2 beta))
    Delta  = theta^2 + B * ((delta-1)^2)^a
    psi    = exp(-C (delta-1)^2 - D (tau-1)^2)

**Critical-point guard.** The derivatives divide by (delta-1), and Delta tends to 0. For this term only, and independently for each variable:

* if |tau - 1| < 10 eps then tau := 1 + 10 eps
* if |delta - 1| < 10 eps then delta := 1 + 10 eps

The other terms use the unmodified values. The guard is what makes the state at exactly (Tc, rhoc) finite. The values there (cv, cp, w) depend completely on the size of the guard, see section 12.

Derivatives, with x = delta-1, X = x^2, y = tau-1, q = 1/(2 beta):

| Quantity | Expression |
|---|---|
| theta_t | -1 (all higher and mixed are 0) |
| theta_d | (A/beta) X^(q-1) x |
| theta_dd | (A/beta)(1/beta - 1) X^(q-1) |
| theta_ddd | (A/beta)(2 - 3/beta + 1/beta^2) X^q / x^3 |
| theta_dddd | (A/beta)(-6 + 11/beta - 6/beta^2 + 1/beta^3) X^(q-2) |
| Delta_d | 2 theta theta_d + 2 B a X^(a-1) x |
| Delta_dd | 2 [theta theta_dd + theta_d^2 + B(2a^2 - a) X^(a-1)] |
| Delta_ddd | 2 [theta theta_ddd + 3 theta_d theta_dd + 2Ba(2a^2 - 3a + 1) X^(a-1)/x] |
| Delta_dddd | 2 [theta theta_dddd + 4 theta_d theta_ddd + 3 theta_dd^2 + 2Ba(4a^3 - 12a^2 + 11a - 3) X^(a-2)] |
| Delta_t, Delta_tt | -2 theta, 2 |
| Delta_dt, Delta_ddt, Delta_dddt | -2 theta_d, -2 theta_dd, -2 theta_ddd |
| other Delta derivatives | 0 |
| psi_d / psi | -2 C x |
| psi_dd / psi | 2C(2C x^2 - 1) |
| psi_ddd / psi | 2C(-4C^2 x^3 + 6 C x) |
| psi_dddd / psi | 4C^2(4C^2 x^4 - 12 C x^2 + 3) |
| psi_t... | same with D, y; mixed psi derivatives are products of the two ratios |

Derivatives of P = Delta^b follow from the chain rule (P' = b Delta^(b-1) Delta', and so on), then the Leibniz rule is applied to the product delta * P * psi. No simplification may be used that divides by theta or Delta before the guard has been applied.

### 2.3 Gao B term

JSON `ResidualHelmholtzGaoB` (n,t,d,eta,beta,gamma,epsilon,b). Used by Ammonia only. Source `Helmholtz.cpp:829-917`.

    alphar = sum n * Fd(delta) * Ft(tau)
    Fd = delta^d * exp(+eta (delta - epsilon)^2)
    Ft = tau^t  * exp( 1 / (b + beta (tau - gamma)^2) )

**Sign.** The stored eta values are negative, i.e. the sign is flipped compared with the paper of Gao et al. (noted at `Helmholtz.cpp:1635`). Mixed derivatives are products of the one-variable derivatives. Orders 1 to 4 are needed in each variable.

Compact derivatives: Fd is a generalized exponential with u = eta (delta-epsilon)^2. For Ft put v = b + beta(tau-gamma)^2 and u = 1/v; then u_t = -v'/v^2, u_tt = -v''/v^2 + 2v'^2/v^3, u_ttt = 6 v'v''/v^3 - 6 v'^3/v^4, u_tttt = 6 v''^2/v^3 - 36 v'^2 v''/v^4 + 24 v'^4/v^5, with v' = 2 beta(tau-gamma), v'' = 2 beta. The recurrence of 2.1 then applies unchanged.

### 2.4 SAFT-type association term

JSON `ResidualHelmholtzAssociating` (scalars a, m, epsilonbar, vbarn, kappabar). Source `Helmholtz.cpp:984-1264`. In the bundled data it appears only in the *second* methanol EOS (BibTeX key `Piazza-FPE-2013`), which is never selected (section 4.1). So it matters only for fluids added by the user.

    alphar = m a (ln X - X/2 + 1/2)
    X      = 2 / (1 + sqrt(1 + 4 w))           w = delta * Dbar(tau, delta)
    Dbar   = g(eta) * (exp(epsilonbar tau) - 1) * kappabar       eta = vbarn * delta
    g      = (2 - eta) / (2 (1-eta)^3)
    g'     = (5 - 2 eta) / (2 (1-eta)^4)
    g''    = 3(3 - eta) / (1-eta)^5
    g'''   = 6(7 - 2 eta) / (1-eta)^6

The original writes long chain-rule expressions for X. An equivalent and much shorter route (derived for this specification, checked by finite differences) is to use w alone. With r = sqrt(1+4w) and F(w) = ln X - X/2 + 1/2:

    F'    = -X^2 / 2
    F''   =  X^3 / r
    F'''  = -3 X^4 / r^2 - 2 X^3 / r^3
    F'''' = 12 X^5 / r^3 + 18 X^4 / r^4 + 12 X^3 / r^5

w is the product of a delta function, delta*g(vbarn delta), and a tau function, kappabar(exp(epsilonbar tau)-1), so its partial derivatives are products.

The original provides derivatives only through total order 3; its order 4 contribution is silently zero (bug B5).

### 2.5 Xiang-Deiters generalized EOS

Source `Helmholtz.cpp:932-976`. Reference: Xiang and Deiters, doi:10.1016/j.ces.2007.11.029. It is not in any fluid file. It is selected at run time by changing the EOS of a component.

    alphar = phi0 + omega_acentric * phi1 + Theta * phi2
    Zc     = pc / (R Tc rhoc)       Theta = (Zc - 0.29)^2

phi0, phi1 and phi2 are generalized exponential sums with common exponents (types "Exponential"). The exponents d, t, l, g and the three coefficient columns are in `src/Helmholtz.cpp:939-954` (14 terms).

### 2.6 Cubic residual

SRK or Peng-Robinson alphar evaluated as a pure fluid. It is a hook to the cubic EOS area and is reached only by a run-time change of EOS. Specified with the cubic backends.

### 2.7 Term usage in the bundled data (first EOS of 137 fluid files)

| Residual type | Fluids | | Ideal type | Fluids |
|---|---|---|---|---|
| Power | 135 | | Lead | 137 |
| Gaussian | 79 | | LogTau | 137 |
| Exponential | 11 | | PlanckEinstein | 108 |
| NonAnalytic | 2 (Water, CarbonDioxide) | | EnthalpyEntropyOffset | 55 |
| GaoB | 1 (Ammonia) | | CP0PolyT | 21 (t = -1 only in n-Undecane) |
| Lemmon2005 | 1 (R125) | | Power | 17 |
| DoubleExponential | 1 (Methanol) | | PlanckEinsteinFunctionT | 7 (Hydrogen, Methane, Methanol, Nitrogen, OrthoHydrogen, ParaHydrogen, R1336mzz(Z)) |
| Associating | 0 | | CP0Constant | 4 (HFE143m, R11, R123, R22) |
| | | | PlanckEinsteinGeneralized | 2 (Air, Fluorine) |
| | | | CP0AlyLee | 2 (D6, n-Heptane) |
| | | | GERG2004Sinh / Cosh | 0 |

---

## 3. Ideal-gas term types

Source: `src/Helmholtz.cpp:1283-1541`, `include/CoolProp/fluids/Helmholtz.h:912-1530`.
Only the Lead term depends on delta. All other terms have zero delta and mixed derivatives.

Order of summation: Lead, core offset, user offset, LogTau, Power, Planck-Einstein, CP0Constant, CP0PolyT, GERG cosh, GERG sinh.

| Term | alpha0 | d/d tau | d2 | d3 | d4 |
|---|---|---|---|---|---|
| Lead (a1,a2) | ln delta + a1 + a2 tau | a2 | 0 | 0 | 0 |
| Offset (a1,a2) | a1 + a2 tau | a2 | 0 | 0 | 0 |
| LogTau (a) | a ln tau | a/tau | -a/tau^2 | 2a/tau^3 | -6a/tau^4 |
| Power (n,t) | sum n tau^t | t n tau^(t-1) | falling factorials of t | | |
| Planck-Einstein generalized (n,theta,c,d) | sum n ln(c + d E) | n theta d E/P | n theta^2 c d E/P^2 | n theta^3 c d (c - dE) E/P^3 | n theta^4 c d E (c^2 - 4c dE + d^2 E^2)/P^4 |
| CP0Constant (c, Tc, T0), tau0 = Tc/T0 | c - c tau/tau0 + c ln(tau/tau0) | c/tau - c/tau0 | -c/tau^2 | 2c/tau^3 | -6c/tau^4 |
| GERG sinh (n, theta, Tc) | sum n ln abs(sinh(s tau)) | n s coth(s tau) | -n s^2/sinh^2 | 2 n s^3 coth/sinh^2 | -2 n s^4 (1 + 2cosh^2)/sinh^4 |
| GERG cosh (n, theta, Tc) | - sum n ln abs(cosh(s tau)) | -n s tanh | -n s^2/cosh^2 | 2 n s^3 tanh/cosh^2 | see note |

* Lead, delta derivatives: 1/delta, -1/delta^2, 2/delta^3, -6/delta^4.
* Planck-Einstein: E = exp(theta tau), P = c + d E. In the common case c = 1, d = -1, theta = -t < 0.
* GERG terms: s = theta * Tc / T_red, where T_red is the reducing temperature that the caller has registered. If it was never registered: ValueError "T_red needs to be stored somewhere ...". The cosh fourth derivative is 2 n s^4 (1 - 3 tanh^2(s tau))/cosh^2(s tau).

### CP0PolyT: cp0/R = sum c T^t (coefficients c, t; constants Tc, T0)

tau0 = Tc/T0. The integration constants are chosen so that the contribution to h and s vanishes at T0. Three branches per coefficient:

| Condition | alpha0 | d/d tau | d2 | d3 |
|---|---|---|---|---|
| abs(t) < 10 eps | c - c tau/tau0 + c ln(tau/tau0) | c/tau - c/tau0 | -c/tau^2 | 2c/tau^3 |
| abs(t+1) < 10 eps | (c tau/Tc) ln(tau0/tau) + (c/Tc)(tau - tau0) | (c/Tc) ln(tau0/tau) | -c/(tau Tc) | c/(tau^2 Tc) |
| otherwise | -c Tc^t tau^(-t)/(t(t+1)) - c T0^(t+1) tau/(Tc(t+1)) + c T0^t/t | c Tc^t tau^(-t-1)/(t+1) - c Tc^t/(tau0^(t+1)(t+1)) | -c (Tc/tau)^t/tau^2 | c(t+2)(Tc/tau)^t/tau^3 |

Fourth derivative: -6c/tau^4; -2c/(Tc tau^3) (the original has -3, bug B6); -c(t+2)(t+3)(Tc/tau)^t/tau^4.

Note that Tc here is the constant stored in the term. It is assumed to be the temperature used to form tau. For R123 it is not (456.82 K in the term, 456.831 K as reducing temperature), see B9.

### Optional prefactor

`alpha0_prefactor` in the EOS JSON multiplies alpha0 and all its derivatives, **including** the offsets and ln delta. Default 1. No bundled fluid uses it.

---

## 4. From JSON to terms

Source: `src/Backends/Helmholtz/Fluids/FluidLibrary.h:43-460`. Data: `dev/fluids/*.json`.

### 4.1 EOS object

`EOS` is an array. **Only the first entry is ever used.** Fields used here: `gas_constant`, `molar_mass`, `acentric`, `pseudo_pure`, `T_max`, `p_max`, `STATES.reducing` (T, rhomolar, p, hmolar, smolar), `STATES.sat_min_liquid`, `STATES.sat_min_vapor`, optional `STATES.hs_anchor`, `alphar`, `alpha0`, optional `alpha0_prefactor`. T_triple and p_triple of the EOS are taken from `sat_min_liquid`.

The **reducing point is not always the critical point** (`STATES.critical` of the fluid). In the bundled data they differ for: Air, Helium, HydrogenChloride, IsoButane, MDM, MM, Methanol, R11, R1234ze(E), R1234ze(Z), R13, R134a, R152A, SulfurDioxide, n-Pentane. Keep both and never substitute one for the other.

### 4.2 Residual list

Type names are in section 2. All coefficient arrays of one entry must have the same length, otherwise ValueError. Several entries of the exponential family may be given; they are concatenated in file order. `NonAnalytic` and `Associating` may appear once ("Cannot add "). A second `GaoB` replaces the first. Unknown type: ValueError "Unsupported Residual helmholtz type: ...".

### 4.3 Ideal-gas list

| JSON type (prefix `IdealGasHelmholtz`) | Fields | Mapping |
|---|---|---|
| Lead | a1, a2 | once only |
| LogTau | a | once only |
| Power | n, t | once only |
| CP0Constant | cp_over_R, Tc, T0 | once only |
| CP0PolyT | c, t, Tc, T0 | once only |
| PlanckEinsteinGeneralized | n, t, c, d | theta = t |
| PlanckEinstein | n, t | theta = -t, c = 1, d = -1 |
| PlanckEinsteinFunctionT | n, v, Tcrit | theta = -v/Tcrit, c = 1, d = -1 |
| CP0AlyLee | c = [A,B,C,D,E], Tc, T0 | see below |
| GERG2004Cosh, GERG2004Sinh | n, theta, Tcrit | entries concatenate, Tcrit must match |
| EnthalpyEntropyOffset | a1, a2, reference | the "core" offset, section 6 |

All Planck-Einstein variants concatenate into one list. A second entry of a "once only" type is a ValueError.

Aly-Lee: exactly five constants, otherwise ValueError. If |A| > 1e-14 add a CP0PolyT coefficient c = A, t = 0 (extending an existing PolyT, whose Tc and T0 must match). If |B| > 1e-14 add Planck-Einstein n = B, theta = -2C/Tc, c = 1, d = -1. If |D| > 1e-14 add n = -D, theta = -2E/Tc, c = 1, d = +1.

An unknown ideal-gas type is **not** an error: a message is printed and the entry is ignored (`FluidLibrary.h:299`). A strict error is safer for a rewrite; the bundled data contains no unknown type.

---

## 5. Evaluating alpha0 and alphar for a state

Source: `src/Backends/Helmholtz/HelmholtzEOSMixtureBackend.cpp:4027-4374`, `HelmholtzEOSMixtureBackend.h:777-985`.

### 5.1 Residual part

* Pure or pseudo-pure: alphar(tau, delta) of the component.
* Mixture: alphar = sum_i x_i alphar_i(tau, delta) + departure part. All components are evaluated at the *mixture* tau and delta. The departure part belongs to the mixture specification.

Reducing point: the EOS reducing point for a pure fluid; the reducing functions Tr(x), rhor(x) for a mixture. For mixtures it must be available before any property: ValueError "Mole fractions must be set before calling calc_reducing_state".

### 5.2 Ideal part, pure or pseudo-pure

    tau* = (T_red,EOS / Tr) tau        delta* = (rhor / rho_red,EOS) delta
    d^(i+j) alpha0 / d delta^i d tau^j = (rhor/rho_red,EOS)^i (T_red,EOS/Tr)^j * [term derivative at (tau*, delta*)]

For the multiparameter EOS both ratios are exactly 1. They matter only when a cubic EOS supplies alphar with its own reducing point. A non-finite single derivative gives ValueError "calc_alpha0_deriv_nocache returned invalid number with inputs ...". Orders above 3: ValueError "... not implemented".

### 5.3 Gas constant

* Pure: `gas_constant` of the EOS (values differ slightly between fluids, e.g. 8.31451, 8.314472, 8.3144598).
* Mixture: if configuration `NORMALIZE_GAS_CONSTANTS` is true (**default true**) use configuration `R_U_CODATA` = 8.31446261815324; otherwise sum_i x_i R_i. (`include/CoolProp/detail/configuration_keys.h:11` and `:49`; `HelmholtzEOSMixtureBackend.cpp:665-680`.)

### 5.4 Ideal part, mixture

After Table B5 of Kunz and Wagner, J. Chem. Eng. Data 2012 (GERG-2008), with a gas constant ratio:

    tau_i = Tc_i tau / Tr = Tc_i / T          delta_i = delta rhor / rhoc_i = rho / rhoc_i
    alpha0 = sum_i x_i (R_i/R) [ alpha0_i(tau_i, delta_i) + ln x_i ]
    d^(p+q) alpha0 / d delta^p d tau^q = sum_i x_i (R_i/R) (rhor/rhoc_i)^p (Tc_i/Tr)^q [term derivative at (tau_i, delta_i)]

* `ln x_i` is replaced by 0 when |x_i| <= eps, so a zero mole fraction is allowed.
* The constants used are the **critical** T and rho of the component (`STATES.critical`), not its EOS reducing constants. This is wrong when they differ, see B1.
* For the GERG sinh/cosh terms the registered T_red is the *mixture* Tr, see B4.
* The entropy path evaluates all derivatives in one go; that variant returns zero for third-order mixture derivatives. The single-derivative route (used by everything else) implements third order.

---

## 6. Reference-state offsets

### 6.1 Two offsets

1. **Core offset**: from `IdealGasHelmholtzEnthalpyEntropyOffset` in the JSON. Fixed.
2. **User offset**: set at run time. Starts disabled with a1 = a2 = 0.

Both add a1 + a2 tau to alpha0. Effect on properties: h changes by R T_red a2 and s changes by -R a1. No derivative of h or s, and no pressure, changes. This is used elsewhere to shift stored saturation curves rather than rebuild them (`FlashRoutines.cpp:826-845`): total offset = prefactor * (core + user), with disabled offsets counted as zero.

Setting the user offset (`Helmholtz.h:993-1010`) with (da1, da2, name):

| Situation | Action |
|---|---|
| not enabled | store da1, da2 and enable (even if the name is "DEF" and both are 0) |
| enabled, name = "DEF" | set to zero and disable |
| enabled, any other name | **add** da1, da2 to the stored values |

Adding is correct because da1, da2 are computed from h and s that already contain the earlier offset.

### 6.2 Named reference states

Library level: `src/CoolProp.cpp:1017-1147`. Same rules per component at state level: `HelmholtzEOSMixtureBackend.cpp:5059-5113`.

| Name | Reference point | Target h (J/kg) | Target s (J/kg/K) | Refused when |
|---|---|---|---|---|
| IIR | saturated liquid, 273.15 K | 200000 | 1000 | T_triple > 273.15 K |
| ASHRAE | saturated liquid, 233.15 K | 0 | 0 | T_triple > 233.15 K |
| NBP | saturated liquid, 101325 Pa | 0 | 0 | p_triple > 101325 Pa |
| DEF | - | removes the user offset | | |
| RESET | - | documented as "Remove the offset", in fact does nothing (B7) | | |
| other | ValueError | | | |

    da1 = (s_now - s_target) / (R/M)
    da2 = -(h_now - h_target) / ((R/M) T_red)

Custom point (T, rho molar, h0 J/mol, s0 J/mol/K), `CoolProp.cpp:1148-1191`: evaluate at (rho, T); da1 = (s - s0)/R; da2 = -(h - h0)/(R T_red); name "custom".

### 6.3 What happens after an offset is set

(`FluidLibrary.cpp:87-150`)

1. Non-finite da1 or da2: ValueError "Not possible to set reference state ...".
2. A fluid name not found in the library is silently ignored by the inner routine (the caller has normally failed already when it built the fluid).
3. The stored h and s are recomputed, with the phase forced to gas so that no saturation test runs, at: hs_anchor, reducing point, critical point, triple liquid, triple vapour, and for pseudo-pure fluids also max_sat_T and max_sat_p.
4. For Water and CarbonDioxide the reducing and critical points are evaluated at T*1.00001 and rho*1.00001, to stay away from the non-analytic singularity.

The library-level call changes the fluid library: states created later see it, states that already exist keep their own copy. The state-level call changes only that state.

### 6.4 Which backends accept it

Only the Helmholtz backend (with or without the prefix; option suffixes after `?` are ignored). GERG backends raise NotImplementedError. SRK, PR, IF97, incompressible, tabular ("BICUBIC&HEOS") etc. raise ValueError for the named form. For the custom form a non-GERG prefix is not stripped and so fails as an unknown fluid.

---

## 7. Thermodynamic properties

Source: `HelmholtzEOSMixtureBackend.cpp:3634-4019`, `HelmholtzEOSMixtureBackend.h:541-558, 683-688, 741`, `src/AbstractState.cpp:555-830, 1030-1063`.
tau and delta are recomputed from T, rho and the reducing point. Write Z1 = 1 + delta alphar_d.

### 7.1 Homogeneous phase

| Property | Formula |
|---|---|
| p | rho R T Z1 |
| h | R T [1 + tau(alpha0_t + alphar_t) + delta alphar_d] |
| s | R [tau(alpha0_t + alphar_t) - alpha0 - alphar] |
| u | R T tau (alpha0_t + alphar_t) |
| g | R T [1 + alpha0 + alphar + delta alphar_d] |
| a | R T (alpha0 + alphar) |
| cv | -R tau^2 (alpha0_tt + alphar_tt) |
| cp | cv + R (1 + delta alphar_d - delta tau alphar_dt)^2 / (1 + 2 delta alphar_d + delta^2 alphar_dd) |
| cp0 | R (1 - tau^2 alpha0_tt) |
| w | sqrt{ (R T/M) [1 + 2 delta alphar_d + delta^2 alphar_dd - (1 + delta alphar_d - delta tau alphar_dt)^2 / (tau^2 (alpha0_tt + alphar_tt))] } |
| Z | 1 + delta alphar_d |
| h residual | R T [tau alphar_t + delta alphar_d] |
| s residual | R [tau alphar_t - alphar] (at the same T and rho) |
| g residual | R T [alphar + delta alphar_d] |
| h ideal gas | R T (1 + tau alpha0_t) |
| s ideal gas | R (tau alpha0_t - alpha0), at the **actual density**, not at a fixed pressure |
| u ideal gas | R T tau alpha0_t |

Mass-based values are the molar ones divided by M; mass density is rho M. No sign check is made: negative pressures are returned as they are.

"Homogeneous" means phase = liquid, gas, any supercritical variant, or critical point (`AbstractState.h:101`).

### 7.2 Inside the dome

| Property | Q == 0 (abs(Q) < eps) | Q == 1 (abs(Q-1) < eps) | otherwise |
|---|---|---|---|
| h, s, u | saturated liquid value | saturated vapour value | Q y'' + (1-Q) y' |
| g, a | (weighted formula in all cases) | | Q y'' + (1-Q) y' |
| w | liquid | vapour | ValueError |
| cv, cp, cp0, alpha values, Z | **no two-phase test**: the homogeneous formula is evaluated at the overall density and T | | |
| fugacity coefficient | liquid | vapour | ValueError |
| fugacity, chemical potential | liquid | vapour | Q-weighted |

Missing saturation states: ValueError "The saturation properties are needed for the two-phase properties". Any other phase: ValueError "phase is invalid in calc_...".

The cv and cp returned for 0 < Q < 1 have no physical meaning (e.g. R134a, 5e5 Pa, Q = 0.4: cv = 114.58312, cp = 202.14985 J/mol/K). Replicate them, or raise an error by explicit decision.

### 7.3 Derived quantities

| Output | Definition |
|---|---|
| isothermal compressibility | (1/rho)(d rho/dp)_T |
| isobaric expansion | -(1/rho)(d rho/dT)_p |
| isentropic expansion | (rho/p)(dp/d rho)_s |
| fundamental derivative Gamma | 1 + rho_mass/(2 w^2) (d2p/d rho_mass^2)_s ; Colonna, FPE 2010, Eq. 1 |
| PIP | 2 - rho [ (d2p/d rho dT)/(dp/dT)_rho - (d2p/d rho^2)_T/(dp/d rho)_T ] ; Venkatarathnam and Oellrich, FPE 2011 |
| effective hardness n_eff | -3 (delta alphar_d - tau delta alphar_dt)/(tau^2 alphar_tt) |
| B | alphar_d(tau, 1e-12)/rhor |
| dB/dT | alphar_dt(tau, 1e-12)/rhor * (-Tr/T^2) |
| C | alphar_dd(tau, 1e-12)/rhor^2 |
| dC/dT | alphar_ddt(tau, 1e-12)/rhor^2 * (-Tr/T^2) |

The virial coefficients use delta = 1e-12 as a stand-in for the zero density limit (`HelmholtzEOSMixtureBackend.cpp:1828-1843`).

### 7.4 Component properties

With the derivative of n alphar with respect to n_i at constant T, V (mixture specification; for a pure fluid it equals alphar + delta alphar_d):

    f_i     = x_i rho R T exp( d(n alphar)/dn_i )
    ln phi_i = d(n alphar)/dn_i - ln(1 + delta alphar_d)
    mu_i    = R T [ alpha0_i(tau Tc_i/Tr, delta rhor/rhoc_i) + 1 + ln x_i + d(n alphar)/dn_i ]

mu_i uses the critical constants, also for a pure fluid (B2), and has no R_i/R factor (B3).

Excess properties (`:3912-3928`): each component is evaluated as a pure fluid at the mixture's p and T, and

    h_ex = h - sum x_i h_i,   u_ex, v_ex alike
    g_ex = g - sum x_i (g_i + R T ln x_i)      s_ex = s - sum x_i (s_i - R ln x_i)
    a_ex = u_ex - T s_ex

R is the mixture gas constant. Here ln x_i is **not** protected against x_i = 0. Excess properties are not keyed outputs.

Ideal curves (`IdealCurves.h`): lines in the diagram of T and p on which a derivative of Z = p/(rho R T) is zero. In terms of
alphar, with t = tau, d = delta:

    Ideal            Z = 1            d alphar_d = 0
    Boyle            (dZ/dv)_T = 0    d alphar_d + d^2 alphar_dd = 0
    Joule-Inversion  (dZ/dT)_v = 0    d t alphar_dt = 0
    Joule-Thomson    (dZ/dT)_p = 0    d alphar_d + d^2 alphar_dd + d t alphar_dt = 0

The first point is at 1e5 Pa (secant from 800 K, tolerance 1e-10). Each next one lies on a circle with the radius 0.1 in ln T and
ln p around the last one, within a quarter turn of the last direction, which begins with rising pressure. The curve ends below the
triple temperature, above 1000 pc, after 1000 steps or at any error.

### 7.5 Pressure derivatives for density solvers

    (dp/d rho)_T    = R T (1 + 2 delta alphar_d + delta^2 alphar_dd)
    (d2p/d rho^2)_T = (R T/rhor)   (2 alphar_d + 4 delta alphar_dd + delta^2 alphar_ddd)
    (d3p/d rho^3)_T = (R T/rhor^2) (6 alphar_dd + 6 delta alphar_ddd + delta^2 alphar_dddd)

### 7.6 Keyed outputs from this area

alphar, dalphar_ddelta_consttau, dalphar_dtau_constdelta, alpha0, dalpha0_ddelta_consttau, d2alpha0_ddelta2_consttau, d3alpha0_ddelta3_consttau, dalpha0_dtau_constdelta, Tau, Delta, and all properties above. Higher residual derivatives have no key.

---

## 8. Partial derivatives in the homogeneous region

Source: `src/AbstractState.cpp:1066-1376`. The source cites Thorade and Saadat 2013, DOI 10.1007/s12665-013-2394-z, for the second derivatives. Independent variables are T and molar rho.

### 8.1 First derivatives

For any three allowed quantities A, B, C:

    (dA/dB)_C = (A_T C_rho - A_rho C_T) / (B_T C_rho - B_rho C_T)

No test for a zero denominator is made (result infinite or NaN). No phase test is made: inside the dome the homogeneous formulas are used at the overall density.

Let Z1 = 1 + delta alphar_d, Zt = Z1 - tau delta alphar_dt, Zr = 1 + 2 delta alphar_d + delta^2 alphar_dd, At = alpha0_tt + alphar_tt.

| Quantity | (d/dT)_rho | (d/d rho)_T |
|---|---|---|
| T | 1 | 0 |
| Dmolar | 0 | 1 |
| Dmass | 0 | M |
| Tau | -Tr/T^2 | 0 |
| Delta | 0 | 1/rhor |
| p | rho R Zt | R T Zr |
| h | R(-tau^2 At + Zt) | (R T/rho)(tau delta alphar_dt + delta alphar_d + delta^2 alphar_dd) |
| s | -(R/T) tau^2 At | -(R/rho) Zt |
| u | -R tau^2 At | (R T/rho) tau delta alphar_dt |
| g | -(R tau)(alpha0_t + alphar_t + delta alphar_dt) + R(1 + alpha0 + alphar + delta alphar_d) | (R T/rhor)(alpha0_d + 2 alphar_d + delta alphar_dd) |
| cv | (R tau^2/T)[tau(alpha0_ttt + alphar_ttt) + 2 At] | -(R/rho) tau^2 delta alphar_dtt |
| cp | from cp = h_T - h_rho p_T/p_rho, see below | |
| w | see below | |

Mass-based h, s, u, g, cv, cp: divide both columns by M. Any other key: ValueError "input to get_dT_drho[...] is invalid". (Helmholtz energy, Z, Q, transport properties and so on are not supported.)

cp, with y standing for T or rho and second derivatives from 8.2:

    cp_y = h_Ty + h_rho p_T p_rho,y / p_rho^2 - (h_rho,y p_T + h_rho p_T,y) / p_rho

w, with a = Zt, b = tau^2 At:

    a_tau = -delta tau alphar_dtt        b_tau = tau^2(alpha0_ttt + alphar_ttt) + 2 tau At
    a_del = alphar_d + delta alphar_dd - tau(alphar_dt + delta alphar_ddt)
    b_del = tau^2 (alpha0_dtt + alphar_dtt)
    w_T   = [ w^2 - (R Tr/M)(2 delta alphar_dt + delta^2 alphar_ddt - 2(a/b)a_tau + (a/b)^2 b_tau) ] / (2 w T)
    w_rho = (R T/(2 M w rhor)) [ 2 alphar_d + 4 delta alphar_dd + delta^2 alphar_ddd - 2(a/b)a_del + (a/b)^2 b_del ]

### 8.2 Second derivatives in T and rho

Allowed for T, Dmolar, Dmass, Tau, Delta, p, h, s, u only. g, cv, cp and w raise ValueError "input to get_dT_drho_second_derivatives[...] is invalid".

| Quantity | d2/dT2 | d2/dT d rho | d2/d rho2 |
|---|---|---|---|
| T, D, Delta | 0 | 0 | 0 |
| Tau | 2 Tr/T^3 | 0 | 0 |
| p | (rho R/T) tau^2 delta alphar_dtt | R[Zr - 2 delta tau alphar_dt - tau delta^2 alphar_ddt] | (R T/rho)(2 delta alphar_d + 4 delta^2 alphar_dd + delta^3 alphar_ddd) |
| h | (R tau^2/T)[tau A3 + 2 At + delta alphar_dtt] | (R delta/rho)[delta alphar_dd - tau^2 alphar_dtt + alphar_d - tau delta alphar_ddt - tau alphar_dt] | R T (delta/rho)^2 [tau alphar_ddt + 2 alphar_dd + delta alphar_ddd] |
| s | R(tau/T)^2 [tau A3 + 3 At] | -(R/(T rho)) tau^2 delta alphar_dtt | (R/rho^2)[1 - delta^2 alphar_dd + tau delta^2 alphar_ddt] |
| u | (R tau^2/T)[tau A3 + 2 At] | -(R/rho) tau^2 delta alphar_dtt | R T tau (delta/rho)^2 alphar_ddt |

A3 = alpha0_ttt + alphar_ttt. Mass based: divide by M.

### 8.3 Second partial derivative

d/dE of (dA/dB)_C at constant F:

    N = A_T C_rho - A_rho C_T            D = B_T C_rho - B_rho C_T
    N_rho = A_T C_rr + A_Tr C_rho - A_rho C_Tr - A_rr C_T
    N_T   = A_T C_Tr + A_TT C_rho - A_rho C_TT - A_Tr C_T        (D likewise with B for A)
    G_y   = (D N_y - N D_y)/D^2            y = T, rho
    result = (G_T F_rho - G_rho F_T) / (E_T F_rho - E_rho F_T)

E and F need only first derivatives, so g, cv, cp and w are allowed there.

---

## 9. Derivatives along the saturation line and inside the dome

Source: `HelmholtzEOSMixtureBackend.cpp:4375-4707`. `'` = saturated liquid, `''` = saturated vapour. All need the two saturation states, otherwise ValueError.

### 9.1 First derivative along saturation

Slope sigma = dT/dp:

* pure and pseudo-pure: sigma = T (1/rho'' - 1/rho') / (h'' - h')
* mixture, only for Q exactly 0 or exactly 1 (otherwise ValueError "... requires Q==0 (bubble) or Q==1 (dew) for mixtures"), after Gernert's thesis Eqs. 3.96 and 3.97. With weights z_i = y_i (vapour composition) at Q = 0 and z_i = x_i (liquid composition) at Q = 1:

      sigma = - sum z_i [ (dln phi_i'/dp)_T - (dln phi_i''/dp)_T ] / sum z_i [ (dln phi_i'/dT)_p - (dln phi_i''/dT)_p ]

Then, with the 8.1 derivatives evaluated at the *current* state:

    dy/dT = (dy/dT)_p + (dy/dp)_T / sigma        dy/dp = (dy/dp)_T + (dy/dT)_p sigma

dT/dp and dp/dT are returned directly. Differentiation variable other than T or p: ValueError.

For a pure fluid with 0 < Q < 1 there is no check, and y other than T or p gives a number without meaning because the current state is the two-phase overall density. Callers must be at Q = 0 or 1. (R134a, 5e5 Pa: dh/dT = 141.95923 at Q = 0, but 78.740392 at Q = 0.4.)

### 9.2 Second derivative along saturation

Only d2y/dp2 (both variables p), otherwise ValueError:

    d2y/dp2 = y_pp + 2 y_Tp sigma + y_TT sigma^2 + y_T (sigma_p + sigma_T sigma)

where y_T, y_pp, ... are at constant p or T, and sigma is treated as a function of T and p:

    sigma_T = [ dh (T dv_T + dv) - T dv dh_T ] / dh^2        sigma_p = [ dh T dv_p - T dv dh_p ] / dh^2
    dv = 1/rho'' - 1/rho'    dh = h'' - h'    subscripts: single-phase derivatives of each phase

### 9.3 First two-phase derivatives

Supported (molar, or the consistent mass version):

| Request | Result |
|---|---|
| (d rho/dh)_p | -rho^2 (v'' - v')/(h'' - h') |
| (d rho/dp)_h | -rho^2 [ v'_p + x_p (v'' - v') + Q (v''_p - v'_p) ], x_p = (Q h''_p + (1-Q) h'_p)/(h' - h'') |
| (dQ/dh)_p | 1/(h'' - h') |
| (dQ/dp)_h | -[(1-Q) h'_p + Q h''_p]/(h'' - h') |

Subscript p here means the derivative along saturation (9.1) of each phase. Molar Q pairs with molar h, mass quality with mass h. Order of checks for the quality derivatives: unsupported combination gives ValueError first; then not-pure (mixture *or* pseudo-pure) gives NotImplementedError; then h'' - h' not finite or <= 0 gives ValueError; finally a non-finite result gives ValueError. The density derivatives have none of these checks.

### 9.4 Second two-phase derivative

Only d2 rho/dh dp (either order), molar or mass; anything else ValueError without message. With k = (v'' - v')/(h'' - h') = (dv/dh)_p:

    dk/dp = [ (h''-h')(v''_p - v'_p) - (v''-v')(h''_p - h'_p) ] / (h''-h')^2
    result = -rho^2 dk/dp - 2 rho k (d rho/dp)_h

### 9.5 Splined density near the bubble line

Purpose: remove the jump of (d rho/dh)_p at the bubble line for dynamic simulation. For 0 <= Q <= x_end the density is replaced by a cubic in D = h - h' that matches value and slope at both ends.

Requests: (Dmolar,Dmolar,Dmolar) = splined density; (Dmolar,Hmolar,P); (Dmolar,P,Hmolar); mass versions multiply by M, M^2 and M respectively. Errors: Q > x_end, state not two-phase, missing saturation states, other combination (all ValueError).

    D_e = x_end (h'' - h')     r_l = rho'      r_e = rho(p, Q = x_end)
    L = (d rho/dh)_p of the liquid at saturation (single-phase formula)
    E = (d rho/dh)_p two-phase formula at Q = x_end
    W = 2 r_l - 2 r_e + D_e (L + E)
    a = W/D_e^3     b = 3 (r_e - r_l)/D_e^2 - (E + 2L)/D_e     c = L     d = r_l
    rho = a D^3 + b D^2 + c D + d          (d rho/dh)_p = 3a D^2 + 2b D + c

Pressure derivative, with X_p the derivative of each coefficient quantity with p:

    D_p = -h'_p      D_e,p = x_end (h''_p - h'_p)     r_l,p = rho'_p
    r_e,p = r_e^2 [ x_end rho''_p/rho''^2 + (1 - x_end) rho'_p/rho'^2 ]
    W_p = 2 r_l,p - 2 r_e,p + D_e (L_p + E_p) + D_e,p (L + E)
    a_p = W_p/D_e^3 - 3 W D_e,p/D_e^4
    b_p = -6 D_e,p (r_e - r_l)/D_e^3 + 3 (r_e,p - r_l,p)/D_e^2 + D_e,p (E + 2L)/D_e^2 - (E_p + 2 L_p)/D_e
    (d rho/dp)_h = (3a D^2 + 2b D + c) D_p + D^3 a_p + D^2 b_p + D L_p + r_l,p

The original takes L_p and E_p at **constant h**: L_p = (d2 rho/dh dp) single phase at the bubble point and E_p from 9.4. Correct are the derivatives **along the saturation line and along Q = x_end** (B8).

The three results are kept per state without remembering x_end (B10).

---

## 10. Errors

| Situation | Kind |
|---|---|
| unequal coefficient lengths, repeated single-use term, unknown residual type | ValueError when the fluid is loaded |
| GERG sinh/cosh used without registered T_red | ValueError |
| alpha0 derivative not finite (pure) or order not available | ValueError |
| direct (rho, T) update with negative rho or T | ValueError |
| after an update: p, T or rho not finite, rho < 0, phase unknown | ValueError |
| property asked for with an unsuitable phase | ValueError, texts in section 7.2 |
| unsupported key in a partial derivative | ValueError |

Calling a property before a successful update is not defined; a rewrite should raise a clear error.

---

## 11. Numerical parity notes

1. Double arithmetic throughout. The own evaluation described in section 12 gives alphar within 2.5e-15 relative of the original, so bit equality is not required for good agreement. Use a relative tolerance of about 1e-12 for alpha values, and looser near the critical point.
2. The critical-point guard (2.2) must be exactly 1 + 10 eps for the state at (Tc, rhoc) to agree at all. There cv, cp and w come from a near 0/0 and only a few digits can match.
3. Keep R per fluid. Do not replace it by the CODATA value for pure fluids.
4. Mixtures use R = 8.31446261815324 and the ratio R_i/R inside alpha0, but not in the residual part.
5. Virial coefficients use delta = 1e-12.
6. Reducing point versus critical point: section 4.1.
7. The unphysical two-phase values of cv, cp (7.2) are returned without an error.
8. Offsets accumulate (6.1). Switching reference states repeatedly leaves small rounding residue.

---

## 12. Reference values and verification

### 12.1 Verification done for this specification

A small C# program (scratch folder `probe-02-helmholtz-terms`) evaluated alphar and alpha0 straight from the JSON files with the formulas of sections 2, 3 and 4, and compared with the released 8.1.0 DLL. 136 fluids, two states each (tau = 1.25, delta = 0.3 and tau = 0.8, delta = 1.4, phase forced). Derivatives of the own evaluation were numerical.

| Quantity | Largest relative difference |
|---|---|
| alphar | 2.5e-15 |
| alphar_d | 2.0e-10 (limited by the numerical derivative) |
| alphar_t | 5.8e-11 (same) |
| alpha0 | 1.2e-13 |
| alpha0_t | 8.8e-12 (same) |
| cp0 | 1.8e-10 (same) |

The association term was checked by loading the second methanol EOS as a new fluid: alphar agreed to all digits at three states, first derivatives to about 1e-11. `R1224yd(Z)` has a JSON file but is not in the released DLL.
The second- and higher-order derivative formulas were checked by hand derivation, not by the program.

### 12.2 Values from the DLL (phase forced to gas, inputs rho molar and T)

| Fluid | T / K | rho / mol/m3 | alphar | alphar_d | alphar_t |
|---|---|---|---|---|---|
| Water | 500 | 46517.487278013294 | -3.4269320568155854 | -0.36436665036388133 | -5.8140343523841596 |
| Water | 647 | 19872.032988906965 | -1.2120265650414654 | -0.7140120243712853 | -3.217225007751657 |
| Water | 647.096 | 17873.727995609057 | -1.1286403841498263 | -0.7705590295466399 | -3.054381456453346 |
| CarbonDioxide | 310 | 8000 | -0.7525674116915614 | -0.806507412969128 | -1.8609292764637662 |
| Ammonia | 420 | 12000 | -0.9150827920460054 | -0.7599361106501374 | -2.344820293552389 |
| Methanol | 400 | 20000 | -3.5722188269146966 | -0.5206403070062972 | -6.8824158902489145 |
| R125 | 300 | 9000 | -2.0341552677291252 | -0.5808757998778854 | -4.321393373171331 |
| Nitrogen | 300 | 100 | -0.00044831781044368216 | -0.04935078999456802 | -0.01363741160220822 |
| Helium | 10 | 5000 | -0.11080337425568908 | -0.36726953069286755 | -0.38191387150261064 |
| R134a | 350 | 1000 | -0.3080315867596869 | -1.4565746657108103 | -0.7635405531837894 |
| n-Propane | 300 | 100 | -0.038446789027382335 | -1.9174397389011013 | -0.06717896554739647 |

The first two water states are the test states of the IAPWS-95 release.

| Fluid, T | alpha0 | alpha0_t | p / Pa | cv | cp | w / m/s | h / J/mol | s / J/mol/K |
|---|---|---|---|---|---|---|---|---|
| Water 500 | 2.047977334795937 | 9.046111061752395 | 10000385.800921902 | 58.02829853879461 | 82.91030742840367 | 1271.2844091476063 | 17604.188843580007 | 46.24355690704145 |
| Water 647 | -1.5631960505251727 | 9.803439179390018 | 22038475.57065112 | 111.39123542532217 | 63626.29514292062 | 252.14507827000466 | 36544.14576726242 | 77.84258705496961 |
| Water 647.096 | -1.6706321353000106 | 9.80394866789502 | 22064000.000001147 | 36610.524399306 | 1.3460946546730932e15 | 14.813404963721124 | 37548.435030858236 | 79.39259955671312 |
| CarbonDioxide 310 | -1.5325233983602804 | 7.976147030568246 | 8098334.159929327 | 52.2124369778375 | 534.554371172459 | 191.7442740582349 | 16475.70201129108 | 68.88137891140644 |
| Ammonia 420 | -1.4676356057150015 | 8.893167029374174 | 14003274.404955005 | 56.09753391937415 | 494.3022066172861 | 337.613573872038 | 23248.0453795713 | 72.38507787058299 |
| Methanol 400 | 3.4182662654917504 | 8.491983605284918 | -12323447.932690516 | 92.03786733842495 | 122.08902984350568 | 554.3990797153161 | 6254.247665559433 | 18.456085648384754 |
| R125 300 | -2.8824537256101506 | 14.62648217278614 | -2108598.007943805 | 103.20274713627047 | 249.44589287997405 | 204.32493295050446 | 28826.51941342327 | 137.74836807997622 |
| Nitrogen 300 | -19.655373974216893 | 5.93726956480815 | 249325.2325896375 | 20.82900718857625 | 29.2390517804801 | 353.38989275648345 | 8708.473174404206 | 184.14593383364365 |
| Helium 10 | -1.8122369113159273 | 3.3546772119746326 | 371807.60160870943 | 12.461305380712785 | 24.766306694376865 | 181.76241272231886 | 202.7733414958777 | 28.830223265579303 |
| R134a 350 | -6.20118193758786 | 14.54145047441736 | 2058714.91627969 | 98.44941240318187 | 140.3105994520907 | 134.61690701094616 | 44923.291149911296 | 176.5908848913715 |
| n-Propane 300 | -4.025911245922086 | 8.31204043923903 | 239868.66058753172 | 66.22025800385839 | 76.04573204242847 | 244.92902546197428 | 27755.263772938455 | 118.31491496977284 |

Methanol and R125 are metastable or unstable single-phase evaluations at negative pressure. They are still good arithmetic checks.

Mixture Methane 0.4 / Ethane 0.6 (mole), T = 300 K, rho = 40 mol/m3: Tr = 261.85335834920215, rhor = 7900.614719805612, alphar = -0.004576467938917228, alphar_d = -0.9032993782514924, alphar_t = -0.011369030744578883, alpha0 = -7.038231297013944, alpha0_t = 7.127876228378236, p = 99317.25585017503, cv = 37.66685225577286, cp = 46.14808896308869, w = 351.856607634044, h = 17976.7770830263, s = 110.20331417777969.

### 12.3 Coefficient sets for single-term tests

`src/Helmholtz.cpp:1608-1812` holds one small coefficient set per term type. The original compares every analytic derivative with a numerical one at tau = 1.3, delta = 0.9, tolerance 1e-9 (1e-7 for the GERG and CP0PolyT terms). Reuse the approach. Add t = -1 for CP0PolyT and fourth order for the association term, which the original tests leave out.

---

## 13. Suspected bugs

"Proven" means a numerical contradiction was shown with the released DLL. "By analysis" means shown on paper only.

### B1. Mixture alpha0 uses critical instead of reducing constants (proven)

`HelmholtzEOSMixtureBackend.cpp:4146-4150, 4238-4242`. The component alpha0 is a function of T_red,i/T and rho/rho_red,i, but is given Tc_i/T and rho/rhoc_i. For fluids where the two points differ the mixture does not tend to the pure fluid when x_i tends to 1.
At 400 K and 40 mol/m3, x = 1 - 1e-13:

| Component (other) | mixture h, s | pure h, s |
|---|---|---|
| Methanol (Water) | 39257.196, 113.25474 | 39289.644, 113.43525 |
| Helium (Nitrogen) | 8336.3928, 116.05631 | 8336.3917, 115.70681 |
| Water (Ethane), control | 49135.584, 132.80029 | 49135.549, 132.80029 |

Helium's entropy error 0.3495 J/mol/K equals R ln(18130/17383.7). cp0 of methanol is also off (51.6469 against 51.5914). Correction: use the EOS reducing constants of the component. The small control difference comes from R_i against R and is expected.

### B2. Chemical potential of a pure fluid is not g (proven)

`HelmholtzEOSMixtureBackend.cpp:4010-4015`, same cause as B1. (mu - g)/RT at 1.1 Tc, 0.05 rhoc: Water 0, Methanol 1.44e-2, MDM -1.02e-2, HydrogenChloride 3.4e-3, Helium -4.2e-2, R11 -2.1e-2. For a pure fluid mu must equal g.

### B3. sum x_i mu_i is not g for mixtures (proven, small)

g includes R_i/R in alpha0, mu_i does not (`:4010-4015` against `:4151`). At 400 K, 40 mol/m3: Methane/Ethane 0.5/0.5 difference 3.3e-5 RT; Nitrogen/Oxygen 0.79/0.21 2.1e-5 RT. Those four fluids have equal reducing and critical points, so this is not B1. Either treatment of R can be argued for, but the two must agree. The same factor also multiplies ln x_i in alpha0, whereas Table B5 of GERG-2008 as quoted in the source comment (`HelmholtzEOSMixtureBackend.h:713`) has no factor there.

### B4. GERG sinh/cosh ideal terms are wrong in mixtures (proven, user fluids only)

The term computes s = theta Tc/T_red and multiplies by its tau argument. In a mixture T_red = Tr is registered and tau_i = Tc_i/T is passed, so the argument becomes theta Tc^2/(Tr T) instead of theta Tc/T (`:4154, :4246`). Ethane was reloaded with GERG-2004 style sinh/cosh terms: 0.5/0.5 with Methane at 300 K gives cp0 = 41.5195, the mole average of the two pure values is 45.2948 J/mol/K. Ideal-gas cp0 must be the mole average. No bundled fluid uses these terms.

### B5. Association term has no fourth derivatives (by analysis)

`Helmholtz.cpp:1231-1264` adds nothing to any order-4 value; the single-value accessors return 1e99 (`Helmholtz.h:765-779`). The closed form in 2.4 shows that they are not zero. Only the density solver's third pressure derivative and mixture critical-point code are affected, and no bundled default EOS uses the term. Providing the correct values cannot change a converged result except through a different iteration path.

### B6. CP0PolyT fourth derivative for t = -1 (by analysis)

`Helmholtz.cpp:1451` has -3c/(Tc tau^3). Differentiating the third derivative c/(Tc tau^2) gives -2c/(Tc tau^3), and the general branch at t = -1 also gives -2. Not reachable through public outputs (order 4 of alpha0 is never requested). Only n-Undecane has such a coefficient.

### B7. Reference state "RESET" does nothing (proven against the documentation)

Documented as "Remove the offset" (`include/CoolProp/CoolProp.h:147`, `AbstractState.h:904`). It adds zero to the stored offset. R134a, 300 K, 101325 Pa: default h = 426102.81986919814 J/kg; after NBP 260292.61058040455; after RESET (reports success) still 260292.61058040455; after DEF 426102.81986919814. Unclear intent: it may have meant removal of the *core* offset too. Decide explicitly; treating it like DEF fits the documentation best.

### B8. Splined (d rho/dp)_h is not the derivative of the splined density (proven)

`HelmholtzEOSMixtureBackend.cpp:4676-4702`. L_p and E_p are taken at constant h rather than along the curves on which L and E are defined (the source marks one line with a question mark). R134a, p = 5e5 Pa, x_end = 0.1, h fixed:

| Q | DLL | central difference of the DLL's own splined density | with corrected L_p, E_p |
|---|---|---|---|
| 0.02 | 0.04241853276 | 0.04200579997 | 0.04200579997 |
| 0.05 | 0.06900643793 | 0.0674427198 | 0.0674427198 |
| 0.08 | 0.04980955295 | 0.04822072653 | 0.04822072653 |

Correction: L_p = (d2 rho/dh dp) + (d2 rho/dh2)_p h'_p at the bubble point, and E_p = (d2 rho/dh dp) + (d2 rho/dh2)_p dh_e/dp with (d2 rho/dh2)_p = 2 rho^3 k^2 in the dome and h_e = h' + x_end (h'' - h'). (d rho/dh)_p of the spline is correct.

### B9. R123 ideal-gas term uses another Tc than tau (data, by analysis)

`dev/fluids/R123.json`, first EOS: Tc = 456.82 K in the cp0 terms, reducing temperature 456.831 K. The polynomial is therefore evaluated at T*(456.82/456.831), a relative temperature error of 2.4e-5. Compare cp0 from the published correlation at T with the output. Effect far below the uncertainty; keep the data as it is.

### B10. Splined two-phase results ignore a changed x_end (proven)

`:4605, 4610, 4617`. R134a, 5e5 Pa, Q = 0.05: x_end = 0.1 gives 7244.38376410871 mol/m3; asking the same state again with 0.3 returns 7244.38376410871; a fresh state gives 11166.031736265735.

### B11. Custom reference state on a mixture object (by analysis)

`HelmholtzEOSMixtureBackend.cpp:5131-5132`. For every component the "current" h and s are taken from the whole mixture, not from the pure component object made just before. After the call no component satisfies h_i(T, rho) = h0. To prove: call it on a two-component state from C++ and evaluate the components (the flat C interface has no such function). Correct for pure fluids. The library-level function is not affected.

---

## 14. What was not covered

* Mixture departure functions, reducing functions and composition derivatives; saturation and density solvers; superancillary curves; cubic alphar. Other specifications.
* Excess properties with a zero mole fraction: ln 0 is not guarded, the expected result is NaN. Not run, because the C interface does not expose excess properties.
* The mixture slopes of 9.1 were read but not checked numerically.
* Whether a state-level reference change reaches the saturated liquid and vapour sub-states of that state was not established.
