using System.Collections.Immutable;
using CoolPropSharp.Cubics;
using CoolPropSharp.Data;
using CoolPropSharp.Incompressible;
using CoolPropSharp.PcSaft;

namespace CoolPropSharp.Api;

/// <summary>Everything that can be found by name: one library for each kind of equations.</summary>
/// <remarks>
/// A library that nobody has changed is the one that comes with CoolPropSharp. It is read when it is asked for, because most
/// programs need only one of the four, and reading the others would make their first call slower.
/// </remarks>
internal sealed record FluidLibraries
{
    /// <summary>Fluids with an equation for the Helmholtz energy.</summary>
    public FluidLibrary Fluids { get => field ?? FluidLibrary.Shipped; init; }

    /// <summary>Incompressible liquids.</summary>
    public LiquidLibrary Liquids { get => field ?? LiquidLibrary.Shipped; init; }

    /// <summary>Fluids for cubic equations.</summary>
    public CubicFluidLibrary Cubics { get => field ?? CubicFluidLibrary.Shipped; init; }

    /// <summary>Substances and their interactions for PC-SAFT.</summary>
    public PcSaftLibrary PcSaft { get => field ?? PcSaftLibrary.Shipped; init; }

    /// <summary>
    /// The reference states that were chosen for mixtures. The key is the kind of equations, the components and their fractions, so
    /// that "R410A.mix" and the same mixture written with its components are one mixture.
    /// </summary>
    private ImmutableDictionary<string, ReferenceState> MixtureReferences { get; init; } =
        ImmutableDictionary<string, ReferenceState>.Empty;

    /// <summary>What comes with the library.</summary>
    public static FluidLibraries Shipped { get; } = new();

    /// <summary>
    /// Finds the data of a fluid by its name. With the ending "-SRK" or "-PengRobinson" the fluid gets a cubic equation.
    /// </summary>
    /// <exception cref="UnknownFluidException">There is no such fluid.</exception>
    public FluidData FindFluid(string name) => !Fluids.Contains(name) && CubicVariant.Read(name) is { } variant
        ? CubicVariant.CreateNamed(Fluids.Find(variant.Fluid), name, variant.Equation)
        : Fluids.Find(name);

    /// <summary>Returns the same libraries with a reference state for one mixture, which replaces an earlier one.</summary>
    public FluidLibraries With(Backend backend, MixtureModel mixture, ReferenceState reference) => this with
    {
        MixtureReferences = reference == ReferenceState.Default
            ? MixtureReferences.Remove(KeyOf(backend, mixture))
            : MixtureReferences.SetItem(KeyOf(backend, mixture), reference),
    };

    /// <summary>Returns a model with the reference state that was chosen for its mixture, if there is one.</summary>
    public FluidModel ApplyReference(Backend backend, FluidModel model) =>
        !MixtureReferences.IsEmpty
        && model is MixtureModel mixture
        && MixtureReferences.TryGetValue(KeyOf(backend, mixture), out ReferenceState? reference)
            ? mixture.WithReferenceState(reference)
            : model;

    /// <summary>The components are sorted, because their order makes no difference to a mixture.</summary>
    private static string KeyOf(Backend backend, MixtureModel mixture) =>
        $"{backend}::{string.Join('&', mixture.Name.Split('&').Order(StringComparer.Ordinal))}";
}
