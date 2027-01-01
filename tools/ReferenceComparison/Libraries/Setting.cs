using CoolPropSharp;

namespace ReferenceComparison.Libraries;

/// <summary>A setting that both libraries have. It is switched in both at the same time.</summary>
/// <param name="Name">The name in the original.</param>
/// <param name="Usual">Its value when nothing was changed.</param>
/// <param name="ApplyToOurs">Returns our configuration with the setting switched to a value.</param>
internal sealed record Setting(string Name, bool Usual, Func<Configuration, bool, Configuration> ApplyToOurs)
{
    /// <summary>In the original this one is a prohibition, so its values are the opposite of ours.</summary>
    public static readonly Setting NoLimitChecks = new(
        "DONT_CHECK_PROPERTY_LIMITS", false, (ours, value) => ours with { CheckPropertyLimits = !value });

    public static readonly Setting Superancillaries = new(
        "ENABLE_SUPERANCILLARIES", true, (ours, value) => ours with { UseSuperancillaries = value });

    public static readonly Setting CriticalSplines = new(
        "CRITICAL_SPLINES_ENABLED", true, (ours, value) => ours with { UseCriticalSplines = value });

    public static readonly Setting NearlyCriticalIsCritical = new(
        "CRITICAL_WITHIN_1UK", true, (ours, value) => ours with { TreatNearlyCriticalAsCritical = value });

    /// <summary>Which of two fits of an incompressible liquid is used.</summary>
    public static readonly Setting ChebyshevFits = new(
        "INCOMP_PREFER_CHEBYSHEV_CALORIC", true, (ours, value) => ours with { PreferChebyshevFits = value });

    /// <summary>
    /// Switches some settings to the value that they usually do not have, until the result is disposed of.
    /// </summary>
    public static IDisposable Switch(params Setting[] settings)
    {
        foreach (Setting setting in settings)
        {
            setting.Apply(!setting.Usual);
        }

        return new Restoration(settings);
    }

    private void Apply(bool value)
    {
        OriginalCoolProp.SetSetting(Name, value);
        CoolProp.Configuration = ApplyToOurs(CoolProp.Configuration, value);
    }

    private sealed class Restoration(Setting[] settings) : IDisposable
    {
        public void Dispose()
        {
            foreach (Setting setting in settings)
            {
                setting.Apply(setting.Usual);
            }
        }
    }
}
