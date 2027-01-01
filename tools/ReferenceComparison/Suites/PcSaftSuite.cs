using System.Globalization;
using CoolPropSharp;
using ReferenceComparison.Judging;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// PC-SAFT: all outputs from every input pair, for every substance, every pair of substances with an interaction
/// parameter and every salt in water.
/// </summary>
/// <remarks>
/// The names of these fluids start with "PCSAFT::". In the catalogue a mixture has no composition, as in
/// "PCSAFT::METHANE&amp;PROPANE", because the suite takes another one for each state.
/// </remarks>
internal static class PcSaftSuite
{
    private const string Prefix = "PCSAFT::";
    private const string Liquid = "liquid";
    private const string Gas = "gas";

    private static readonly string[] s_outputs =
        ["Dmolar", "Dmass", "Q", "Phase", "Z", "alphar", "Hmolar_residual", "Smolar_residual", "Gmolar_residual"];

    private static readonly Lazy<string[]> s_names = new(() => [.. Substances(), .. Pairs(), .. Salts()]);

    /// <summary>Everything that can be compared with parameters from the data files.</summary>
    public static string[] Names => s_names.Value;

    /// <summary>Whether a name belongs to PC-SAFT.</summary>
    public static bool Covers(string name) => name.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>
    /// PC-SAFT has no constants of the critical point. The critical temperature is a rough guess that decides where
    /// states are chosen, and the other values are only typical sizes.
    /// </summary>
    public static FluidUnderTest Load(string name)
    {
        PcSaftComponent[] components = ComponentsOf(name);
        bool hasWater = components.Any(IsWater);
        double critical = components.Where(component => component.Charge == 0).Average(GuessCriticalTemperature);
        return new FluidUnderTest
        {
            Name = name,
            IsPseudoPure = false,
            MolarMass = components.Average(component => component.MolarMass),
            GasConstant = PcSaftJudge.GasConstant,
            CriticalTemperature = critical,
            CriticalPressure = 5e6,
            CriticalMolarDensity = 5000,

            // The original accepts water from 273.15 to 443.15 K. The judge also needs neighbouring temperatures.
            MinimumTemperature = hasWater ? 275 : 0.45 * critical,
            MaximumTemperature = hasWater ? 441 : 1.3 * critical,
            MaximumPressure = 3e7,
        };
    }

    public static IEnumerable<Case> Cases(SuiteContext context)
    {
        EvenSpread conditions = context.SpreadFor("PC-SAFT condition");
        EvenSpread mixtures = context.SpreadFor("PC-SAFT mixture");
        for (int i = 0; i < context.Rounds; i++)
        {
            (double fraction, double share) = mixtures.Next();
            (double low, double high) = conditions.Next();
            double temperature = Round(context.Fluid.MinimumTemperature
                + low * (context.Fluid.MaximumTemperature - context.Fluid.MinimumTemperature));
            var place = new Place(context, NameWithFractions(context.Fluid.Name, fraction), temperature, high, share);
            foreach (Case @case in UniformStates(place).Concat(SaturatedStates(place)).Concat(FreeStates(place)))
            {
                yield return @case;
            }
        }
    }

    internal static PcSaftComponent[] ComponentsOf(string name) =>
        [.. name[Prefix.Length..].Split('&').Select(part => PcSaftComponent.Find(part.Split('[')[0]))];

    /// <summary>The mole fractions in a name such as "PCSAFT::METHANE[0.4]&amp;PROPANE[0.6]".</summary>
    internal static double[] FractionsOf(string name) => name.Contains('[')
        ? [.. name.Split('&').Select(part => double.Parse(part.Split('[', ']')[1], CultureInfo.InvariantCulture))]
        : [1];

    internal static bool IsWater(PcSaftComponent component) => component.CasNumber == "7732-18-5";

    /// <summary>The equation itself, without any search for a phase.</summary>
    private static IEnumerable<Case> UniformStates(Place place)
    {
        double closest = ClosestPacking(place);
        (string Phase, double Density)[] states =
            [(Liquid, (0.65 + 0.2 * place.High) * closest), (Gas, 0.05 * place.High * closest)];
        foreach ((string phase, double density) in states)
        {
            var state = new Inputs("T", place.Temperature, "Dmolar", Round(density), phase);
            foreach (string output in s_outputs.Where(output => output is not ("Dmolar" or "Q" or "Phase")).Append("P"))
            {
                yield return place.Case("uniform", output, state);
            }

            // The original has no fugacity coefficient of a pure substance.
            for (int i = 0; i < place.Components.Length && place.Components.Length > 1; i++)
            {
                yield return place.Case("uniform", PcSaftJudge.FugacityCoefficient + i, state);
            }
        }
    }

    /// <summary>Boiling liquid, saturated vapour and something in between.</summary>
    private static IEnumerable<Case> SaturatedStates(Place place)
    {
        foreach (double quality in new[] { 0, 1, Round(place.Share) })
        {
            var state = new Inputs("T", place.Temperature, "Q", quality);
            foreach (string output in s_outputs.Where(output => output != "Q").Append("P"))
            {
                yield return place.Case("T and Q", output, state);
            }

            if (place.Ask("P", state) is { } pressure)
            {
                double rounded = Round(pressure);
                yield return place.Case("p and Q", "T", new Inputs("P", rounded, "Q", quality));
                yield return place.Case("p and Q", "Dmolar", new Inputs("Q", quality, "P", rounded));
            }
        }

        var perMass = new Inputs("T", place.Temperature, "Qmass", Round(place.Share));
        yield return place.Case("mass inputs", "P", perMass);
        yield return place.Case("mass inputs", "Q", perMass);
    }

    /// <summary>States whose phases have to be found.</summary>
    private static IEnumerable<Case> FreeStates(Place place)
    {
        double pressure = Round(Math.Pow(10, 3 + 4.4 * place.High));
        var atPressure = new Inputs("T", place.Temperature, "P", pressure);
        foreach (string output in s_outputs)
        {
            yield return place.Case("T and p", output, atPressure);
        }

        yield return place.Case("phase imposed", "Dmolar", atPressure with { ImposedPhase = Liquid });
        yield return place.Case("phase imposed", "Dmolar", atPressure with { ImposedPhase = Gas });

        double density = Round(0.8 * ClosestPacking(place) * Math.Pow(10, -3 * place.Share));
        var atDensity = new Inputs("Dmolar", density, "T", place.Temperature);
        foreach (string output in new[] { "P", "Q", "Phase", "Hmolar_residual" })
        {
            yield return place.Case("T and density", output, atDensity);
        }

        double massDensity = Round(density * PcSaftJudge.ModelOf(place.Name).MolarMass);
        yield return place.Case("mass inputs", "P", new Inputs("T", place.Temperature, "Dmass", massDensity));
    }

    /// <summary>In mol/m³: a density that is a little below the highest one of a liquid.</summary>
    private static double ClosestPacking(Place place)
    {
        const double HighestShare = 0.62;
        return HighestShare / PackedShare(place.Components, FractionsOf(place.Name), density: 1, place.Temperature);
    }

    /// <summary>
    /// The part of the space that the molecules fill. Their segments shrink with temperature. For water and ions it is only
    /// approximate.
    /// </summary>
    internal static double PackedShare(
        PcSaftComponent[] components, double[] fractions, double density, double temperature)
    {
        const double MoleculesPerCubicAngstrom = 6.02214076e23 / 1e30;
        const double DiameterOfWater = 2.8;
        double VolumeOf(PcSaftComponent component)
        {
            double diameter = (IsWater(component) ? DiameterOfWater : component.SegmentDiameter)
                * (1 - 0.12 * Math.Exp(-3 * component.DispersionEnergy / temperature));
            return component.SegmentNumber * Math.PI / 6 * diameter * diameter * diameter;
        }

        return MoleculesPerCubicAngstrom * density
            * fractions.Zip(components, (x, component) => x * VolumeOf(component)).Sum();
    }

    /// <summary>
    /// A rough fit to the critical temperatures that follow from the equation for methane, propane and toluene. For other
    /// substances it may be wrong by a third, which does not matter here.
    /// </summary>
    private static double GuessCriticalTemperature(PcSaftComponent component) =>
        1.28 * component.DispersionEnergy * Math.Sqrt(component.SegmentNumber);

    /// <summary>Salts are dilute, and their amounts make the solution neutral.</summary>
    private static string NameWithFractions(string name, double part)
    {
        PcSaftComponent[] components = ComponentsOf(name);
        if (components.Length == 1)
        {
            return name;
        }

        double first = Math.Round(0.02 + 0.96 * part, 4);
        double[] fractions = [first, Math.Round(1 - first, 4)];
        if (components.Length == 3)
        {
            double salt = Math.Round(0.002 + 0.023 * part, 4);
            double cations = salt * Math.Abs(components[1].Charge);
            double anions = salt * Math.Abs(components[0].Charge);
            fractions = [cations, anions, Math.Round(1 - cations - anions, 4)];
        }

        return Prefix + string.Join('&', components.Zip(fractions, (component, x) =>
            string.Create(CultureInfo.InvariantCulture, $"{component.Name}[{x:0.####}]")));
    }

    /// <summary>Short numbers are easier to repeat by hand.</summary>
    private static double Round(double value) =>
        double.Parse(value.ToString("G7", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    private static IEnumerable<string> Substances() =>
        PcSaftComponent.All.Where(component => component.Charge == 0).Select(component => Prefix + component.Name);

    private static IEnumerable<string> Pairs()
    {
        PcSaftComponent[] neutral = [.. PcSaftComponent.All.Where(component => component.Charge == 0)];
        return from i in Enumerable.Range(0, neutral.Length)
               from j in Enumerable.Range(i + 1, neutral.Length - i - 1)
               where CanBeMixed(neutral[i], neutral[j])
               select $"{Prefix}{neutral[i].Name}&{neutral[j].Name}";
    }

    private static IEnumerable<string> Salts() =>
        from cation in PcSaftComponent.All.Where(component => component.Charge > 0)
        from anion in PcSaftComponent.All.Where(component => component.Charge < 0)
        let water = PcSaftComponent.All.Single(IsWater)
        where CanBeMixed(cation, anion, water)
        select $"{Prefix}{cation.Name}&{anion.Name}&{water.Name}";

    private static bool CanBeMixed(params PcSaftComponent[] components)
    {
        double[] fractions = [.. components.Select(_ => 1.0 / components.Length)];
        try
        {
            PcSaftModel.Create(components, new Composition(fractions));
            return true;
        }
        catch (UnknownFluidException)
        {
            return false;
        }
    }

    /// <summary>A mixture, a temperature, and two numbers between 0 and 1 that decide about everything else.</summary>
    private sealed record Place(SuiteContext Context, string Name, double Temperature, double High, double Share)
    {
        public PcSaftComponent[] Components { get; } = ComponentsOf(Name);

        public Case Case(string topic, string output, Inputs inputs) => new(topic, new Question(Name, output, inputs));

        public double? Ask(string output, Inputs inputs) =>
            Context.Original.Ask(new Question(Name, output, inputs)).ValueOrNull;
    }
}
