using System.Collections.Frozen;
using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Transport;

namespace CoolPropSharp.Mixtures.Transport;

/// <summary>The published parameters of all fluids for one property. They are read from <c>data/transport</c>.</summary>
/// <typeparam name="T">The parameters of one fluid.</typeparam>
/// <remarks>
/// Fluids of the same kind are in a group, whose curve is known better than that of a single fluid. A fluid has a curve of its own
/// if there are enough measurements for it, otherwise that of the group, stretched with the scaling factor of the fluid.
/// </remarks>
internal sealed class EntropyScalingTable<T>
    where T : class
{
    private readonly FrozenDictionary<string, T> _fluids;
    private readonly string _property;

    /// <param name="fileName">Name of the file without folder and extension.</param>
    /// <param name="property">What is calculated, for error messages.</param>
    /// <param name="read">Creates the parameters of a fluid from its entry in the file and its curve.</param>
    public EntropyScalingTable(string fileName, string property, Func<DataNode, EntropyCurve, T> read)
    {
        _property = property;
        DataNode file = CoefficientFile.Read(fileName);
        ImmutableArray<ImmutableArray<double>> groups = file.Table("groups");
        _fluids = file.Children("fluids").ToFrozenDictionary(
            fluid => fluid.Text("name"), fluid => read(fluid, CurveOf(fluid, groups)));
    }

    /// <summary>The names in the table, which are those of REFPROP.</summary>
    public IEnumerable<string> Names => _fluids.Keys;

    /// <summary>Finds the parameters by the name in the table.</summary>
    public T this[string name] => _fluids[name];

    /// <summary>Finds the parameters of a fluid.</summary>
    /// <exception cref="PropertyNotAvailableException">There are none.</exception>
    public T Find(FluidIdentity fluid) =>
        _fluids.TryGetValue(fluid.RefpropName, out T? found)
        || _fluids.TryGetValue(fluid.Name.ToUpperInvariant(), out found)
            ? found
            : throw new PropertyNotAvailableException(
                $"There are no parameters for {fluid.Name}, which are needed for the {_property} of a mixture.");

    private static EntropyCurve CurveOf(DataNode fluid, ImmutableArray<ImmutableArray<double>> groups) => new(
        fluid.Has("n")
            ? EntropyPolynomial.Of(fluid.Numbers("n"))
            : EntropyPolynomial.Of(groups[(int)fluid.Number("group") - 1]).Stretched(fluid.Number("scaling_factor")),
        fluid.Has("highest_entropy") ? fluid.Number("highest_entropy") : double.PositiveInfinity);
}
