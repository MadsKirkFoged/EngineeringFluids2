using CoolPropSharp.Api;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

[TestClass]
public class RequestedOutputParserTests
{
    [TestMethod]
    public void A_name_is_a_property()
    {
        Assert.AreEqual(new PropertyOutput(Property.MassEnthalpy), RequestedOutputParser.Parse("H"));
    }

    [TestMethod]
    [DataRow("d(Hmass)/d(T)|P")]
    [DataRow("d(H)/d(T)|P")]
    [DataRow("d(HMASS)/d(T)|P")]
    [DataRow("∂(H)/∂(T)|P")]
    public void A_partial_derivative_names_three_properties(string text)
    {
        Assert.AreEqual(
            new PartialDerivativeOutput(Property.MassEnthalpy, Property.Temperature, Property.Pressure),
            RequestedOutputParser.Parse(text));
    }

    [TestMethod]
    [DataRow("d(P)/d(T)|sigma")]
    [DataRow("d(P)/d(T)|SIGMA")]
    public void Sigma_means_along_the_saturation_curve(string text)
    {
        Assert.AreEqual(
            new SaturationDerivativeOutput(Property.Pressure, Property.Temperature), RequestedOutputParser.Parse(text));
    }

    [TestMethod]
    public void A_second_derivative_contains_the_first()
    {
        var first = new PartialDerivativeOutput(Property.Pressure, Property.MolarDensity, Property.Temperature);

        Assert.AreEqual(
            new SecondPartialDerivativeOutput(first, Property.Temperature, Property.MolarEntropy),
            RequestedOutputParser.Parse("d(d(P)/d(Dmolar)|T)/d(T)|Smolar"));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("Foo")]
    [DataRow("D&H")]
    [DataRow("d(P)/d(T)")]
    [DataRow("d(P)/d(T)|p")]
    [DataRow("d(P)/d(Foo)|D")]
    [DataRow("(P)/d(T)|D")]
    [DataRow("d(P/d(T)|D")]
    [DataRow("d()/d(T)|D")]
    [DataRow("d(P)/d(T)||D")]
    [DataRow("d(P)//d(T)|D")]
    [DataRow("|")]
    [DataRow("/|")]
    [DataRow("d(d(P)/d(T)|sigma)/d(T)|D", DisplayName = "derivative of a saturation derivative")]
    [DataRow("d(d(P)/d(T)|D)/d(T)|sigma", DisplayName = "second derivative along saturation")]
    [DataRow("d(d(d(P)/d(T)|D)/d(T)|D)/d(T)|D", DisplayName = "third derivative")]
    public void Anything_else_is_refused(string text)
    {
        var error = Assert.ThrowsException<UnknownPropertyException>(() => RequestedOutputParser.Parse(text));

        StringAssert.Contains(error.Message, $"'{text}'");
    }
}
