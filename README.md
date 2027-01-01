# CoolPropSharp

CoolPropSharp is a C# library for the properties of fluids: density, enthalpy, entropy, boiling points, viscosity and many more. It knows
148 pure fluids and blends such as air, mixtures of them, humid air, brines and water after IAPWS-IF97.

It is written completely in C#. It uses the same equations and data as [CoolProp](https://github.com/CoolProp/CoolProp) 8.1.0 and gives
the same numbers, except where CoolProp is proven wrong. It is an independent program and does not belong to the CoolProp project. The
official DLL of CoolProp is not needed. Only a test tool uses it, to compare the results.

It also has things that CoolProp 8.1.0 does not have, for example:

* an equation of state for ammonia with water, eleven more fluids, 36 more refrigerant blends, and parameters for more pairs of fluids
* methods for viscosity and thermal conductivity of mixtures
* more pairs of inputs for mixtures, for example pressure with density, or a vapour quality with enthalpy
* phase diagrams, sublimation lines, choked flow, exergy, and the equations of AGA 8 with heating values for natural gas

## A first example

<!-- example: ReadmeExample -->
```csharp
using CoolPropSharp;

FluidModel propane = Fluid.Load("Propane");

// Saturated vapour at 0 °C. All units are SI: K, Pa, J, kg, mol.
FluidState vapour = propane.StateAt(Property.Temperature, 273.15, Property.MolarQuality, 1);
Console.WriteLine(vapour.Pressure); // 474457.54 Pa
Console.WriteLine(vapour.MassDensity); // 10.35 kg/m3
Console.WriteLine(vapour.MassEnthalpy); // 574866 J/kg

// The same pressure with the function that you may know from CoolProp.
Console.WriteLine(CoolProp.PropsSI("P", "T", 273.15, "Q", 1, "Propane")); // 474457.54 Pa
```

The [user guide](docs/USER-GUIDE.md) goes on from here. It also has a table that translates calls of CoolProp.

## Use it in your project

You need the .NET SDK, version 10 or newer. The library is not published as a package, so refer to its project. `dotnet new console` creates an
empty program. Put this into its `.csproj` file, with your own path:

```xml
<ItemGroup>
  <ProjectReference Include="..\CoolPropSharp\src\CoolPropSharp\CoolPropSharp.csproj" />
</ItemGroup>
```

The target framework of your program must be `net10.0` or newer. The library needs no other packages. The data of the fluids are inside its DLL.

## Build and test

```
dotnet build CoolPropSharp.slnx -c Release
dotnet test tests/CoolPropSharp.Tests -c Release
```

The build also checks the style of the code, and a warning stops it. `.editorconfig` lists the rules. The tests take some
minutes. The library can also be compared with CoolProp. Only this needs Windows and the file
`reference/native/CoolProp.dll`:

```
dotnet run --project tools/ReferenceComparison -c Release -- --suite states --time-limit 60
```

This run ends after about a minute. The line "RESULT" near the end says whether there is an unexplained difference.

## Documents

| Document | Content |
|---|---|
| [docs/USER-GUIDE.md](docs/USER-GUIDE.md) | How to use the library, by task, with examples |
| [docs/DIFFERENCES.md](docs/DIFFERENCES.md) | Where the results are not those of CoolProp, why, and what was added |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | How the code is built. For people who want to change it |
| [docs/GRID-SEARCH.md](docs/GRID-SEARCH.md) | How the search in the older tables works |
| [docs/behaviour](docs/behaviour) | How CoolProp 8.1.0 behaves, in ten parts. The library was written from these descriptions |
| [data/NOTICE.md](data/NOTICE.md) | Where the data come from, and their licences |

## How accurate and how fast it is

`tools/ReferenceComparison` asks both programs the same questions with random states, many of them in difficult places. A run on
31 December 2026:

| | Comparisons | Not explained |
|---|---|---|
| Without tables | 3,174,343 | 9. Six are for boiling bromobenzene with PC-SAFT, where CoolProp is wrong, and three for one extremely thin gas |
| Interpolation tables | 42,082 | 2, both for one state of 1-butene in a coarse table |

In all other cases the results are the same within the accuracy of CoolProp, or both programs refuse the state, or the difference is a known
error of CoolProp or an addition. [docs/DIFFERENCES.md](docs/DIFFERENCES.md) has the proof for each known error. The run was stopped by a time
limit, so it is a part of all possible comparisons.

This compares two programs. It does not show how well an equation describes the real fluid. The user guide has a
[section about that](docs/USER-GUIDE.md#how-accurate-the-results-are).

One state of a pure fluid takes about 1 to 13 µs from temperature or pressure and another property. A state of a blend of two refrigerants
takes 0.05 to 0.3 ms. These times were measured on a laptop with an i5-1250P. The user guide has
[more times](docs/USER-GUIDE.md#speed-threads-and-tables).

## Limits

* States above the highest temperature, pressure or density of an equation are calculated without a warning, as in CoolProp.
* A mixture needs parameters for each pair of its fluids. For unknown pairs you must ask for an estimate.
* Viscosity and conductivity of mixtures are less certain than those of pure fluids. By default you get the rough estimate of CoolProp.
* The library cannot call REFPROP. The VTPR equation needs data files that are not included.
* The class `CoolProp` has the functions of CoolProp for Python and Excel, but the low-level interface looks different.

## Licences

**The code of this library has no licence yet.** Its owner has not decided about it. Until then, nobody has the right to copy or distribute it
without asking.

**The data** come from CoolProp and from many publications. [data/NOTICE.md](data/NOTICE.md) names them all. The files of CoolProp have the
MIT licence, and its text must go with every copy. The data of AGA 8 need the notice of NIST in the same way.

Read these points before commercial use:

* The parameters for R1123 with R32, R1234yf and propane are numbers from an article with the licence CC BY-NC-ND, which does not allow
  commercial use of the article.
* The newer parameters for hydrogen with argon and neon are numbers from an article with the licence CC BY-NC, which does not allow it either.
* Two misprinted coefficients of n-hexadecane were corrected with the values in pychemqt, a program with the licence GPL-3.0. Nothing else was
  taken from it.

Only the numbers were used, not the text of the articles. Whether that is enough for your purpose is a legal question that this document
cannot answer.
