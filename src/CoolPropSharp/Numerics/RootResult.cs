using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace CoolPropSharp.Numerics;

/// <summary>
/// The outcome of a search for a root: either the root, or the reason why none was found.
/// </summary>
/// <remarks>
/// A flash calculation often tries a fast method first and a robust one after it, so "not found" is an ordinary
/// outcome here and not an exception. Who cannot go on without the root simply reads <see cref="Root"/>, which
/// throws, or calls <see cref="Require(string)"/> to say in the message what was being calculated.
/// </remarks>
internal sealed class RootResult
{
    private readonly double _root;

    private RootResult(double root, double residual, string? failure)
    {
        _root = root;
        Residual = residual;
        Failure = failure;
    }

    /// <summary>True when a root was found.</summary>
    [MemberNotNullWhen(false, nameof(Failure))]
    public bool Found => Failure is null;

    /// <summary>The root.</summary>
    /// <exception cref="SolutionNotFoundException">No root was found.</exception>
    public double Root => Found ? _root : throw new SolutionNotFoundException(Failure);

    /// <summary>
    /// The function value at the last point that was evaluated, or NaN when no root was found. Bracketing methods
    /// return that very point; methods that follow the slope return a point one step closer to the root.
    /// </summary>
    public double Residual { get; }

    /// <summary>A sentence that says why no root was found, or null when one was.</summary>
    public string? Failure { get; }

    public static RootResult At(double root, double residual) => new(root, residual, failure: null);

    public static RootResult NotFound(string reason) => new(double.NaN, double.NaN, reason);

    public static RootResult NotFound(InvariantText reason) => NotFound(reason.ToString());

    /// <summary>Returns the root, or throws an exception that names the quantity that was searched for.</summary>
    /// <param name="quantity">For example "the melting temperature at 1E+08 Pa".</param>
    public double Require(string quantity) =>
        Found ? _root : throw new SolutionNotFoundException($"Could not find {quantity}. {Failure}");

    /// <inheritdoc cref="Require(string)"/>
    public double Require([InterpolatedStringHandlerArgument("")] FailureText quantity) =>
        Found ? _root : Require(quantity.ToString());
}
