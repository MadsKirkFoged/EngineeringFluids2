using System.Text.Json;
using System.Text.Json.Nodes;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Data;

[TestClass]
public sealed class FluidLibraryTests
{
    [TestMethod]
    [DataRow("Water")]
    [DataRow("WATER")]
    [DataRow("H2O")]
    [DataRow("7732-18-5")]
    public void AFluidIsFoundByNameAliasAndCasNumber(string key)
    {
        Assert.AreEqual("Water", FluidLibrary.Shipped.Find(key).Identity.Name);
    }

    [TestMethod]
    public void AFluidIsReadOnlyOnceEvenWhenManyThreadsAskForIt()
    {
        var results = new FluidData[64];

        Parallel.For(0, results.Length, k => results[k] = FluidLibrary.Shipped.Find(k % 2 == 0 ? "R134a" : "811-97-2"));

        Assert.IsTrue(results.All(fluid => ReferenceEquals(fluid, results[0])));
    }

    [TestMethod]
    [DataRow("fluids")]
    [DataRow("added-fluids")]
    public void TheIndexMatchesTheFluidFiles(string folder)
    {
        IEnumerable<FluidIndexEntry> entries =
            from path in DataArchive.ListFiles(folder)
            where path.EndsWith(".json")
            let file = DataNode.ParseAll(DataArchive.ReadText(path), path).Single()
            let identity = FluidReader.ReadIdentity(file.Child("INFO"))
            select new FluidIndexEntry(
                folder, Path.GetFileNameWithoutExtension(path), identity.Name, identity.CasNumber, identity.Aliases);

        string expected = FluidIndex.Format(entries);

        if (expected != FluidIndex.ReadText(folder))
        {
            string correctedFile = Path.Combine(Path.GetTempPath(), "index.tsv");
            File.WriteAllText(correctedFile, expected);
            Assert.Fail($"data/{folder}/index.tsv is out of date. Replace it with {correctedFile}.");
        }
    }

    [TestMethod]
    public void NoTwoFluidsShareAName()
    {
        // The constructor would fail on a repeated key, so it is enough to see all fluids.
        Assert.AreEqual(148, FluidLibrary.Shipped.Names.Distinct().Count());
    }

    [TestMethod]
    [DataRow("r32", "'R32'")]
    [DataRow("wAtEr", "'water'")]
    [DataRow("Watr", "'water'")]
    [DataRow("Nitrogn", "'nitrogen'")]
    [DataRow("Glycol", "'PropyleneGlycol'")]
    public void AnUnknownNameIsAnsweredWithSimilarNames(string wrongName, string suggestion)
    {
        var error = Assert.ThrowsException<UnknownFluidException>(() => FluidLibrary.Shipped.Find(wrongName));

        StringAssert.Contains(error.Message, $"'{wrongName}'");
        StringAssert.Contains(error.Message, suggestion);
    }

    /// <summary>"R1234ZE" is an alias of only one of the two isomers. Suggesting it alone would hide the choice.</summary>
    [TestMethod]
    [DataRow("R1234ze", "'R1234ze(E)' or 'R1234ze(Z)'")]
    [DataRow("r1234ze", "'R1234ze(E)' or 'R1234ze(Z)'")]
    [DataRow("R1336mzz", "'R1336mzz(Z)' or 'r1336mzz(e)'")]
    public void ANameWithoutItsIsomerIsAnsweredWithAllIsomers(string incompleteName, string suggestions)
    {
        var error = Assert.ThrowsException<UnknownFluidException>(() => FluidLibrary.Shipped.Find(incompleteName));

        Assert.AreEqual($"There is no fluid named '{incompleteName}'. Did you mean {suggestions}?", error.Message);
    }

    [TestMethod]
    public void ANameThatResemblesNothingGetsNoSuggestion()
    {
        var error = Assert.ThrowsException<UnknownFluidException>(() => FluidLibrary.Shipped.Find("qqqqqqqqqqqq"));

        Assert.AreEqual("There is no fluid named 'qqqqqqqqqqqq'.", error.Message);
    }

    /// <summary>The original knows the capital form of every fluid name except this one.</summary>
    [TestMethod]
    public void EveryNameIsAlsoFoundInCapitals()
    {
        Assert.AreEqual("R1233zd(E)", FluidLibrary.Shipped.Find("R1233ZD(E)").Identity.Name);
        Assert.IsTrue(FluidLibrary.Shipped.Names.All(name => FluidLibrary.Shipped.Contains(name.ToUpperInvariant())));
    }

    [TestMethod]
    public void AddingAFluidCreatesANewLibrary()
    {
        FluidLibrary extended = FluidLibrary.Shipped.With(RenamedNitrogen("MyGas", "0-0-0"));

        Assert.AreEqual("MyGas", extended.Find("MYGAS").Identity.Name);
        Assert.AreEqual("MyGas", extended.Names.Last());
        Assert.IsFalse(FluidLibrary.Shipped.Contains("MyGas"));
        Assert.AreSame(FluidLibrary.Shipped.Find("Water"), extended.Find("Water"));
    }

    [TestMethod]
    public void AddingAnExistingFluidIsAnErrorUnlessReplacingIsAllowed()
    {
        string json = RenamedNitrogen("MyNitrogen", "7727-37-9");

        var error = Assert.ThrowsException<InvalidFluidDataException>(() => FluidLibrary.Shipped.With(json));
        StringAssert.Contains(error.Message, "'Nitrogen'");

        FluidLibrary replaced = FluidLibrary.Shipped.With(json, replaceExisting: true);
        Assert.AreEqual("MyNitrogen", replaced.Find("N2").Identity.Name);
        Assert.AreEqual(148, replaced.Names.Count());
    }

    [TestMethod]
    public void SeveralFluidsCanBeAddedAsAList()
    {
        string list = $"[{RenamedNitrogen("GasA", "0-0-1")}, {RenamedNitrogen("GasB", "0-0-2")}]";

        FluidLibrary extended = FluidLibrary.Shipped.With(list);

        Assert.IsTrue(extended.Contains("GasA") && extended.Contains("GasB"));
    }

    [TestMethod]
    public void AMistakeInAFluidIsReportedWithItsPlace()
    {
        JsonNode fluid = JsonNode.Parse(RenamedNitrogen("MyGas", "0-0-0"))!;
        fluid["EOS"]![0]!["alphar"]![0]!["n"]!.AsArray().RemoveAt(0);

        var error = Assert.ThrowsException<InvalidFluidDataException>(
            () => FluidLibrary.Shipped.With(fluid.ToJsonString()));

        StringAssert.StartsWith(error.Message, "fluid data: EOS[0].alphar[0]: ");
        StringAssert.Contains(error.Message, "\"n\" has");
    }

    /// <summary>
    /// With a reducing value of zero, the search for the density of a liquid never ended. The other mistakes were noticed in the
    /// first calculation, with an exception that did not say where they are.
    /// </summary>
    [TestMethod]
    [DataRow("ANCILLARIES.rhoL.reducing_value", "0", "\"reducing_value\" must be positive")]
    [DataRow("ANCILLARIES.rhoL.T_r", "-1", "\"T_r\" must be positive")]
    [DataRow("ANCILLARIES.rhoL.Tmax", "0", "\"Tmin\" must be less than \"Tmax\"")]
    [DataRow("EOS.0.molar_mass", "0", "\"molar_mass\" must be positive")]
    [DataRow("EOS.0.gas_constant", "1e999", "\"gas_constant\" must be positive")]
    [DataRow("EOS.0.STATES.reducing.T", "0", "\"T\" must be positive")]
    [DataRow("EOS.0.STATES.sat_min_liquid.T", "500", "\"T\" must be lower than the reducing temperature")]
    [DataRow("EOS.0.SUPERANCILLARY.jexpansions_p", "[]", "\"jexpansions_p\" is an empty list")]
    [DataRow("EOS.0.SUPERANCILLARY.jexpansions_p.0.coef", "[]", "at least one number in \"coef\"")]
    [DataRow("EOS.0.SUPERANCILLARY.jexpansions_p.0.xmax", "70", "must start where the one before ends")]
    public void AnImpossibleNumberIsReportedAtOnce(string place, string value, string problem)
    {
        JsonNode fluid = JsonNode.Parse(RenamedNitrogen("MyGas", "0-0-0"))!;
        string[] steps = place.Split('.');
        JsonNode parent = steps.SkipLast(1).Aggregate(
            fluid, (node, step) => (int.TryParse(step, out int index) ? node[index] : node[step])!);
        parent[steps[^1]] = JsonNode.Parse(value);

        var error = Assert.ThrowsException<InvalidFluidDataException>(
            () => FluidLibrary.Shipped.With(fluid.ToJsonString()));

        StringAssert.Contains(error.Message, problem);
    }

    [TestMethod]
    public void AnUnknownDensityThatNoCalculationNeedsIsAccepted()
    {
        JsonNode fluid = JsonNode.Parse(RenamedNitrogen("MyGas", "0-0-0"))!;
        fluid["STATES"]!["triple_vapor"]!["rhomolar"] = 0;

        Assert.IsTrue(FluidLibrary.Shipped.With(fluid.ToJsonString()).Contains("MyGas"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFluidThatSharesNamesWithSeveralFluidsIsRefused(bool replaceExisting)
    {
        // The name belongs to argon and the number to nitrogen.
        var error = Assert.ThrowsException<InvalidFluidDataException>(
            () => FluidLibrary.Shipped.With(RenamedNitrogen("Argon", "7727-37-9"), replaceExisting));

        StringAssert.Contains(error.Message, "'Argon'");
        StringAssert.Contains(error.Message, "'Nitrogen'");
    }

    [TestMethod]
    public void TextThatIsNotJsonIsReported()
    {
        var error = Assert.ThrowsException<InvalidFluidDataException>(() => FluidLibrary.Shipped.With("{ nonsense"));

        Assert.IsInstanceOfType<JsonException>(error.InnerException);
    }

    [TestMethod]
    public void TheOriginalTextOfAFluidIsAvailable()
    {
        Assert.AreEqual(DataArchive.ReadText("fluids/Water.json"), FluidLibrary.Shipped.FindJson("H2O"));
    }

    private static string RenamedNitrogen(string name, string casNumber)
    {
        JsonNode fluid = JsonNode.Parse(DataArchive.ReadText("fluids/Nitrogen.json"))!;
        fluid["INFO"]!["NAME"] = name;
        fluid["INFO"]!["CAS"] = casNumber;
        fluid["INFO"]!["ALIASES"] = new JsonArray();
        return fluid.ToJsonString();
    }
}
