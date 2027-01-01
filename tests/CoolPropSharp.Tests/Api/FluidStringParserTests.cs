using CoolPropSharp.Api;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

[TestClass]
public class FluidStringParserTests
{
    [TestMethod]
    [DataRow("Water")]
    [DataRow("HEOS::Water")]
    [DataRow("HelmholtzEOSBackend::Water")]
    [DataRow("?::Water")]
    [DataRow("::Water")]
    [DataRow("Water?")]
    [DataRow("Water?{}")]
    [DataRow("HEOS?{}::Water")]
    public void The_default_is_a_Helmholtz_equation(string text)
    {
        FluidSpecification fluid = FluidStringParser.Parse(text);

        Assert.AreEqual(Backend.Helmholtz, fluid.Backend);
        CollectionAssert.AreEqual(new[] { "Water" }, fluid.FluidNames.ToArray());
        Assert.IsNull(fluid.Fractions);
        Assert.IsNull(fluid.TableOptions);
    }

    [TestMethod]
    [DataRow("PR::Propane", "PengRobinson")]
    [DataRow("SRK::Propane", "SoaveRedlichKwong")]
    [DataRow("IF97::Water", "IndustrialWater97")]
    [DataRow("INCOMP::Water", "Incompressible")]
    [DataRow("PCSAFT::PROPANE", "PcSaft")]
    [DataRow("GERG2008::Methane", "Gerg2008")]
    public void The_text_before_the_double_colon_is_the_backend(string text, string expected)
    {
        Assert.AreEqual(expected, FluidStringParser.Parse(text).Backend.ToString());
    }

    [TestMethod]
    public void Fractions_stand_in_brackets()
    {
        FluidSpecification fluid = FluidStringParser.Parse("PR::Methane[0.9]&Ethane[ +1e-1]");

        CollectionAssert.AreEqual(new[] { "Methane", "Ethane" }, fluid.FluidNames.ToArray());
        CollectionAssert.AreEqual(new[] { 0.9, 0.1 }, fluid.Fractions!.ToArray());
    }

    [TestMethod]
    public void The_sum_of_fractions_is_not_checked()
    {
        FluidSpecification fluid = FluidStringParser.Parse("Methane[0.25]&Ethane[0.25]");

        CollectionAssert.AreEqual(new[] { 0.25, 0.25 }, fluid.Fractions!.ToArray());
    }

    [TestMethod]
    [DataRow("Methane[0]&Ethane[1]")]
    [DataRow("Methane[1e-16]&Ethane[1]")]
    [DataRow("Methane[]&Ethane[1]")]
    public void Absent_components_are_left_out(string text)
    {
        FluidSpecification fluid = FluidStringParser.Parse(text);

        CollectionAssert.AreEqual(new[] { "Ethane" }, fluid.FluidNames.ToArray());
        CollectionAssert.AreEqual(new[] { 1.0 }, fluid.Fractions!.ToArray());
    }

    [TestMethod]
    public void A_solution_may_have_the_fraction_zero()
    {
        CollectionAssert.AreEqual(new[] { 0.0 }, FluidStringParser.Parse("INCOMP::MEG[0]").Fractions!.ToArray());
    }

    [TestMethod]
    [DataRow("INCOMP::MEG-50%")]
    [DataRow("INCOMP::MEG-5e1%")]
    [DataRow("INCOMP::MEG[0.5]")]
    public void A_concentration_may_be_a_percentage_or_a_fraction(string text)
    {
        FluidSpecification fluid = FluidStringParser.Parse(text);

        CollectionAssert.AreEqual(new[] { "MEG" }, fluid.FluidNames.ToArray());
        CollectionAssert.AreEqual(new[] { 0.5 }, fluid.Fractions!.ToArray());
    }

    [TestMethod]
    [DataRow("cis-2-Butene")]
    [DataRow("R1234ze(E)")]
    [DataRow("R410A.mix")]
    public void Unusual_fluid_names_are_kept(string name)
    {
        CollectionAssert.AreEqual(new[] { name }, FluidStringParser.Parse(name).FluidNames.ToArray());
    }

    [TestMethod]
    public void The_decimal_separator_of_fractions_can_be_a_comma()
    {
        FluidSpecification fluid = FluidStringParser.Parse("Methane[0,9]&Ethane[0,1]", decimalSeparator: ',');

        CollectionAssert.AreEqual(new[] { 0.9, 0.1 }, fluid.Fractions!.ToArray());
    }

    [TestMethod]
    public void A_percentage_uses_a_point_even_when_fractions_use_a_comma()
    {
        FluidSpecification fluid = FluidStringParser.Parse("INCOMP::MEG-12.5%", decimalSeparator: ',');

        CollectionAssert.AreEqual(new[] { 0.125 }, fluid.Fractions!.ToArray());
    }

    [TestMethod]
    [DataRow("""SVDSBTL&IF97?{"a":1}::Water""")]
    [DataRow("""SVDSBTL&IF97::Water?{"a":1}""")]
    public void Tables_have_a_source_and_may_have_options(string text)
    {
        FluidSpecification fluid = FluidStringParser.Parse(text);

        Assert.AreEqual(Backend.SurfaceTable, fluid.Backend);
        Assert.AreEqual(Backend.IndustrialWater97, fluid.TableSource);
        Assert.AreEqual("""{"a":1}""", fluid.TableOptions);
    }

    [TestMethod]
    [DataRow("BICUBIC::Water")]
    [DataRow("TTSE::Water")]
    public void Tables_on_a_grid_without_a_source_are_made_with_the_Helmholtz_energy(string text) =>
        Assert.AreEqual(Backend.Helmholtz, FluidStringParser.Parse(text).TableSource);

    [TestMethod]
    public void Options_can_come_from_a_file()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"a":1}""");

            Assert.AreEqual("""{"a":1}""", FluidStringParser.Parse($"BICUBIC&HEOS::Water?@{path}").TableOptions);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [DataRow("", DisplayName = "empty")]
    [DataRow("HEOS::", DisplayName = "no fluid")]
    [DataRow("heos::Water", DisplayName = "backend in lower case")]
    [DataRow("Foo::Water", DisplayName = "unknown backend")]
    [DataRow("Methane&Ethane", DisplayName = "mixture without fractions")]
    [DataRow("Methane[0.5]&Ethane", DisplayName = "one fraction missing")]
    [DataRow("Methane[0.5]&", DisplayName = "empty component")]
    [DataRow("Methane[0.5][0.5]", DisplayName = "two fractions")]
    [DataRow("Methane[1.1]", DisplayName = "fraction above one")]
    [DataRow("Methane[-0.1]&Ethane[1]", DisplayName = "negative fraction")]
    [DataRow("Methane[0,5]", DisplayName = "comma instead of point")]
    [DataRow("Methane[0.5 ]", DisplayName = "space after the number")]
    [DataRow("Methane[nan]", DisplayName = "not a number")]
    [DataRow("Methane[0]&Ethane[0]", DisplayName = "all fractions zero")]
    [DataRow("INCOMP::MEG-abc%", DisplayName = "percentage without number")]
    [DataRow("INCOMP::MEG-20%%", DisplayName = "two percent signs")]
    [DataRow("INCOMP::MEG-2-0%", DisplayName = "two hyphens")]
    [DataRow("INCOMP::MEG[0.5]&LiBr[0.5]", DisplayName = "mixture of solutions")]
    [DataRow("SVDSBTL::Water", DisplayName = "table without source")]
    [DataRow("BICUBIC&TTSE::Water", DisplayName = "table from a table")]
    [DataRow("""Water?{"a":1}""", DisplayName = "options without table")]
    [DataRow("HEOS?{}::Water?{}", DisplayName = "options twice")]
    public void A_malformed_fluid_string_is_refused(string text)
    {
        Assert.ThrowsException<UnknownFluidException>(() => FluidStringParser.Parse(text));
    }

    [TestMethod]
    public void A_missing_file_with_options_is_named()
    {
        var error = Assert.ThrowsException<InvalidTableOptionsException>(
            () => FluidStringParser.Parse("BICUBIC&HEOS::Water?@no such file"));

        StringAssert.Contains(error.Message, "no such file");
    }

    [TestMethod]
    [DataRow("REFPROP::Water")]
    [DataRow("REFPROP-Water")]
    [DataRow("REFPROP-MIX:Methane&Ethane")]
    [DataRow("TREND::Water")]
    public void Backends_that_need_other_software_are_refused_by_name(string text)
    {
        var error = Assert.ThrowsException<UnsupportedModelException>(() => FluidStringParser.Parse(text));

        StringAssert.Contains(error.Message, text[..5]);
    }
}
