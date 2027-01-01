using CoolPropSharp.Data;
using CoolPropSharp.Mixtures.Interactions;
using CoolPropSharp.Mixtures.MultiFluid;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>Creates the equation of a mixture without the searches for phases.</summary>
internal static class MixtureFactory
{
    /// <summary>The equation for one composition.</summary>
    public static MultiFluidAtComposition EquationOf(string[] names, params double[] fractions) =>
        new(EquationOf(names), new Composition(fractions));

    /// <summary>The equation for any composition.</summary>
    public static MultiFluidEquation EquationOf(string[] names)
    {
        FluidData[] fluids = [.. names.Select(FluidLibrary.Shipped.Find)];
        return new MultiFluidEquation(
            [.. fluids.Select(MultiFluidComponent.Create)],
            InteractionLibrary.Shipped.MatrixOf([.. fluids], estimate: null),
            MixtureOptions.Default);
    }
}
