# How a state is found in a grid

This describes the search in the tables BICUBIC and TTSE: its steps, the reason for their order, which check covers which
error, and where the numbers in it come from. The classes are in `src/CoolPropSharp/Tables/Grids`:

| Class | Task |
|---|---|
| `GridStateFinder` | Does the fluid boil? If not, on which side of the saturation curve is it, and does the result fit the curve? |
| `GridSearch` | Finds the state along a row or a column, if only one of its properties is a variable of the table |
| `PositionChoice` | Chooses the position whose formula describes a state |
| `CurveFittedInterpolation` | Corrects a formula that is used beside the saturation curve, so that it agrees with the curve |
| `SaturationCheck` | Compares a state with the saturation curve, one method for each kind of error |

A **position** is what has one formula: for BICUBIC a cell with four points, for TTSE the surroundings of one point. A **hole**
is a point without values, because the equation has none there: the fluid boils, is frozen, or is beyond the range.

There are two tables. That of enthalpy and pressure is used when the pressure is known, that of temperature and pressure when
the temperature is known. Only the second one jumps at the saturation curve: a cell there can have liquid at one point and gas at the
next. Its formula would give a density that no phase has.

## The steps

1. **Does the fluid boil?** The saturation curve is asked first, because it is much more exact than the table. If the given
   property lies between those of liquid and vapour, the state is finished. Otherwise the curve tells the side (`FluidSide`): liquid,
   gas, or `Any` above the critical point. All later steps use only positions of this side.
2. **Is the state in the table at all?** From temperature, a gas can be thinner than every one in the table. This is checked before the
   search (`IsThinnerThanTable`), because the formula of a warmer place could still have the wanted property.
   A gas that is thinner by less than the error of the table is returned at the lowest pressure (`ThinnestGas`).
3. **Find the position.**
   * If both variables of the table are known (pressure with temperature or enthalpy), `PositionChoice.At` takes the first of these that
     exists:
     1. the state's **own position**. This is the normal case, inside the table and away from the curve;
     2. the **nearest substitute** of the right side within reach. This is the case beside the saturation curve;
     3. a **neighbour of the hole**, if the own position has one, in the order of the original. Only some very cold liquids get this far.
        The original always looks here first.
   * If only one variable is known, `GridSearch` solves the formulas along the row or column for the other one:
     1. at the **own positions** next to an estimate. A solution counts only if it lies in the position to which its formula
        belongs. Most states are found here;
     2. **beside the curve**: with the formula that `PositionChoice.At` chooses for the curve itself, then with the one for the
        solution, until both are the same (`SolutionBesideCurve`);
     3. at all other **own positions**, going outward from the estimate;
     4. at the **substitutes** around the estimate, if there is none. The state is then beside a hole or the curve, or in the gap
        between two Taylor series, where the value jumps. If there is a solution, but its formula bends back, a substitute is taken
        only if it is made for almost the same place;
     5. for `FluidSide.Any` only, a solution in a **wider gap**. Close to the critical point the series are farther apart.
   * For `FluidSide.Any`, `IsolineEstimate` also tells where the state **should be**. It finds the wanted property in the two rows or
     columns beside the state and draws a straight line between these two places. In a column it interpolates the pressure as a function of
     density, with its slopes and with the critical density: the density itself grows by a multiple from one row to the next there, but the
     pressure is only flat. An entropy is converted to a density first. Along a line of constant density the pressure is almost
     proportional to the temperature, even next to the critical point. If the own solution is farther from the expected place than a
     quarter of a step, or than 5 % of the distance between the two places, the substitutes are examined, too. The one is
     taken that is the best compromise between the distance from its own position and the distance from the expected place. The second one
     counts half where the estimate is rough, and one and a half times where it is good (`IsEstimateGood`): from temperature with density,
     and with entropy if the colder column is not below the critical temperature. There a substitute is not refused because its position
     has another solution. 1-butene at 419.973 K and 3328.09 mol/m3, TTSE with 100 x 80 points: the series of the state's own row gives
     3.38 MPa, the one above it 4.73 MPa, as in the original. The series of the next column has 4.028 MPa, 0.47 steps beside its place, and
     4.029 is right.
     The same decides between the substitutes in a gap. TTSE for water at 659.6054318 K and 9735.35086 mol/m3: two series are 0.21 and
     0.25 steps outside of their places. The nearer one has 24.29 MPa, the other one 23.360 MPa, and 23.356 is right.
     A line of constant entropy is smooth only in a gas. In a liquid it has a bend at the saturation curve. So for an entropy
     below the critical one, the estimate is used only if the colder column is not more than 2 % below the critical temperature
     (`IsIsolineSmooth`).
     Such a line is not straight either. The pressure of an ideal gas rises with the power cp/R of the temperature, and for some large
     molecules this is above 100. So above the critical temperature the logarithm of the pressure is interpolated between the two columns as a
     straight function of the logarithm of the temperature. The own solution is then accepted up to 1.5 times the distance
     between this place and that of the plain straight line, if this is more than a quarter of a step (`ErrorOfPowerLaw`).
4. **Is the state hotter than the table of enthalpy?** Some cubic equations have a heat capacity that becomes negative far above the
   critical temperature. The table of enthalpy then ends at a state that is much colder than the last column of the table of
   temperature. Such a gas is searched in the table of temperature (`IsBeyondHighestEnthalpy`), and so is a **cold liquid** for which the
   table of enthalpy has no points.
5. **A liquid that is about to boil** (from temperature only). The density of a cold liquid hardly depends on pressure, so the small error of the
   table can lead below the boiling pressure. If the property also fits at the boiling pressure, the liquid is returned there.
6. **Does the state fit the saturation curve?** If not, the search from temperature is repeated once with only those solutions that do.
   If there is none, the state is refused. An imposed phase is not compared with the curve, because it may be beyond it. Its search begins at the curve
   all the same.

## Which check covers which error

| Check | After step | Error that it finds |
|---|---|---|
| `HasDensityOfSide` | 3 | The formula gives a density of the other phase, or none. For a liquid, also one much higher than at its points |
| `IsWarmedByHeat` | 3, search only | Next to the critical point the formula bends back and has the property a second time |
| `IsContradicted` | 3, search only | The solution lies in another position, which does not have it |
| `IsPossible` in `GridSearch.InRow` | 3, from pressure | The solution is more than one column beyond the curve |
| `IsFarBeyondBoiling` | 3, from pressure | A liquid much warmer than when it boils, or a gas much colder |
| `Fits` | 5, from temperature | A pressure on the wrong side of the curve, a gas above the critical pressure, or an enthalpy far from that on the curve |
| `CheckedCondition` | last, with temperature | The final density is that of the other phase |

## Where the numbers come from

They were examined with eight fluids: water, carbon dioxide, propane, R134a, ammonia, nitrogen and decane with the equations of
CoolProp, and propane with SRK. The tables had 100 x 80 points, which is small, so that errors show. For each fluid there were
1200 random states, given by one of six pairs of properties, and both methods. Half of the states are where the search is difficult:

* **liquid** and **gas**: any temperature up to 0.9995 Tc, half of them above 0.9 Tc, and a pressure up to 50 % beside that of boiling;
* **supercritical**: 0.98 to 1.1 Tc and 1 to 1.6 pc;
* **frozen**: compressed liquid up to 15 % above the lowest temperature, where the table has holes.

The error of a state is the largest one of temperature, density, and enthalpy divided by 5 R Tc, compared with the equations.
In the following table, *refused* is the number of refusals and *wrong* that of errors above 10 %, of 4800 questions in each region.
The last column is the error that 90 % of the answers stay below. One number was changed at a time. The number in use is in bold.

| Constant | Value | Region | Refused | Wrong | 90 % below |
|---|---|---|---|---|---|
| All as they are | | liquid | 228 | 45 | 0.5 % |
| | | gas | 98 | 67 | 0.9 % |
| | | supercritical | 5 | 148 | 1.8 % |
| | | frozen | 77 | 32 | 0.5 % |
| `LongestExtrapolation` | 2, **3**, 4 | liquid | 244, 228, 214 | 44, 45, 45 | 0.5 % |
| | | gas | 103, 98, 95 | 66, 67, 69 | 0.9 % |
| `LongestExtrapolationWithoutBoiling` | 0, **1**, 2, 3 | frozen | 308, 77, 76, 75 | 19, 32, 33, 34 | 0.2, 0.5, 0.5, 0.5 % |
| `LongestExtrapolationOfLiquidToLowerPressure` | 8, **16**, 32 | liquid | 289, 228, 177 | 45, 45, 53 | 0.5, 0.5, 0.6 % |
| `WeightOfPressureInGas` | 1, **1.5**, 2, 3 | gas | 98, 98, 99, 100 | 63, 67, 67, 71 | 0.9 % |
| `Tolerance` of the density of a liquid | 1.03, **1.1**, 1.3 | liquid | 311, 228, 185 | 45, 45, 46 | 0.5, 0.5, 0.6 % |
| | | frozen | 121, 77, 18 | 32, 32, 32 | 0.4, 0.5, 0.6 % |
| `Small` in `IsNearlyIncompressible` | 0.03, **0.1**, 0.3 | liquid | 275, 228, 178 | 45, 45, 47 | 0.5 % |
| | | frozen | 134, 77, 18 | 32, 32, 32 | 0.4, 0.5, 0.5 % |
| `WidthOfGap` | 0.1, **0.25**, 0.5 | liquid | 239, 228, 215 | 45, 45, 45 | 0.5 % |
| | | supercritical | 14, 5, 5 | 148, 148, 148 | 1.8 % |
| `WidthOfGapNearCriticalPoint` | 0.25, **0.5**, 1 | supercritical | 16, 5, 4 | 148, 148, 148 | 1.8 % |
| `LargestErrorBeyondCurve` | 0.05, **0.1**, 0.2 | liquid | 254, 228, 194 | 45, 45, 45 | 0.5 % |
| | | gas | 101, 98, 127 | 67, 67, 66 | 0.9 % |
| `LargestErrorOfTemperature` | 0.01, **0.02**, 0.04 | gas | 113, 98, 82 | 65, 67, 69 | 0.9, 0.9, 1.0 % |
| `UsualErrorOfPressure` | 0.01, **0.02**, 0.05 | gas | 100, 98, 93 | 67, 67, 67 | 0.9 % |
| `largestDifference` of the enthalpy | 2, 4, **8** | gas | 144, 98, 98 | 67, 67, 67 | 0.9 % |
| `ErrorOfLiquidDensity` | 1e-5, **1e-4**, 1e-3 | liquid | 235, 228, 223 | 45, 45, 45 | 0.5 % |
| `EntropyErrorOfTable` | 1e-4, **1e-3**, 1e-2 | liquid | 234, 228, 225 | 45, 45, 45 | 0.5 % |
| `ErrorOfThinDensity`, `ErrorOfThinEntropy` | a third, **as it is**, three times | all | no change | no change | no change |

The study was made on 28 December 2026 with the search of that day. Afterwards `largestDifference` was raised from 4 to 8 for a known density, because a
gas of water at 646.559 K and 7809.72 mol/m3 is right and was refused, and `IsolineEstimate` was added. Its two numbers have a study
of their own, with 4000 states for each of five tables (TTSE of carbon dioxide, nitrogen, and propane and R134a with PR, BICUBIC of water).
Of 8000 questions above the critical temperature from temperature with density or entropy, 1021 answers were wrong by more than 1 % if every
distance above a quarter of a step counted. With a `RelativeError` of 5 % they are 1015, and with the choice between substitutes 1004. With 10 %
they were 1003, but one of them was wrong by 99 %.

A study of 29 December 2026 looked at entropy with twelve more tables, BICUBIC and TTSE of nine fluids. All questions give temperature and
entropy.

* **`NearlyCritical` and the side of a line of constant entropy.** 3000 states each from 1.0002 to 1.05 times the critical temperature and
  up to 1.8 times the critical pressure. The table shows how many pressures were wrong by more than 10 %, for liquids and for gases (entropy
  below and above the critical one).

  | Table | no estimate | always | colder column above 0.98 Tc | **the same, and every gas** |
  |---|---|---|---|---|
  | BICUBIC hydrogen, usual grid | 571, 83 | 1865, 18 | 571, 83 | 571, 18 |
  | BICUBIC neon, usual grid | 77, 0 | 119, 0 | 77, 0 | 77, 0 |
  | BICUBIC deuterium, usual grid | 151, 113 | 232, 8 | 151, 113 | 151, 8 |
  | BICUBIC nitrogen, usual grid | 314, 469 | 370, 59 | 314, 469 | 314, 59 |
  | BICUBIC ethanol, 100 x 80 | 220, 0 | 70, 0 | 70, 0 | 70, 0 |
  | TTSE nitrogen, 100 x 80 | 192, 592 | 1516, 483 | 192, 592 | 192, 483 |
  | TTSE carbon dioxide, 100 x 80 | 37, 85 | 87, 39 | 87, 39 | 87, 39 |

  It is not the best choice everywhere: TTSE of argon would have 80 instead of 256 wrong liquids with the estimate.
* **`largestDifference` for a known entropy** is 4. 1200 gases each from 0.98 to 0.9999 times the critical temperature and at most 20 % below
  the vapour pressure: with 8, small BICUBIC tables of ethanol had 39 densities that were wrong by more than 20 %, with 4 only 2. The price
  is that more states are refused, 129 instead of 9. For a known density no such error was seen with either limit.

A study of 31 December 2026 is about the pressure from temperature with density or entropy next to the critical point, before and after
`IsolineEstimate` got its interpolation of the pressure and `WeightOfGoodEstimate`. 1200 states for each of 16 fluids with 100 x 80
points and of 8 fluids with 200 x 200. The numbers are the pressures that are wrong by more than 1, 3 and 10 %, and the refusals.

| Table | Given | Before | **Now** |
|---|---|---|---|
| TTSE, 100 x 80 | density | 5520, 2571, 856, 107 | 5220, 2295, 828, 42 |
| | entropy | 5562, 2898, 814, 98 | 5583, 2883, 772, 98 |
| BICUBIC, 100 x 80 | density | 8530, 5867, 2070, 0 | 8129, 5177, 1558, 0 |
| | entropy | 8280, 5555, 1658, 0 | 8199, 5450, 1578, 0 |
| TTSE, 200 x 200 | density | 1807, 833, 249, 58 | 1734, 732, 168, 29 |
| | entropy | 1978, 985, 289, 40 | 1997, 991, 289, 40 |
| BICUBIC, 200 x 200 | density | 2384, 1229, 271, 0 | 2268, 1134, 234, 0 |
| | entropy | 2342, 1272, 273, 0 | 2304, 1250, 272, 0 |

A study of 1 January 2027 is about the estimate for a known entropy above the critical temperature. Until then it was a straight line in the
pressure, and many hot gases of large molecules were wrong by more than 10 %. PR, MD3M with 375 x 80 points at 1527.6307 K and 1170.14442 J/(mol K), TTSE: 9180.36 Pa is right,
the old estimate led to 9506.9, now it is 9180.34. The 43 grids are 18 fluids with 100 x 80 points, 9 with 200 x 200, and 9 with PR and 7
with SRK with 375 x 80. There are 1000 random states for each grid and region, and 2000 in the first one. The numbers are the
pressures that are wrong by more than 1, 3 and 10 %, and the refusals. The states are the same in each row. "No estimate" means for entropy only.

| T / Tc | p / pc | Method | Original | No estimate | Before | Before, only below 1.02 Tc | **Now** |
|---|---|---|---|---|---|---|---|
| 1.0002 to 1.05 | 0.5 to 1.8 | BICUBIC | 40174, 32817, 25950, 1122 | 24071, 15419, 6612, 0 | 22373, 13407, 5087, 0 | 22299, 13280, 4969, 0 | 21384, 11868, 3009, 0 |
| | | TTSE | 36215, 25820, 15188, 14612 | 17286, 9619, 3286, 614 | 15785, 8579, 3212, 613 | 15932, 8710, 3265, 613 | 14905, 7278, 2073, 613 |
| 1.0002 to 1.05 | 0.0001 to 0.5 | BICUBIC | 10992, 9090, 6250, 6558 | 102, 48, 15, 6224 | 66, 13, 7, 6224 | 66, 13, 7, 6224 | 59, 6, 0, 6224 |
| | | TTSE | 9004, 4689, 693, 17365 | 128, 37, 0, 6221 | 2459, 1528, 964, 6221 | 2355, 1487, 954, 6221 | 285, 3, 0, 6221 |
| 1.0002 to 1.05 | 1.8 to 20 | BICUBIC | 22318, 19028, 13920, 1070 | 694, 347, 117, 0 | 1534, 1188, 947, 0 | 1527, 1181, 940, 0 | 711, 362, 130, 0 |
| | | TTSE | 14839, 9997, 5157, 16975 | 966, 371, 176, 0 | 3228, 1654, 422, 0 | 3035, 1572, 422, 0 | 976, 339, 118, 0 |
| 1.05 to 1.3 | 0.001 to 5 | BICUBIC | 11209, 8915, 5884, 3678 | 576, 362, 182, 3017 | 511, 247, 85, 3017 | 456, 205, 33, 3017 | 434, 176, 20, 3017 |
| | | TTSE | 9721, 5156, 1297, 14164 | 506, 179, 49, 3028 | 2166, 988, 187, 3028 | 448, 165, 45, 3028 | 437, 138, 25, 3028 |
| 1.3 to 3 | 0.00001 to 20 | BICUBIC | 8672, 7036, 4239, 6341 | 3, 0, 0, 6201 | 6, 0, 0, 6201 | 3, 0, 0, 6201 | 3, 0, 0, 6201 |
| | | TTSE | 8314, 4238, 604, 15433 | 6, 0, 0, 6200 | 1301, 656, 159, 6200 | 6, 0, 0, 6200 | 6, 0, 0, 6200 |

* **Refusals.** All of ours are gases that are thinner than the table, except for 613 TTSE states in the first region and 12 in the fourth. They
  were refused before, too, and were not examined.
* **A limit alone** would repair the hot gases, but not those close to the critical temperature.
* **From the critical temperature on.** If the colder column is below it, the plain straight line is better for a gas. With the power law
  everywhere, BICUBIC of hydrogen with the usual grid had 205 instead of 161 wrong pressures (more than 10 %) in 1000 states. Now BICUBIC of hydrogen,
  neon, deuterium and nitrogen with the usual grid is as before.
* **`ErrorOfPowerLaw`.** In new states of the first region, 1, 1.5, 2, 3 and 5 gave 36147, 35810, 35700, 35771 and 36202 pressures wrong by more
  than 1 %. Compared with 1, 1.5 made no table clearly worse. 2 did: BICUBIC of n-octane with SRK, 489 instead of 462 of 2000.
* **Not everything became better.** The largest losses are in the first region, among 2000 pressures each: TTSE of MD3M with 100 x 80 points has 356 instead of 327
  that are wrong by more than 1 %, but 6 instead of 10 by more than 10 %. BICUBIC of R134a with PR has 470 instead of 446, TTSE of
  ammonia with SRK 253 instead of 237, and TTSE of nitrogen with PR 210 instead of 195. A curve that also has the right slopes at both
  columns did not help these four either, so the law stays simple.
* **Two other ideas were not used.** They were tried with 1000 states for each of the 86 tables from 0.98 to 1.05 Tc and up to 1.8 pc, and all seven
  pairs of properties. If rows count 1.5 times above the critical pressure, as for a gas, 4101 instead of 4080 BICUBIC states
  from pressure and density are wrong by more than 1 %, and 3747 instead of 3729 from enthalpy. TTSE hardly changes. If all own solutions are compared with the
  expected place, and not only the first one, the numbers are the same, except for two states less above 3 %.
* **The search along a row** has the same kind of estimate. From 1.1 to 3 Tc and up to 20 pc it makes almost no difference.
  Only TTSE with density would be a little better without it, with 761 instead of 807 of 43000 states wrong by more than 1 %.

A second study of 29 December 2026 is about the gap between the saturation curve and the nearest usable position. Before, a formula was
only extrapolated there, as in the original. Now `CurveFittedInterpolation` subtracts its error at the curve. The states are up to 15 % above or
below the vapour pressure, 150 for each side of each table: BICUBIC of ethanol, R245ca, methyl oleate, R124 and water, and of dodecane with
SRK, TTSE of water, MD2M and R1243zf, and of hexane and R1234yf with PR. All but the 200 x 200 points of water are small tables. An error is that of
the pressure, ten times that of the temperature, or 0.3 times that of the enthalpy divided by R Tc. The table shows how many states
from 0.93 to 0.9995 times the critical temperature are wrong by more than 1 % or refused, in the original, before, and **now**.

| Given | BICUBIC liquid | BICUBIC gas | TTSE liquid | TTSE gas |
|---|---|---|---|---|
| Pressure and density | 289, 101, **65** | 275, 225, **110** | 439, 26, **25** | 254, 84, **78** |
| Pressure and entropy | 120, 14, **12** | 40, 37, **8** | 122, 14, **4** | 46, 16, **16** |
| Temperature and density | 889, 354, **96** | 791, 216, **51** | 738, 298, **219** | 261, 151, **54** |
| Temperature and entropy | 893, 346, **102** | 680, 173, **48** | 748, 299, **223** | 347, 139, **47** |

The first version of the correction was measured with these states only, and only its values and heat capacities. Independent checks then found
that it had spoiled other properties at other temperatures. So the final version was measured in all regions beside the curve, with
all seven pairs of properties and with the properties that come from slopes. The 16 tables are carbon dioxide, R134a, water, SRK octane, argon,
oxygen, R407C, hydrogen and toluene with 100 x 80 points, and nitrogen, ethanol, propane, R1234yf, isobutane, methane and PR methane with
the usual 200 x 200, each for BICUBIC and TTSE. Hydrogen, toluene and PR methane had no part in any choice. The table shows how many answers were refused, how many states were wrong by more than 1 %, and how many
heat capacities, speeds of sound and compressibilities by more than 5 %, before the correction and **now**. A refusal counts as wrong everywhere.

  | Region | Questions | Refused | State | cp | cv | Speed of sound | Compressibility |
  |---|---|---|---|---|---|---|---|
  | Liquid, 0.45 to 0.8 Tc | 13440 | 1049, **658** | 1964, **1303** | 1426, **1405** | 1457, **1466** | 1981, **1935** | 2724, **2582** |
  | Liquid, 0.8 to 0.93 Tc | 13440 | 436, **115** | 1177, **500** | 1536, **1353** | 686, **413** | 1631, **1548** | 2663, **2585** |
  | Liquid, 0.93 to 0.99 Tc | 13440 | 426, **41** | 2799, **1831** | 4430, **3497** | 1597, **1773** | 3549, **3633** | 5615, **4948** |
  | Liquid, 0.99 to 0.9995 Tc | 13440 | 773, **104** | 4172, **3149** | 7598, **7020** | 4291, **3660** | 6594, **6048** | 8727, **8536** |
  | Gas, 0.45 to 0.8 Tc | 13440 | 465, **85** | 2349, **491** | 1439, **445** | 975, **243** | 981, **137** | 1578, **274** |
  | Gas, 0.8 to 0.93 Tc | 13440 | 349, **0** | 2253, **630** | 2754, **1038** | 1445, **200** | 863, **215** | 2463, **997** |
  | Gas, 0.93 to 0.99 Tc | 13440 | 543, **8** | 3157, **1257** | 4840, **3360** | 2141, **907** | 2411, **1622** | 4836, **3199** |
  | Gas, 0.99 to 0.9995 Tc | 13440 | 1087, **161** | 4704, **2706** | 7158, **6032** | 3426, **2327** | 4175, **4067** | 7266, **5929** |
  | Gas, 1 to 1.1 Tc, below pc | 13440 | 71, **39** | 1611, **1544** | 1806, **1571** | 569, **619** | 937, **997** | 2081, **1836** |
  | Superheated liquid (imposed) | 13048 | 884, **752** | 2127, **1405** | 2029, **1945** | 1492, **1503** | 2342, **2280** | 3092, **2998** |
  | Supercooled gas (imposed) | 12768 | 82, **81** | 2806, **886** | 2558, **1791** | 1541, **985** | 1142, **340** | 2556, **1530** |
  | Gas at the lowest pressure of the curve | 13440 | 1190, **882** | 3047, **2184** | 1551, **882** | 1551, **882** | 2214, **1240** | 2161, **1285** |

Not everything became better. From 0.93 to 0.99 Tc the speed of sound of BICUBIC liquids is wrong by more than 5 % in 1669 instead of
1436 of 6720 cases, and the compressibility of BICUBIC and TTSE liquids there by more than 50 % in 1875 instead of 1551 of 13440.

* **The law of the error.** The share of the error that a formula has already before the curve follows from how the formula is made
  (`ShareOfError`). A bicubic polynomial has right values and slopes at both ends of its cell, so its error grows as d²(d + 1)² with the
  distance d from the cell. The square of d alone gave 397 instead of 280 wrong states of 3360 just above the critical temperature, and
  1668 instead of 546 heat capacities of gases wrong by more than 1 % in an independent sample. Below a cell the second factor
  is left out: with it, 21 of 420 states of carbon dioxide above the critical pressure were refused, without it none.
* **The slopes of a series** have a law of their own, the third power of the distance from its point. A series is already a little wrong at
  the edge of its place. With the law of the values, that error had to disappear on the way to the curve, however short it was, and the heat capacity
  of argon became 200 instead of 43 J/(mol·K).
* **Cold liquids** keep the slopes of the plain formula below 0.93 Tc, and get all of the corrected ones above 0.96 Tc. The rounding of the
  saturation curve is larger than what a step of pressure changes there. See `ShareInSlopes`.
* **Above the critical temperature** the correction of a gas in the table of temperature fades to nothing at 1.02 Tc. An end at 1.005 or 1.01 Tc gave the
  same. A beginning already at 0.995 Tc refused 104 instead of 6 of 3360 gases below the critical temperature.
* **Beyond the curve**, for an imposed phase, the correction goes on: for a gas along the tangent, for a liquid as it is at the curve. If it
  became smaller again, 421 instead of 98 heat capacities of 2870 supercooled gases were wrong.
* **Direction.** In the table of temperature a liquid is compared with the curve at its temperature, and a gas at its pressure. The other way
  round, more than twice as many BICUBIC liquids were wrong. This was measured with the first version.
* **Points above the critical pressure** may belong to a corrected formula. Without them, 112 instead of 75 BICUBIC liquids from pressure
  and density were wrong. This was measured with the first version, too.
* **The nearest formula first.** The order of the original took a series that was one step too far away for many liquids. With the nearest
  one first, 531 instead of 739 speeds of sound of 3360 TTSE liquids from 0.8 to 0.93 Tc are wrong by more than 5 %.
* **From 0.9995 to 0.99999 times the critical temperature** the correction exchanges refusals for errors. Of 900 BICUBIC liquids from temperature and
  density, 199 were refused and 78 wrong by more than 5 %. Now none is refused and 34 are, in the original 835. But 654 instead of 426 of
  their heat capacities are wrong by more than 20 %.
* **Time.** The search from pressure or temperature with density or entropy has to look at several places next to the curve. For R134a with
  200x200 points and one phase, a state within 0.4 % of the pressure of the curve takes about 20 to 50 µs with BICUBIC and 10 to 20 µs with
  TTSE. Away from the curve it takes 3 to 20 µs, and from pressure and temperature 0.5 to 4 µs. The original needs 0.5 to 8 µs. The
  equation of state itself takes 0.5 to 3 µs for most of these inputs, so for a pure fluid a grid is no longer a way to save time.
* `MostColumns` was chosen and not studied.

What the first study shows:

* **Every number was chosen, and none is an optimum of this study.** Most of them exchange refusals for errors, and the errors change
  little within a factor of two. They can be changed without danger to ordinary states, but a new value has to pass the comparison
  with the original, too.
* **The result is the same with other states.** The study was repeated with a second set of random states. All numbers changed in the same
  direction, except for differences of one or two states.
* **Two are clearly limited.** Without any step at a hole, more than 200 more cold liquids are refused with both sets. With 32 instead of
  16 rows for a liquid the wrong answers rise from 45 to 53, and from 32 to 35 in the second set.
* **The weight of the pressure in a gas** could be 1 as well: that gave 63 instead of 67 wrong answers, and 63 instead of 69 in the second
  set. The value 1.5 comes from an earlier comparison of seven settings with states close to the curve, whose numbers were not kept. The
  difference is so small that it was not changed.
* **`ErrorOfThinDensity` and `ErrorOfThinEntropy`** did not matter for these states, except for one gas in the second set. They are for gases below
  the lowest pressure of the table, which the study does not contain. Their values are estimates.
* **Most errors above 10 % are next to the critical point**, and none of these numbers removes them. A finer grid does.
