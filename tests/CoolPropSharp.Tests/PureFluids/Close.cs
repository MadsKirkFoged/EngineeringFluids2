using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>Compares numbers with a relative tolerance.</summary>
internal static class Close
{
    public static void AssertAreClose(double expected, double actual, double relativeTolerance, string what = "") =>
        Assert.AreEqual(expected, actual, relativeTolerance * Math.Abs(expected), what);
}
