using System.Globalization;

namespace CoolPropSharp.Api;

/// <summary>Reads fluid strings of the form <c>[backend::]name[fraction]&amp;name[fraction]...[?options]</c>.</summary>
/// <remarks>
/// Examples: "Water", "IF97::Water", "Methane[0.9]&amp;Ethane[0.1]", "INCOMP::MEG-20%", "R410A.mix",
/// "BICUBIC&amp;HEOS::Water".
/// </remarks>
internal static class FluidStringParser
{
    private const string BackendSeparator = "::";
    private const char ComponentSeparator = '&';
    private const char OptionsMarker = '?';
    private const char OptionsFileMarker = '@';

    /// <param name="text">The fluid string.</param>
    /// <param name="decimalSeparator">The decimal separator of fractions in brackets.</param>
    /// <exception cref="UnknownFluidException">The text breaks a rule, or the backend is unknown.</exception>
    /// <exception cref="UnsupportedModelException">The backend exists in CoolProp only.</exception>
    public static FluidSpecification Parse(string text, char decimalSeparator = '.')
    {
        (string backendPart, string fluidPart) = SplitBackendFromFluid(text);
        (string backendNames, string backendOptions) = SplitOptions(backendPart);
        (string components, string fluidOptions) = SplitOptions(fluidPart);
        if (backendOptions.Length > 0 && fluidOptions.Length > 0)
        {
            throw new UnknownFluidException($"The fluid string '{text}' has options in two places; use only one.");
        }

        (Backend backend, Backend? tableSource) = ParseBackends(backendNames);
        (string[] names, double[]? fractions) = ParseComponents(components, decimalSeparator);

        var specification = new FluidSpecification(
            backend, tableSource, names, fractions, ReadOptions(backendOptions + fluidOptions));
        ThrowIfInconsistent(specification, text);
        return specification;
    }

    private static (string Backend, string Fluid) SplitBackendFromFluid(string text)
    {
        // "REFPROP-Water" and "REFPROP-MIX:..." are old spellings of "REFPROP::Water".
        if (text.StartsWith("REFPROP-", StringComparison.Ordinal))
        {
            return ("REFPROP", text);
        }

        return text.Split(BackendSeparator, count: 2) is [var backend, var fluid] ? (backend, fluid) : ("", text);
    }

    private static (string Text, string Options) SplitOptions(string text) =>
        text.Split(OptionsMarker, count: 2) is [var before, var options] ? (before, options.Trim()) : (text, "");

    private static (Backend Backend, Backend? TableSource) ParseBackends(string names)
    {
        if (names.Length == 0)
        {
            return (Backend.Helmholtz, null);
        }

        if (names.Split(ComponentSeparator, count: 2) is [var tabular, var source])
        {
            return (Backends.Parse(tabular), Backends.Parse(source));
        }

        Backend backend = Backends.Parse(names);
        return (backend, backend.DefaultTableSource());
    }

    private static (string[] Names, double[]? Fractions) ParseComponents(string text, char decimalSeparator)
    {
        if (text.Contains('[') && text.Contains(']'))
        {
            return ParseBracketFractions(text, decimalSeparator);
        }

        if (text.Contains('-') && text.Contains('%'))
        {
            return ParsePercentConcentration(text);
        }

        return (text.Split(ComponentSeparator), null);
    }

    /// <summary>Reads "Methane[0.9]&amp;Ethane[0.1]".</summary>
    private static (string[] Names, double[] Fractions) ParseBracketFractions(string text, char decimalSeparator)
    {
        string[] components = text.Split(ComponentSeparator);
        if (components.Length == 1)
        {
            (string name, double? fraction) = ParseComponent(text, decimalSeparator);
            return ([name], [fraction ?? double.NaN]);
        }

        var present = components
            .Select(component => ParseComponent(component, decimalSeparator))
            .Where(component => component.Fraction > Composition.NegligibleFraction)
            .ToArray();
        if (present.Length == 0)
        {
            throw new UnknownFluidException($"All fractions in '{text}' are zero.");
        }

        return (
            [.. present.Select(component => component.Name)],
            [.. present.Select(component => component.Fraction!.Value)]);
    }

    /// <summary>
    /// Reads "Methane[0.9]". The fraction is null when the brackets are empty. As in the original, such a component is
    /// left out of a mixture, so that "Methane[]&amp;Ethane[1]" is ethane.
    /// </summary>
    private static (string Name, double? Fraction) ParseComponent(string text, char decimalSeparator)
    {
        if (!text.EndsWith(']') || text[..^1].Split('[') is not [var name, var fractionText])
        {
            throw new UnknownFluidException(
                $"Cannot read the component '{text}'. When one component has a fraction, all need one, "
                + $"as in 'Methane[0.9]&Ethane[0.1]'.");
        }

        if (fractionText.Length == 0)
        {
            return (name, null);
        }

        return TryParseFraction(fractionText, decimalSeparator, out double fraction)
            ? (name, fraction)
            : throw new UnknownFluidException(
                $"The fraction '{fractionText}' of '{name}' is not a number between 0 and 1.");
    }

    private static bool TryParseFraction(string text, char decimalSeparator, out double fraction)
    {
        const NumberStyles Style = NumberStyles.AllowLeadingWhite | NumberStyles.AllowLeadingSign
                                 | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;
        var format = new NumberFormatInfo { NumberDecimalSeparator = decimalSeparator.ToString() };
        return double.TryParse(text, Style, format, out fraction) && fraction is >= 0 and <= 1;
    }

    /// <summary>Reads "MEG-20%", the usual way to write an incompressible solution.</summary>
    private static (string[] Names, double[] Fractions) ParsePercentConcentration(string text)
    {
        const NumberStyles Style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint
                                 | NumberStyles.AllowExponent;

        if (text.Split('-') is not [var name, var concentration]
            || !concentration.EndsWith('%')
            || !double.TryParse(concentration[..^1], Style, CultureInfo.InvariantCulture, out double percent))
        {
            throw new UnknownFluidException($"Cannot read the solution '{text}'. It should look like 'MEG-20%'.");
        }

        return ([name], [percent * 0.01]);
    }

    /// <summary>Returns the options as JSON text. "@path" stands for the content of a file.</summary>
    private static string? ReadOptions(string options)
    {
        if (options is "" or "{}")
        {
            return null;
        }

        if (options[0] != OptionsFileMarker)
        {
            return options;
        }

        string path = options[1..];
        if (!File.Exists(path))
        {
            throw new InvalidTableOptionsException($"The file '{path}' with options for the fluid does not exist.");
        }

        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new InvalidTableOptionsException(
                $"The file '{path}' with options for the fluid cannot be read. {problem.Message}", problem);
        }
    }

    private static void ThrowIfInconsistent(FluidSpecification fluid, string text)
    {
        if (fluid.FluidNames.Contains(""))
        {
            throw new UnknownFluidException($"The fluid string '{text}' has an empty fluid name.");
        }

        if (fluid.FluidNames.Count > 1 && fluid.Backend.IsSingleFluid())
        {
            throw new UnknownFluidException($"The backend in '{text}' accepts one fluid only, not a mixture.");
        }

        if (fluid.FluidNames.Count > 1 && fluid.Fractions is null)
        {
            throw new UnknownFluidException(
                $"The mixture '{text}' has no fractions. Write them as in 'Methane[0.9]&Ethane[0.1]'.");
        }

        if (fluid.Backend.IsTabular() && fluid.TableSource is null)
        {
            throw new UnknownFluidException(
                $"The tables in '{text}' need a second backend to be calculated with, as in 'SVDSBTL&HEOS::Water'.");
        }

        if (fluid.TableSource?.IsTabular() == true)
        {
            throw new UnknownFluidException(
                $"The tables in '{text}' cannot be calculated with other tables. Name a backend with equations instead.");
        }

        if (!fluid.Backend.IsTabular() && fluid.TableOptions is not null)
        {
            throw new UnknownFluidException($"Only tabular backends accept options; '{text}' has another backend.");
        }
    }
}
