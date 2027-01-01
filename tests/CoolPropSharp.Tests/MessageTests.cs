using System.Buffers.Binary;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests;

/// <summary>Texts for the user are English sentences. Numbers in them have a decimal point on every computer.</summary>
[TestClass]
public sealed class MessageTests
{
    [TestMethod]
    [DataRow("HEOS::Water", 101325.5)]
    [DataRow("HEOS::Methane[0.5]&Ethane[0.5]", 101325.5)]
    [DataRow("GERG2008::Methane[0.5]&Ethane[0.5]", 101325.5)]
    [DataRow("PR::Propane", -0.25)]
    [DataRow("SRK::Methane[0.5]&Ethane[0.5]", -0.25)]
    [DataRow("PCSAFT::METHANE[0.5]&N-HEPTANE[0.5]", 101325.5)]
    [DataRow("IF97::Water", 101325.5)]
    [DataRow("INCOMP::MEG[0.5]", 101325.5)]
    public void Messages_do_not_depend_on_the_language_of_the_user(string fluid, double pressure)
    {
        CultureInfo usual = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = WithDecimalComma();

            string message = RefusalOf(() =>
                CoolProp.LoadModel(fluid).StateAt(Property.Temperature, 0.25, Property.Pressure, pressure));

            StringAssert.Contains(message, "0.25");
            StringAssert.DoesNotMatch(message, new Regex(@"\d,\d"));
        }
        finally
        {
            CultureInfo.CurrentCulture = usual;
        }
    }

    [TestMethod]
    public void No_text_of_the_library_formats_a_number_in_the_language_of_the_user()
    {
        const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static
            | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        IEnumerable<MethodBase> methods = typeof(CoolProp).Assembly.GetTypes()
            .Where(type => type != typeof(InvariantText))
            .SelectMany(type => type.GetMethods(Declared).Concat<MethodBase>(type.GetConstructors(Declared)));

        string[] wrong = [.. methods.Where(FormatsNumberInUsualWay)
            .Select(method => $"{method.DeclaringType}.{method.Name}")];

        Assert.AreEqual(0, wrong.Length, $"InvariantText is needed in {string.Join(Environment.NewLine, wrong)}");
    }

    private static string RefusalOf(Action calculation)
    {
        try
        {
            calculation();
        }
        catch (FluidPropertyException refusal)
        {
            return refusal.Message;
        }

        throw new AssertFailedException("The state was calculated, although this is impossible.");
    }

    private static CultureInfo WithDecimalComma()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberDecimalSeparator = ",";
        return culture;
    }

    /// <summary>
    /// Whether the code of a method puts a number into an ordinary interpolated string, or turns it into text without naming a
    /// culture. The texts that the compiler writes for records are not found.
    /// </summary>
    private static bool FormatsNumberInUsualWay(MethodBase method)
    {
        const byte Call = 0x28;
        const byte MethodOfOtherAssembly = 0x0A;
        const byte GenericMethod = 0x2B;
        byte[] code = method.GetMethodBody()?.GetILAsByteArray() ?? [];
        for (int i = 0; i + sizeof(int) < code.Length; i++)
        {
            if (code[i] == Call && code[i + sizeof(int)] is MethodOfOtherAssembly or GenericMethod
                && IsFormattingOfNumber(method.Module, BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(i + 1))))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsFormattingOfNumber(Module module, int token)
    {
        try
        {
            return module.ResolveMethod(token) is { } called && (called.IsGenericMethod
                ? called.DeclaringType == typeof(DefaultInterpolatedStringHandler)
                    && called.GetGenericArguments()[0] is { } type
                    && (type == typeof(double) || type == typeof(double?))
                : called.DeclaringType == typeof(double) && called.Name == nameof(double.ToString)
                    && called.GetParameters().All(parameter => parameter.ParameterType != typeof(IFormatProvider)));
        }
        catch (ArgumentException)
        {
            // The bytes only looked like a call, or the called method belongs to a generic one.
            return false;
        }
    }
}
