# Which document answers which question

| Question | Document |
|---|---|
| How do I use the library? | [README](../README.md) of the project for the first steps, then [USER-GUIDE.md](USER-GUIDE.md) |
| Are the results for my fluid the same as with CoolProp? | [DIFFERENCES.md](DIFFERENCES.md#in-one-page-are-the-results-for-my-fluid-different), one page |
| Why does this value differ from CoolProp, and which one is right? | [DIFFERENCES.md](DIFFERENCES.md), sections 1 to 3, with a proof for every correction |
| Is this strange value a known weakness? | [DIFFERENCES.md](DIFFERENCES.md#4-errors-of-the-original-that-are-kept), sections 4 and 5 |
| What can CoolPropSharp do that CoolProp cannot? | [DIFFERENCES.md](DIFFERENCES.md#6-additions), section 6, with the accuracy and the limits |
| How is the code organised, and where do I start as a developer? | [ARCHITECTURE.md](ARCHITECTURE.md#where-to-start-as-a-developer) |
| Which class calculates this property? | [ARCHITECTURE.md](ARCHITECTURE.md#where-is-it-calculated) |
| Where do I add a fluid, an output or a model for viscosity? | [ARCHITECTURE.md](ARCHITECTURE.md#layers), "A new output", "Adding a fluid" and "Transport properties" |
| How do I compare the library with CoolProp? | [ARCHITECTURE.md](ARCHITECTURE.md#same-numbers-as-the-original), "Same numbers as the original" |
| How do BICUBIC and TTSE find a state, and how exact are they? | [GRID-SEARCH.md](GRID-SEARCH.md) |
| How does the original calculate this, step by step? | The folder [behaviour](behaviour), see below |
| Where do the coefficients come from, and under which licence? | [data/NOTICE.md](../data/NOTICE.md) |

The documents in `behaviour` describe the original, not CoolPropSharp. A reference such as 03-17.2 in the code, the tests or
DIFFERENCES.md means section 17.2 of document 03.

| Number | Subject |
|---|---|
| [01](behaviour/01-fluid-data.md) | Data files of the fluids |
| [02](behaviour/02-helmholtz-terms.md) | Terms of the Helmholtz energy, and properties derived from it |
| [03](behaviour/03-pure-flash.md) | Searches for the state of a pure fluid, saturation |
| [04](behaviour/04-transport.md) | Viscosity, thermal conductivity, surface tension |
| [05](behaviour/05-high-level-api.md) | `PropsSI`: names, fluid strings, configuration |
| [06](behaviour/06-humid-air.md) | Humid air |
| [07](behaviour/07-incompressible-if97.md) | Incompressible liquids, and water with IAPWS-IF97 |
| [08](behaviour/08-mixtures-gerg.md) | Mixtures and GERG |
| [09](behaviour/09-cubics-pcsaft-tables.md) | Cubic equations, PC-SAFT and tables |
| [10](behaviour/10-mixture-density-and-flash.md) | Density and phases of mixtures |
