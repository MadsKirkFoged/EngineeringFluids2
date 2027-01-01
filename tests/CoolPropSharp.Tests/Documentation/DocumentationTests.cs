using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Documentation;

/// <summary>
/// The code in the documents for users is that of the tests in this folder. <see cref="DocumentedExample"/> explains it.
/// </summary>
[TestClass]
public partial class DocumentationTests
{
    private static readonly string[] s_documents = ["README.md", "docs/USER-GUIDE.md"];

    /// <summary>Documents for developers. Their code is not tested, only their links.</summary>
    private static readonly string[] s_developerDocuments = ["docs/README.md", "docs/ARCHITECTURE.md"];

    [TestMethod]
    public void Every_block_of_code_in_the_documents_is_a_tested_example()
    {
        Dictionary<string, string> examples = ReadExamples();
        var problems = new List<string>();
        var used = new HashSet<string>();
        foreach (string document in s_documents)
        {
            string text = DocumentedExample.ReadText(PathOf(document));
            Assert.AreEqual(
                CodeFence().Count(text), Example().Count(text), $"{document} has a block of code without a name.");
            foreach (GroupCollection block in Example().Matches(text).Select(match => match.Groups))
            {
                string name = block["name"].Value;
                used.Add(name);
                string expected = examples.GetValueOrDefault(name, "(There is no such example.)");
                if (block["code"].Value != expected)
                {
                    problems.Add($"{document}, {name}. The code of the test is:\n{expected}\n");
                }
            }
        }

        problems.AddRange(examples.Keys.Except(used).Select(name => $"No document shows the example {name}."));
        Assert.AreEqual(0, problems.Count, string.Join('\n', problems));
    }

    [TestMethod]
    public void Every_link_in_the_documents_leads_to_a_file_or_a_heading()
    {
        foreach (string document in s_documents.Concat(s_developerDocuments))
        {
            string text = DocumentedExample.ReadText(PathOf(document));
            foreach (string target in Link().Matches(text).Select(match => match.Groups["target"].Value))
            {
                Assert.IsTrue(LeadsSomewhere(PathOf(document), target), $"{document} has a link to '{target}', which does not exist.");
            }
        }
    }

    /// <summary>
    /// Finds names in the text that no longer exist. It looks at inline code such as `StateAt`, `Fluid.Load("Water")` or
    /// `PureFluidModel`, and leaves out single words, which can be anything. "AS." is the usual name of an object of CoolProp in Python.
    /// </summary>
    [TestMethod]
    public void Every_name_of_a_type_or_member_in_the_text_exists()
    {
        Type[] types = typeof(CoolProp).Assembly.GetExportedTypes();
        HashSet<string> known =
        [
            .. types.Select(type => type.Name),
            .. types.SelectMany(type => type.GetMembers()).Select(member => member.Name),
            .. Fluid.Names,
            .. Fluid.IncompressibleNames,
            nameof(ArgumentException),
            nameof(NotSupportedException),
        ];

        string[] unknown =
        [
            .. s_documents.Select(document => DocumentedExample.ReadText(PathOf(document)))
                .SelectMany(text => InlineName().Matches(text))
                .Select(match => match.Groups["name"].Value)
                .Where(name => !name.StartsWith("AS.") && !name.Split('.').All(known.Contains)),
        ];

        Assert.AreEqual(0, unknown.Length, $"There is nothing with these names: {string.Join(", ", unknown)}");
    }

    private static bool LeadsSomewhere(string document, string target)
    {
        if (target.StartsWith("https:"))
        {
            return true;
        }

        string[] parts = target.Split('#');
        string file = parts[0].Length == 0 ? document : Path.Combine(document, "..", parts[0]);
        return parts.Length == 1
            ? Path.Exists(file)
            : File.Exists(file) && Heading().Matches(DocumentedExample.ReadText(file))
                .Any(match => AnchorOf(match.Groups["title"].Value) == parts[1]);
    }

    private static Dictionary<string, string> ReadExamples([CallerFilePath] string thisFile = "") => Directory
        .EnumerateFiles(Path.GetDirectoryName(thisFile)!, "*Examples.cs")
        .SelectMany(DocumentedExample.RegionsIn)
        .ToDictionary(example => example.Key, example => example.Value);

    private static string PathOf(string document, [CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(thisFile, "../../../..", document));

    /// <summary>The name that a heading gets on a web page: lower case, a hyphen for each space, no other signs.</summary>
    private static string AnchorOf(string heading) =>
        NotInAnchor().Replace(heading.ToLowerInvariant(), "").Replace(' ', '-');

    /// <remarks>The line "using CoolPropSharp;" cannot stand inside of a method, so it is not part of the code.</remarks>
    [GeneratedRegex(
        @"^<!-- example: (?<name>\w+) -->\n```csharp\n(using CoolPropSharp;\n\n)?(?<code>.*?)\n```$",
        RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex Example();

    [GeneratedRegex("^```(cs|C#|c#)", RegexOptions.Multiline)]
    private static partial Regex CodeFence();

    [GeneratedRegex(@"\]\((?<target>[^)\s]+)\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"`(?<name>[A-Z][a-z0-9]*[A-Z.]\w*(\.\w+)*)[`(<]")]
    private static partial Regex InlineName();

    [GeneratedRegex("^#+ (?<title>.+)$", RegexOptions.Multiline)]
    private static partial Regex Heading();

    [GeneratedRegex(@"[^\w\- ]")]
    private static partial Regex NotInAnchor();
}
