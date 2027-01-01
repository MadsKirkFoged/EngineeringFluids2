using CoolPropSharp;
using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// States that depend on a setting, with the setting switched to its unusual value in both libraries, and states with
/// another reference state for enthalpy and entropy.
/// </summary>
/// <remarks>
/// A question is judged before the next one is taken from the list. So a setting holds for all questions that are
/// asked, including those that the judge adds, until the list goes on. The lists must therefore not be stored.
/// </remarks>
internal static class SettingsSuite
{
    private static readonly string[] s_outputs = ["T", "P", "Dmolar", "Hmolar", "Smolar", "Phase"];

    public static IEnumerable<Case> Cases(SuiteContext context) =>
        WithSwitched(context, "limits not checked", BeyondTheRange, Setting.NoLimitChecks)
            .Concat(WithSwitched(context, "no superancillaries", NearSaturation, Setting.Superancillaries))
            .Concat(WithSwitched(
                context, "no superancillaries and splines", NearSaturation,
                Setting.Superancillaries, Setting.CriticalSplines))
            .Concat(WithSwitched(
                context, "nearly critical is not critical", NearlyCritical,
                Setting.Superancillaries, Setting.NearlyCriticalIsCritical))
            .Concat(new[] { "NBP", "ASHRAE", "IIR" }.SelectMany(name => WithReferenceState(context, name)));

    private static IEnumerable<Case> WithSwitched(
        SuiteContext context,
        string topic,
        Func<SuiteContext, IEnumerable<Inputs>> conditions,
        params Setting[] settings)
    {
        Inputs[] inputs = [.. conditions(context)];
        using IDisposable restoration = Setting.Switch(settings);
        foreach (Inputs given in inputs)
        {
            foreach (string output in s_outputs.Where(output => !given.Has(output)))
            {
                yield return context.Case(topic, output, given);
            }
        }
    }

    /// <summary>Colder, hotter and denser than the equation allows.</summary>
    private static IEnumerable<Inputs> BeyondTheRange(SuiteContext context)
    {
        FluidUnderTest fluid = context.Fluid;
        EvenSpread spread = context.SpreadFor("limits");
        for (int i = 0; i < context.Rounds; i++)
        {
            (double u, double v) = spread.Next();
            double cold = (0.90 + 0.099 * u) * fluid.MinimumTemperature;
            double hot = (1 + u) * fluid.MaximumTemperature;
            double lowPressure = fluid.CriticalPressure * Math.Pow(10, -6 * v);
            yield return new Inputs("T", cold, "Q", i % 2);
            yield return new Inputs("T", cold, "Dmolar", 1e-6 * v * fluid.CriticalMolarDensity);
            yield return new Inputs("T", cold, "P", (0.1 + v) * fluid.CriticalPressure);
            yield return new Inputs("T", hot, "P", lowPressure);
            yield return new Inputs("T", hot, "P", (1 + v) * fluid.MaximumPressure);
        }
    }

    /// <summary>Saturated states up to one millionth below the critical temperature, and states beside them.</summary>
    private static IEnumerable<Inputs> NearSaturation(SuiteContext context)
    {
        FluidUnderTest fluid = context.Fluid;
        EvenSpread spread = context.SpreadFor("saturation");
        for (int i = 0; i < context.Rounds; i++)
        {
            (double u, double v) = spread.Next();
            double lowest = Math.Max(fluid.MinimumTemperature, 0.6 * fluid.CriticalTemperature);
            double ordinary = lowest + u * (0.99 * fluid.CriticalTemperature - lowest);
            double nearCritical = fluid.CriticalTemperature * (1 - Math.Pow(10, -2 - 4 * v));
            foreach (double temperature in new[] { ordinary, nearCritical })
            {
                yield return new Inputs("T", temperature, "Q", i % 2);
                if (context.Ask("P", new Inputs("T", temperature, "Q", 0)) is { } pressure)
                {
                    yield return new Inputs("P", pressure, "Q", (i + 1) % 2);
                    yield return new Inputs("T", temperature, "P", 0.99 * pressure);
                    yield return new Inputs("T", temperature, "P", 1.01 * pressure);
                }
            }
        }
    }

    /// <summary>Less than one microkelvin below the critical temperature.</summary>
    private static IEnumerable<Inputs> NearlyCritical(SuiteContext context) =>
        from distance in new[] { 2e-7, 8e-7 }
        from quality in new[] { 0, 1 }
        select new Inputs("T", context.Fluid.CriticalTemperature - distance, "Q", quality);

    private static IEnumerable<Case> WithReferenceState(SuiteContext context, string reference)
    {
        FluidUnderTest fluid = context.Fluid;

        // Some fluids are frozen or above their critical temperature at the reference state.
        bool isPossible = OriginalCoolProp.TrySetReferenceState(fluid.Name, reference);
        bool isPossibleForUs = TrySetOurReferenceState(fluid.Name, reference);
        try
        {
            if (isPossible != isPossibleForUs)
            {
                context.Skipped.Add(
                    $"the reference state {reference} of {fluid.Name}, which only "
                    + (isPossible ? "the original has" : "we have"));
                yield break;
            }

            Inputs[] conditions =
            [
                new("T", 1.2 * fluid.CriticalTemperature, "P", 0.5 * fluid.CriticalPressure),
                new("P", 0.5 * fluid.CriticalPressure, "Q", 0),
            ];
            foreach (Inputs inputs in conditions)
            {
                foreach (string output in new[] { "Hmolar", "Smolar", "Umolar", "Gmolar" })
                {
                    yield return context.Case($"reference state {reference}", output, inputs);
                }
            }
        }
        finally
        {
            OriginalCoolProp.TrySetReferenceState(fluid.Name, "DEF");
            CoolProp.SetReferenceState(fluid.Name, "DEF");
        }
    }

    private static bool TrySetOurReferenceState(string fluid, string reference)
    {
        try
        {
            CoolProp.SetReferenceState(fluid, reference);
            return true;
        }
        catch (FluidPropertyException)
        {
            return false;
        }
    }
}
