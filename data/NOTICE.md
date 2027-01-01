# Origin of the data in this folder

This table names every file. The text below it gives the publications and licences.

| Files | Origin |
|---|---|
| `fluids/*.json`, `incompressible/*.json`, `cubics/all_cubic_fluids.json`, `pcsaft/all_pcsaft_fluids.json`, `pcsaft/mixture_binary_pairs_pcsaft.json`, `mixtures/mixture_binary_pairs.json`, `mixtures/mixture_departure_functions.json`, `mixtures/predefined_mixtures.json` | Files of CoolProp 8.1.0. The files in the table below have corrected numbers; the others are unmodified |
| `cubics/saturation_of_cubics.json`, `pcsaft/universal-constants.json`, all of `water97` and `highpressurewater`, `gerg/components.json`, `gerg/departure_functions.json`, `gerg/interactions.json`, and in `transport`: `carbon-dioxide-conductivity-1990.json`, `chung-viscosity.json`, `ethane-viscosity.json`, `heavy-water-conductivity.json`, `heavy-water-viscosity.json`, `heavy-water-viscosity-2007.json`, `helium-viscosity.json`, `methane-conductivity.json`, `methanol-viscosity.json`, `water-conductivity.json`, `water-viscosity.json`, `xylene-viscosity.json` | Made for CoolPropSharp, with coefficients that CoolProp has in its source code |
| All of `added-fluids`, `solids`, `dielectric`, `aga8` and `combustion`, `gerg/eos_lng.json`, in `mixtures`: `ammonia_water.json`, `added_binary_pairs.json`, `added_departure_functions.json`, `newer_binary_pairs.json`, `added_predefined_mixtures.json`, `dipole-moments.json`, `surface-tension-pairs.json`, and in `transport`: `nistir-8209.json`, `newer-models.json`, `entropy-scaling-viscosity.json`, `entropy-scaling-conductivity.json`, `ammonia-water-conductivity.json` | Made for CoolPropSharp, with numbers that CoolProp 8.1.0 does not have |
| `fluids/index.tsv`, `added-fluids/index.tsv` | Made for CoolPropSharp: the names and CAS numbers from the JSON files of the same folder |

The files of the first row come from https://github.com/CoolProp/CoolProp. The publications behind the coefficients are named
inside the files by their BibTeX keys. The superancillary equations stored in the fluid files were developed at NIST.

These files were changed for CoolPropSharp. `docs/DIFFERENCES.md` has the proof and the effect under the reference:

| File | What was corrected | Reference |
|---|---|---|
| `fluids/R245fa.json` | Ideal gas of the first equation, and the enthalpies and entropies that follow from it: the stored states and the curves `hL` and `sL` | 01-B-8 |
| `fluids/n-Pentane.json` | Sign of `Ai[0]` in the viscosity, and the note about it | 04-16.2 |
| `fluids/R22.json`, `fluids/R124.json` | Size and energy of the molecule for the conductivity | 04-16.4 |
| `fluids/Ethanol.json`, `fluids/EthylBenzene.json`, `fluids/m-Xylene.json`, `fluids/o-Xylene.json`, `fluids/p-Xylene.json`, `fluids/Toluene.json` | Constant `R0` of the critical enhancement of the conductivity | 04-16.10 |
| `fluids/Ethane.json` | Constant `R0` and reference temperature of the critical enhancement of the conductivity | 04-16.11 |
| `mixtures/mixture_binary_pairs.json` | gammaT of R1234yf with R1234ze(E) | 08-4.1 |
| `mixtures/mixture_departure_functions.json` | The first exponent `t` of the function R1234yf-R1234ze(E) | 08-4.1 |
| `pcsaft/all_pcsaft_fluids.json` | Parameters of ethyl propanoate. Right CAS numbers of methyl propanoate and furfural as further names | 09-P10, 09-P11 |
| `incompressible/T72.json` | Vapour pressure | 07-A10.8 |
| `incompressible/HC40.json` | Vapour pressure | 07-A10.9 |

The files in the subfolders `transport`, `water97`, `highpressurewater`, `gerg`, `added-fluids`, `solids`, `dielectric`, `aga8` and `combustion`, and the files
`cubics/saturation_of_cubics.json` and `pcsaft/universal-constants.json` were made for CoolPropSharp. Except for those named further below, they contain
coefficients that CoolProp keeps in its source code, in a new arrangement: those of transport correlations, of the
industrial formulation IAPWS-IF97, of the Gibbs energy of liquid water at high pressure, of GERG-2004 and GERG-2008, of the
saturation curves of cubic equations, and the universal constants of PC-SAFT. Each file names the publication that the
coefficients come from.

These files in the subfolder `mixtures` were made for CoolPropSharp as well, with coefficients that CoolProp 8.1.0 does not have:

* `ammonia_water.json`: the equation for ammonia and water of R. Tillner-Roth and D. G. Friend, J. Phys. Chem. Ref. Data 27 (1998)
  63, which IAPWS recommends in its guideline G4-01(2001). Its equation of pure ammonia is that of R. Tillner-Roth,
  F. Harms-Watzenberg and H. D. Baehr, DKV-Tagungsbericht 20 (1993) 167.
* `added_binary_pairs.json` and `added_departure_functions.json`: ammonia with water in mixtures of more components, from
  tables 4 and 5 of T. Neumann et al., Int. J. Thermophys. 44 (2023) 178 (EOS-CG-2021), published under the licence CC BY 4.0
  (https://creativecommons.org/licenses/by/4.0/). The arrangement of the numbers was changed. The other pairs are from:
  * the same article: ammonia with nitrogen, carbon monoxide, methane and hydrogen, sulfur dioxide with water, nitrogen and chlorine
  * R. Akasaka, S. Fukuda and Y. Higashi, ACS Omega 10 (2025) 4774, https://doi.org/10.1021/acsomega.4c09878: R1123 with R32, R1234yf
    and propane. The article has the licence CC BY-NC-ND; only the numbers were used.
  * M. O. McLinden et al., NIST IR 8570 (2025), a work of the United States government in the public domain: R1132a with R1234yf
* `newer_binary_pairs.json`: hydrogen with argon and neon from R. Beckmueller et al., Cryogenics 140 (2024) 103817. The article has the
  licence CC BY-NC; only the numbers were used.
* `added_binary_pairs.json`, the entries with `tier`: 139 pairs from the supplement of I. H. Bell and E. W. Lemmon, J. Chem. Eng. Data 61
  (2016) 3752, by authors of NIST. Only the numbers were used.
* `newer_binary_pairs.json` and the functions "...-EOS-CG-2021" in `added_departure_functions.json`: ten pairs from T. Neumann et al., Int. J.
  Thermophys. 44 (2023) 178, published under the licence CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/). The arrangement of
  the numbers was changed.
* `surface-tension-pairs.json`: 154 parameters of pairs from A. Metallinou Log, V. Diky and M. L. Huber, Int. J. Thermophys. 44 (2023)
  110, https://doi.org/10.1007/s10765-023-03216-z, published under the licence CC BY 4.0. The arrangement of the numbers was changed.
* `added_predefined_mixtures.json`: compositions of 36 refrigerant blends from the table of refrigerants of the European
  FluoroCarbons Technical Committee (June 2025), and from ASHRAE and UNEP, Update on New Refrigerants Designations and Safety
  Classifications (August 2023). The mole fractions were calculated for CoolPropSharp.
* `dipole-moments.json`: dipole moments of 93 fluids, with the source of each value. Most are from R. D. Nelson, D. R. Lide and
  A. A. Maryott, NSRDS-NBS 10 (1967), in the public domain.

These files in the subfolder `transport` also contain coefficients that CoolProp 8.1.0 does not have:

* `nistir-8209.json`: M. L. Huber, NIST Interagency/Internal Report 8209 (2018), doi 10.6028/NIST.IR.8209, tables 1 to 6. A report of
  the National Institute of Standards and Technology, a work of the United States government that is not subject to copyright in
  the United States. Its block `reference_models` repeats the correlations of nitrogen (Lemmon and Jacobsen, 2004) and of the
  conductivity of propane (Marsh et al., 2002) from CoolProp, the latter with another reducing density.
* `newer-models.json`: numerical values from these publications. Each fluid names its source.
  * S. G. Sotiriadou et al., Int. J. Thermophys. 46 (2025) 3 (acetone), 46 (2025) 133 (argon) and 44 (2023) 40 (ethanol)
  * D. Velliadou, M. J. Assael and M. L. Huber (2022), manuscript of the authors (R134a)
  * M. J. Assael et al. (2026), manuscript of the authors (neon)
  * R. A. Perkins and M. L. Huber (2020), manuscript of the authors (R1336mzz(Z))
  * R. A. Perkins and M. L. Huber, Energy & Fuels 25 (2011) 2383 (methyl oleate, methyl linoleate)
  * R. Akasaka et al. (2023), manuscript of the authors (R1336mzz(E))
  * S. Iwasaki, C. Kondou and Y. Higashi, Trans. JSRAE 37 (2020) 73 (surface tension of six refrigerants)
* `entropy-scaling-viscosity.json`: from tables 1 and 2 and table S1 of the supplement of X. Yang, X. Xiao, M. Thol, M. Richter and
  I. H. Bell, Int. J. Thermophys. 43 (2022) 183, https://doi.org/10.1007/s10765-022-03096-9, published under the licence CC BY 4.0
  (https://creativecommons.org/licenses/by/4.0/).
* `entropy-scaling-conductivity.json`: from tables 3 and 4 and tables S1 and S3 of the supplement of Z. Li, Y. Duan and X. Yang, Ind. Eng.
  Chem. Res. 63 (2024) 18160, https://doi.org/10.1021/acs.iecr.4c02946, published under the same licence.
* `ammonia-water-conductivity.json`: the coefficients in table 9 of F. N. Shamsetdinov et al., Int. J. Refrig. 36 (2013) 1347,
  https://doi.org/10.1016/j.ijrefrig.2013.02.008.

The arrangement of the numbers was changed. In the files for entropy scaling, `highest_entropy` was added for CoolPropSharp, and two fluids are left
out from that for the conductivity, because their entries for the dilute gas are copies of other fluids.

These files contain coefficients that CoolProp 8.1.0 does not have. The MIT licence below does not apply to them, except for the
transport correlations in `CarbonDioxide-2026.json`, which are those of CoolProp. Each file names its source.

* `added-fluids/3-Methylpentane.json`, `22Dimethylbutane.json`, `23Dimethylbutane.json`: K. Gao, J. Wu and E. W. Lemmon, J. Phys. Chem. Ref.
  Data 50 (2021) 033103, https://doi.org/10.1063/1.5093644. Only the numbers were used, from the manuscript of the authors.
* `added-fluids/n-Hexadecane.json`, `n-Docosane.json`: R. Romeo and E. W. Lemmon, Int. J. Thermophys. 43 (2022) 146,
  https://doi.org/10.1007/s10765-022-03059-0. Only the numbers were used, from the manuscript of the authors. Two misprinted coefficients of
  n-hexadecane were corrected with the values in the program pychemqt (https://github.com/jjgomera/pychemqt, licence GPL-3.0). Nothing
  else was taken from that program. The melting temperature of n-docosane is from the NIST Chemistry WebBook.
* `added-fluids/Monoethanolamine.json`, `Diethanolamine.json`: supplement of T. Neumann et al., Int. J. Thermophys. 44 (2023) 178, published
  under the licence CC BY 4.0. The arrangement of the numbers was changed.
* `added-fluids/Methyldiethanolamine.json`: T. Neumann et al., Int. J. Thermophys. 43 (2022) 10,
  https://doi.org/10.1007/s10765-021-02933-7. Only the numbers were used.
* `added-fluids/1-Hexene.json`: B. Betken et al., J. Chem. Thermodyn. 176 (2023) 106881. Only the numbers were used, from the manuscript of
  the authors.
* `added-fluids/NitrogenTrifluoride.json`: B. A. Younglove, NBS Technical Note 1048 (1982), and `added-fluids/CarbonDioxide-2026.json`:
  E. W. Lemmon, A. H. Harvey and R. Hellmann, NIST IR 8608 (2026), https://doi.org/10.6028/NIST.IR.8608. Works of the United States
  government in the public domain.
* `solids/melting-and-sublimation.json`: numerical values from these publications:
  * N. Fray and B. Schmitt, Planet. Space Sci. 57 (2009) 2053, as repeated in arXiv 2009.02277, 2301.02482 and 2008.10716
  * NIST IR 8608 (2026), L. Haar and J. S. Gallagher, NBSIR 77-1409 (1977), and R. D. Goodwin and L. A. Weber, NBS Technical Note 183
    (1963), in the public domain
  * S. Herrig et al., J. Phys. Chem. Ref. Data 47 (2018) 043102, and A. H. Harvey, J. Phys. Chem. Ref. Data 46 (2017) 043102
  * IAPWS R14-08(2011)
  * S. Ninet and F. Datchi, arXiv 0801.0913 (2008)
* `dielectric/nonpolar-fluids.json`: the coefficients in table II of A. H. Harvey and E. W. Lemmon, Int. J. Thermophys. 26 (2005) 31,
  https://doi.org/10.1007/s10765-005-2351-5. The authors work for NIST; only the numbers were used.
* `dielectric/water.json`: the coefficients in tables 1 and 2 of IAPWS R8-97, https://iapws.org/relguide/Dielec.html.

The CAS numbers, InChI and SMILES of the added fluids are from PubChem. The superancillary equations and the missing ancillary equations
were calculated with `tools/FluidFiles`.

The files in `aga8`, `combustion` and `gerg/eos_lng.json` contain numbers that CoolProp 8.1.0 does not have. Only numbers and equations
were used, no text and no program code:

* `aga8/detail.json`, `aga8/gross.json`: constants of the DETAIL and GROSS equations of AGA Report No. 8, Part 1, 3rd edition (2017), from
  the programs of NIST, https://github.com/usnistgov/AGA8 (E. W. Lemmon, V. Heinemann, J. Lu, I. Bell). The notice of NIST at the end of
  this file belongs to them, and to the test data `Mixtures/Aga8/BinaryMixtures.txt` and `NaturalGases.txt` from the same place.
* `aga8/ranges.json`: uncertainties and ranges of composition from E. W. Lemmon, PRCI catalog no. PR-381-12604-R01 (2013), a report of
  NIST; C. Hagenvik and D. Maeland, Global Flow Measurement Workshop (2023), table 2; and C. Mills and N. Glen, North Sea Flow
  Measurement Workshop (2012).
* `gerg/eos_lng.json`: tables 1 and 2 of M. Thol, M. Richter, E. F. May, E. W. Lemmon and R. Span, J. Phys. Chem. Ref. Data 48 (2019)
  033102, https://doi.org/10.1063/1.5093800.
* `combustion/formation_enthalpies.json`: six enthalpies of formation from the NIST Chemistry WebBook, SRD 69, https://webbook.nist.gov, each
  with the measurement that it comes from. NIST reserves copyright for its Standard Reference Data. Single values are cited.

The unit tests, not the library, contain 33 heating values of ISO 6976:1995 (`Combustion/Iso6976.txt`), read in the identical Indian
standard IS 14504:1998. That standard is under copyright of ISO.

The files of CoolProp, and those with coefficients from its source code, are used under the MIT licence below, which must accompany
every copy. It does not apply to the files with coefficients that CoolProp does not have, except for the block `reference_models` of
`nistir-8209.json`. No file of REFPROP was used.

---

MIT License

Copyright (c) 2012-2018 Ian H. Bell and other CoolProp developers

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

---

Notice of NIST for the data of AGA 8

This software was developed by employees of the National Institute of Standards and Technology (NIST), an agency of the Federal
Government and is being made available as a public service. Pursuant to title 17 United States Code Section 105, works of NIST
employees are not subject to copyright protection in the United States. This software may be subject to foreign copyright. Permission
in the United States and in foreign countries, to the extent that NIST may hold copyright, to use, copy, modify, create derivative
works, and distribute this software and its documentation without fee is hereby granted on a non-exclusive basis, provided that this
notice and disclaimer of warranty appears in all copies.

THE SOFTWARE IS PROVIDED 'AS IS' WITHOUT ANY WARRANTY OF ANY KIND, EITHER EXPRESSED, IMPLIED, OR STATUTORY, INCLUDING, BUT NOT LIMITED
TO, ANY WARRANTY THAT THE SOFTWARE WILL CONFORM TO SPECIFICATIONS, ANY IMPLIED WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR
PURPOSE, AND FREEDOM FROM INFRINGEMENT, AND ANY WARRANTY THAT THE DOCUMENTATION WILL CONFORM TO THE SOFTWARE, OR ANY WARRANTY THAT THE
SOFTWARE WILL BE ERROR FREE. IN NO EVENT SHALL NIST BE LIABLE FOR ANY DAMAGES, INCLUDING, BUT NOT LIMITED TO, DIRECT, INDIRECT, SPECIAL
OR CONSEQUENTIAL DAMAGES, ARISING OUT OF, RESULTING FROM, OR IN ANY WAY CONNECTED WITH THIS SOFTWARE, WHETHER OR NOT BASED UPON
WARRANTY, CONTRACT, TORT, OR OTHERWISE, WHETHER OR NOT INJURY WAS SUSTAINED BY PERSONS OR PROPERTY OR OTHERWISE, AND WHETHER OR NOT
LOSS WAS SUSTAINED FROM, OR AROSE OUT OF THE RESULTS OF, OR USE OF, THE SOFTWARE OR SERVICES PROVIDED HEREUNDER.
