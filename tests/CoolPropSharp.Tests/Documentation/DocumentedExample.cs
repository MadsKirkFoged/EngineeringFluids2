using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Documentation;

/// <summary>Keeps the code in README.md and docs/USER-GUIDE.md compiling, and the numbers in it right.</summary>
/// <remarks>
/// <para>
/// Every example of the documents is a test method in this folder. The part that the reader sees stands in a region with the name of
/// the method. The document has the same code below a comment with this name, which is invisible when the document is displayed:
/// </para>
/// <code>
/// &lt;!-- example: FirstState --&gt;
/// ```csharp
/// ...
/// ```
/// </code>
/// <para>
/// <see cref="DocumentationTests"/> compares both texts. In a region, a comment behind code is a result, and a comment on a line of
/// its own is an explanation. <see cref="Check"/> compares the results with the calculated values, so no number remains unchecked.
/// </para>
/// <para>To change an example, change the method, run the tests, and copy the region into the document.</para>
/// </remarks>
internal static partial class DocumentedExample
{
    /// <summary>
    /// Compares the results in the comments of an example with the calculated values. A number may differ by half a unit of its
    /// last digit. What follows the number, such as a unit, is not read. Every other value must be written as its text.
    /// </summary>
    /// <param name="values">One value for each comment behind code, in the same order.</param>
    /// <param name="example">Name of the calling method and of its region.</param>
    /// <param name="sourceFile">File of the calling method.</param>
    public static void Check(
        object?[] values, [CallerMemberName] string example = "", [CallerFilePath] string sourceFile = "")
    {
        string code = RegionsIn(sourceFile)[example];
        string[] results = [.. ResultComment().Matches(code).Select(match => match.Groups["result"].Value)];

        string[] wrong =
        [
            .. results.Zip(values).Where(pair => !Agree(pair.First, pair.Second))
                .Select(pair => $"'{pair.First}' is {TextOf(pair.Second)}"),
        ];
        Assert.AreEqual(0, wrong.Length, string.Join(Environment.NewLine, wrong));
        Assert.AreEqual(results.Length, values.Length, "Each comment behind code needs one value.");
    }

    /// <summary>The code of all examples in a source file, by name, without the indentation.</summary>
    public static Dictionary<string, string> RegionsIn(string sourceFile) => Region().Matches(ReadText(sourceFile))
        .ToDictionary(
            match => match.Groups["name"].Value,
            match => match.Groups["code"].Value.Replace($"\n{match.Groups["indent"].Value}", "\n").Trim());

    /// <summary>Reads a file with the same line ends on every computer.</summary>
    public static string ReadText(string file) => File.ReadAllText(file).ReplaceLineEndings("\n");

    private static bool Agree(string written, object? value)
    {
        if (value is not double number)
        {
            return written == TextOf(value);
        }

        string digits = written.Split(' ')[0];
        return double.TryParse(digits, CultureInfo.InvariantCulture, out double expected)
            && Math.Abs(number - expected) <= 0.5001 * LastDigitOf(digits);
    }

    private static string TextOf(object? value) => value is bool answer
        ? answer ? "true" : "false"
        : string.Create(CultureInfo.InvariantCulture, $"{value}");

    /// <summary>The value of one unit in the last digit, for example 0.01 for "4.18" and 1e-7 for "8.9e-6".</summary>
    private static double LastDigitOf(string number)
    {
        string[] parts = number.Split('e');
        int decimals = parts[0].Contains('.') ? parts[0].Length - parts[0].IndexOf('.') - 1 : 0;
        int exponent = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0;
        return Math.Pow(10, exponent - decimals);
    }

    [GeneratedRegex(@"\n(?<indent> *)#region (?<name>\w+)(?<code>\n.*?)\n *#endregion", RegexOptions.Singleline)]
    private static partial Regex Region();

    [GeneratedRegex("^ *[^ /].* // (?<result>.+)$", RegexOptions.Multiline)]
    private static partial Regex ResultComment();
}
