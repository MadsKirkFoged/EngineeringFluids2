using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// The two special models of water: the industrial formulation IAPWS-IF97 and the liquid water of Bollengier, Brown and
/// Shaw. They are compared together with ordinary water.
/// </summary>
internal static class WaterFormulationsSuite
{
    public const string Industrial = "IF97::Water";
    private const string HighPressure = "BOLLENGIER::Water";

    /// <summary>Both models are fast, and their regions are large.</summary>
    private const int StatesPerRound = 40;

    private const double LowestPressure = 611.657;
    private const double HighestPressure = 100e6;

    /// <summary>The industrial formulation accepts pressures from here on.</summary>
    private const double LowestAcceptedPressure = 611.213;
    private const double LowestPressureOfRegion3 = 16.5291643e6;
    private const double CriticalPressure = 22.064e6;

    private static readonly string[] s_allOutputs =
    [
        "T", "P", "Q", "Phase", "Dmass", "Dmolar", "Hmass", "Hmolar", "Smass", "Smolar", "Umass", "Umolar", "Cpmass",
        "Cpmolar", "Cvmass", "Cvmolar", "speed_of_sound", "viscosity", "conductivity", "Prandtl", "surface_tension",
    ];

    /// <summary>These outputs and spellings are refused, or answered without a state.</summary>
    private static readonly string[] s_unusualOutputs =
    [
        "Gmass", "Helmholtzmass", "Z", "isothermal_compressibility", "isobaric_expansion_coefficient", "PIP",
        "fundamental_derivative_of_gas_dynamics", "d(Hmass)/d(T)|P", "Tau", "Delta", "alphar", "Cp0mass", "Qmass",
        "Nonsense",
        "molar_mass", "gas_constant", "acentric", "T_critical", "p_critical", "rhomass_critical", "rhomolar_critical",
        "T_triple", "p_triple", "T_min", "T_max", "P_min", "P_max", "T_reducing", "GWP100",
    ];

    public static IEnumerable<Case> Cases(SuiteContext context) =>
    [
        .. RoundTrips("IF97 single phase", SinglePhases(context)),
        .. RoundTrips("IF97 beside saturation", BesideSaturation(context)),
        .. RoundTrips("IF97 end of the range", EndsOfRange()),
        .. RoundTrips("IF97 beside a border", BesideBorders()),
        .. EnergiesAtSpecialPressures(),
        .. HotGas(context),
        .. Mixtures(context),
        .. HighPressures(context),
        .. NamesAndConstants(),
        .. BeyondTheRange(context),
    ];

    /// <summary>Asks with temperature and pressure, and with the pairs of energies that belong to this state.</summary>
    private static IEnumerable<Case> RoundTrips(string topic, IEnumerable<Inputs> states) =>
        from state in states
        from given in PairsFor(state)
        from output in s_allOutputs
        where !given.Has(output)
        select new Case(topic, new Question(Industrial, output, given));

    private static IEnumerable<Inputs> PairsFor(Inputs state)
    {
        yield return state;
        double? h = OriginalValue("Hmass", state);
        double? s = OriginalValue("Smass", state);
        double? p = OriginalValue("P", state);
        if (h is null || s is null || p is null)
        {
            yield break;
        }

        yield return new Inputs("Hmass", h.Value, "P", p.Value);
        yield return new Inputs("P", p.Value, "Smass", s.Value);
        yield return new Inputs("Hmass", h.Value, "Smass", s.Value);
    }

    private static IEnumerable<Inputs> SinglePhases(SuiteContext context)
    {
        EvenSpread spread = context.SpreadFor("industrial");
        for (int i = 0; i < 4 * StatesPerRound * context.Rounds; i++)
        {
            (double u, double v) = spread.Next();
            yield return (i % 4) switch
            {
                0 => At(273.15 + 800 * u, LowestPressure * Math.Pow(HighestPressure / LowestPressure, v)),
                1 => At(273.15 + 350 * u, HighestPressure * v + LowestPressure),
                2 => At(623.15 + 240 * u, 16.6e6 * Math.Pow(HighestPressure / 16.6e6, v)),

                // Around the critical point, but not so close that the original has only three digits left.
                _ => At(637 + 20 * u, 20e6 + 5e6 * v),
            };
        }
    }

    /// <summary>From one tenth to one millionth of the vapour pressure away from it.</summary>
    private static IEnumerable<Inputs> BesideSaturation(SuiteContext context)
    {
        EvenSpread spread = context.SpreadFor("beside saturation");
        for (int i = 0; i < StatesPerRound * context.Rounds; i++)
        {
            (double u, double v) = spread.Next();
            double temperature = 273.2 + (646 - 273.2) * u;
            double distance = Math.Pow(10, -1 - 5 * v) * (i % 2 == 0 ? 1 : -1);
            if (OriginalValue("P", new Inputs("T", temperature, "Q", 0)) is { } saturation
                && saturation * (1 + distance) > LowestPressure)
            {
                yield return At(temperature, saturation * (1 + distance));
            }
        }
    }

    private static IEnumerable<Inputs> EndsOfRange() =>
        from condition in new[]
        {
            (273.15, 1e4), (273.15, 1e6), (273.15, 1e8), (273.16, 1e4), (273.17, 1e4), (400, 1e8), (700, 1e8),
            (1073.15, 1e3), (1073.15, 2e7), (1073.15, 6e7), (1073.15, 1e8), (1073.1, 2e7), (400, LowestPressure),
            (1000, LowestPressure),
        }
        select At(condition.Item1, condition.Item2);

    /// <summary>
    /// States on both sides of each border between two regions, at the pressures where a region ends: the lowest one, the
    /// lowest one of region 3, the critical one and the highest one. Random states never lie exactly there.
    /// </summary>
    private static IEnumerable<Inputs> BesideBorders()
    {
        // The border between regions 2 and 3 is at 623.15 K, 661.9558 K and 863.15 K for the last three pressures.
        (double Pressure, double[] Borders)[] all =
        [
            (LowestAcceptedPressure, [273.16]),
            (LowestPressureOfRegion3, [623.15]),
            (CriticalPressure, [623.15, 647.096, 661.9558]),
            (HighestPressure, [623.15, 863.15]),
        ];
        return from entry in all
               from border in entry.Borders
               from distance in new[] { -5, -0.1, -1e-3, -1e-6, 1e-6, 1e-3, 0.1, 5 }
               where border + distance >= 273.15
               select At(border + distance, entry.Pressure);
    }

    /// <summary>Round numbers on both sides of each border, and in the mixture between liquid and vapour.</summary>
    private static IEnumerable<Case> EnergiesAtSpecialPressures()
    {
        (double Pressure, double[] Enthalpies, double[] Entropies)[] all =
        [
            (LowestAcceptedPressure,
                [-41, 0, 100, 1e6, 2.5e6, 2.501e6, 2.6e6, 4.1e6], [-0.1, 0.1, 10, 5000, 9100, 9155, 9200, 1.18e4]),
            (LowestPressureOfRegion3,
                [2e4, 1.6e6, 1.67e6, 1.68e6, 2e6, 2.56e6, 2.57e6, 3e6], [100, 3700, 3780, 3800, 4500, 5200, 5220, 6000]),
            (CriticalPressure,
                [3e4, 1.6e6, 1.7e6, 2e6, 2.08e6, 2.087e6, 2.0875e6, 2.088e6, 2.1e6, 2.5e6, 2.7e6, 3e6],
                [100, 3600, 3800, 4300, 4400, 4411, 4412, 4413, 4420, 5000, 5300, 6000]),
            (HighestPressure,
                [1e5, 1.5e6, 1.6e6, 2.6e6, 2.8e6, 3.5e6], [1, 3300, 3500, 4900, 5200, 6000]),
        ];
        return from entry in all
               from given in entry.Enthalpies.Select(h => new Inputs("Hmass", h, "P", entry.Pressure))
                   .Concat(entry.Entropies.Select(s => new Inputs("P", entry.Pressure, "Smass", s)))
               from output in s_allOutputs
               where !given.Has(output)
               select new Case("IF97 energies at a special pressure", new Question(Industrial, output, given));
    }

    /// <summary>Region 5 exists only for temperature and pressure.</summary>
    private static IEnumerable<Case> HotGas(SuiteContext context)
    {
        EvenSpread spread = context.SpreadFor("hot gas");
        for (int i = 0; i < StatesPerRound * context.Rounds; i++)
        {
            (double u, double v) = spread.Next();
            Inputs inputs = At(1073.16 + (2273.15 - 1073.16) * u, LowestPressure * Math.Pow(50e6 / LowestPressure, v));
            foreach (string output in s_allOutputs)
            {
                yield return new Case("IF97 hot gas", new Question(Industrial, output, inputs));
            }
        }
    }

    private static IEnumerable<Case> Mixtures(SuiteContext context)
    {
        EvenSpread spread = context.SpreadFor("mixtures");
        IEnumerable<Inputs> States()
        {
            yield return new Inputs("T", 273.15, "Q", 0);
            yield return new Inputs("T", 647.096, "Q", 0);
            yield return new Inputs("T", 647.096, "Q", 0.5);
            for (int i = 0; i < 2 * StatesPerRound * context.Rounds; i++)
            {
                (double u, double v) = spread.Next();

                // Closer than 0.1 K to the critical point the original has only three digits left.
                double temperature = i % 4 == 0 ? 623.15 + 23.8 * u : 273.16 + 350 * u;
                double quality = (i % 8) switch { 6 => 0, 7 => 1, _ => v };
                yield return new Inputs("T", temperature, "Q", quality);
                if (OriginalValue("P", new Inputs("T", temperature, "Q", quality)) is { } pressure)
                {
                    yield return new Inputs("P", pressure, "Q", quality);
                }
            }
        }

        return RoundTrips("IF97 mixture", States());
    }

    private static IEnumerable<Case> HighPressures(SuiteContext context)
    {
        EvenSpread spread = context.SpreadFor("high pressure");
        IEnumerable<Inputs> States()
        {
            double[] pressures = [-1, 0, 101325, 1.4999e9, 1.5e9, 2.3e9, 2.3005999999999995e9, 2.301e9];
            foreach (double temperature in new[] { 239.9, 240, 255, 256, 273.16, 500, 500.1 })
            {
                foreach (double pressure in pressures)
                {
                    yield return At(temperature, pressure);
                }
            }

            for (int i = 0; i < 2 * StatesPerRound * context.Rounds; i++)
            {
                (double u, double v) = spread.Next();
                yield return At(240 + 260 * u, 2.3e9 * v * v);
            }
        }

        return from state in States()
               from output in s_allOutputs
               select new Case("Bollengier", new Question(HighPressure, output, state));
    }

    private static IEnumerable<Case> NamesAndConstants()
    {
        Inputs ordinary = At(300, 1e6);
        foreach (string model in new[] { Industrial, HighPressure })
        {
            foreach (string output in s_unusualOutputs)
            {
                yield return new Case("names", new Question(model, output, ordinary));
            }
        }

        string[] names = ["IF97::H2O", "IF97::water", "IF97::Ammonia", "BOLLENGIER::H2O", "BOLLENGIER::R134a"];
        foreach (string name in names)
        {
            yield return new Case("names", new Question(name, "Dmass", ordinary));
        }

        foreach (Inputs inputs in new Inputs[]
        {
            new("T", 300, "Dmass", 1000), new("T", 300, "Hmass", 1e5), new("P", 1e6, "Umass", 1e5),
            new("Hmass", 1e5, "Q", 0.5), new("Hmolar", 9000, "P", 1e6), new("P", 1e6, "Smolar", 80),
            new("Hmolar", 50000, "Smolar", 120),
        })
        {
            yield return new Case("choice of inputs", new Question(Industrial, "T", inputs));
            yield return new Case("choice of inputs", new Question(Industrial, "Dmass", inputs));
            yield return new Case("choice of inputs", new Question(HighPressure, "Dmolar", inputs));
        }
    }

    private static IEnumerable<Case> BeyondTheRange(SuiteContext context)
    {
        EvenSpread spread = context.SpreadFor("beyond the range");
        IEnumerable<Inputs> States()
        {
            for (int i = 0; i < 5 * context.Rounds; i++)
            {
                (double u, double v) = spread.Next();
                yield return At(270 * u, 1e5);
                yield return At(2274 + 100 * u, 1e5);
                yield return At(1074 + 1000 * u, 51e6 + 1e7 * v);
                yield return At(300 + 500 * u, 101e6 + 1e8 * v);
                yield return At(300 + 500 * u, 600 * v);
                yield return new Inputs("T", 648 + 100 * u, "Q", v);
                yield return new Inputs("P", 22.1e6 + 1e7 * u, "Q", v);
                yield return new Inputs("T", 400, "Q", 1.01 + v);
                yield return new Inputs("Hmass", 4.3e6 + 1e6 * u, "P", 1e8 * v + 1000);
                yield return new Inputs("Hmass", -1e6 * u - 1000, "P", 1e6 * v + 1000);
                yield return new Inputs("P", 1e6 * v + 1000, "Smass", 1.2e4 + 1e4 * u);

                // Cooler than ice, hotter than 1073 K, denser than at 100 MPa and thinner than at 611 Pa.
                yield return new Inputs("Hmass", 2e5 * u, "Smass", 1000 + 7000 * v);
                yield return new Inputs("Hmass", 4.3e6 + 1e6 * u, "Smass", 1000 + 7000 * v);
                yield return new Inputs("Hmass", 2.6e6 + 1.5e6 * u, "Smass", 3000 + 500 * v);
                yield return new Inputs("Hmass", 2.6e6 + 2e5 * u, "Smass", 1.1e4 + 1000 * v);
            }
        }

        return from state in States()
               from output in new[] { "T", "Dmass", "Phase" }
               where !state.Has(output)
               select new Case("IF97 beyond the range", new Question(Industrial, output, state));
    }

    private static Inputs At(double temperature, double pressure) => new("T", temperature, "P", pressure);

    private static double? OriginalValue(string output, Inputs inputs) =>
        new OriginalLibrary().Ask(new Question(Industrial, output, inputs)).ValueOrNull;
}
