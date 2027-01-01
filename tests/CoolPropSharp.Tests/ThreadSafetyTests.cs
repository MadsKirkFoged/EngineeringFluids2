using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests;

/// <summary>
/// Models and states can be shared between threads without locks. They calculate some values only when they are asked for, so
/// the moment to test is the first use, by all threads at the same time.
/// </summary>
[TestClass]
public class ThreadSafetyTests
{
    private const int Threads = 8;

    /// <summary>Their objects belong to one calculation, and no other thread ever sees them.</summary>
    private static readonly string[] s_usedByOneCalculation =
    [
        "BrentSearch", "Toms748Search", "TurnedRow", "ThreePhaseLine", "FormulaMemory", "FormulaParser", "SumInProgress",
        "SurfaceOptionsReader",
    ];

    /// <summary>
    /// A reference is replaced in one step. A number with a mark whether it is there, such as a <c>double?</c>, is not: another
    /// thread could see the mark before the number.
    /// </summary>
    [TestMethod]
    public void Values_that_are_remembered_later_are_replaced_in_one_step()
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.DeclaredOnly;
        IEnumerable<string> unsafeFields =
            from type in typeof(CoolProp).Assembly.GetTypes()
            where type.IsClass && !type.FullName!.Contains('<') && !s_usedByOneCalculation.Contains(type.Name)
            from field in type.GetFields(All)
            let isParameterOfConstructor = field.Name.EndsWith(">P", StringComparison.Ordinal)
            where !field.IsInitOnly && !field.IsLiteral && !isParameterOfConstructor && field.FieldType.IsValueType
            select $"{type.Name}.{field.Name}";

        Assert.AreEqual("", string.Join(", ", unsafeFields));
    }

    [TestMethod]
    [DataRow("Water")]
    [DataRow("R410A")]
    [DataRow("IF97::Water")]
    [DataRow("R454C.mix")]
    [DataRow("Ammonia[0.6]&Water[0.4]")]
    [DataRow("GERG2008::Methane[0.9]&Ethane[0.1]")]
    [DataRow("SRK::n-Propane")]
    [DataRow("PR::Methane[0.5]&n-Butane[0.5]")]
    [DataRow("PCSAFT::PROPANE")]
    [DataRow("INCOMP::MEG-20%")]
    public void Many_threads_get_the_same_numbers_as_one(string fluid)
    {
        (double Temperature, double Pressure)[] conditions =
            [.. Enumerable.Range(0, 12).Select(i => (285.0 + 7 * (i % 4), 1e5 * Math.Pow(3, i / 4)))];
        FluidModel alone = NewModel(fluid);
        string[] expected = [.. conditions.Select(condition => Describe(StateAt(alone, condition)))];

        FluidModel shared = NewModel(fluid);
        FluidState[] states = [.. conditions.Select(condition => StateAt(shared, condition))];
        FluidModel unused = NewModel(fluid);

        RunTogether(thread =>
        {
            for (int k = 0; k < conditions.Length; k++)
            {
                int i = (k + thread / 2) % conditions.Length;
                Assert.AreEqual(expected[i], Describe(StateAt(unused, conditions[i])), $"New model, {conditions[i]}");
                Assert.AreEqual(expected[i], Describe(states[i]), $"Same state, {conditions[i]}");
            }
        });
    }

    [TestMethod]
    [DoNotParallelize] // The fluids are added for the whole process.
    public void Fluids_that_are_added_at_the_same_time_are_all_there()
    {
        const int FluidsPerThread = 5;
        string argon = Fluid.DataFileOf("Argon");
        double expected = CoolProp.PropsSI("D", "T", 300, "P", 1e5, "Argon");

        RunTogether(thread =>
        {
            for (int i = 0; i < FluidsPerThread; i++)
            {
                CoolProp.AddFluids(Renamed(argon, NameOf(thread, i)));
            }
        });

        for (int thread = 0; thread < Threads; thread++)
        {
            for (int i = 0; i < FluidsPerThread; i++)
            {
                Assert.AreEqual(expected, CoolProp.PropsSI("D", "T", 300, "P", 1e5, NameOf(thread, i)));
            }
        }

        static string NameOf(int thread, int i) => $"ArgonOfThread{thread}Number{i}";
    }

    /// <summary>A model that nobody has used yet. Without a configuration, the same one could be returned again.</summary>
    private static FluidModel NewModel(string fluid) => Fluid.Load(fluid, new Configuration());

    private static FluidState StateAt(FluidModel model, (double Temperature, double Pressure) condition) =>
        model.StateAt(Property.Temperature, condition.Temperature, Property.Pressure, condition.Pressure);

    /// <summary>All properties of a state with every digit, or the reason why there is none.</summary>
    private static string Describe(FluidState state)
    {
        return string.Join('\n', Enum.GetValues<Property>().Select(property => $"{property}: {ValueOf(property)}"));

        string ValueOf(Property property)
        {
            try
            {
                return state[property].ToString("R");
            }
            catch (FluidPropertyException problem)
            {
                return problem.Message;
            }
        }
    }

    private static string Renamed(string fluidFile, string name)
    {
        JsonNode file = JsonNode.Parse(fluidFile)!;
        JsonNode information = file["INFO"]!;
        information["NAME"] = name;
        information["CAS"] = name;
        information["ALIASES"] = new JsonArray();
        information["REFPROP_NAME"] = "N/A";
        return file.ToJsonString();
    }

    /// <summary>Lets all threads begin at the same moment, which a <see cref="Parallel"/> loop does not.</summary>
    private static void RunTogether(Action<int> work)
    {
        using var start = new Barrier(Threads);
        var failures = new ConcurrentQueue<Exception>();
        Thread[] threads = [.. Enumerable.Range(0, Threads).Select(number => new Thread(() =>
        {
            start.SignalAndWait();
            try
            {
                work(number);
            }
            catch (Exception failure)
            {
                failures.Enqueue(failure);
            }
        }))];
        Array.ForEach(threads, thread => thread.Start());
        Array.ForEach(threads, thread => thread.Join());
        if (!failures.IsEmpty)
        {
            throw new AggregateException(failures);
        }
    }
}
