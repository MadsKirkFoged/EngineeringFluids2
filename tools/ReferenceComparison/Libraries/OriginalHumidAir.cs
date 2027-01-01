using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace ReferenceComparison.Libraries;

/// <summary>The function for humid air in the DLL of CoolProp 8.1.0.</summary>
/// <remarks>
/// Some searches never end, see 06-10.3. So each call runs in a helper thread, which is given up after some time. The
/// original keeps its state per thread, so a new thread works while the old one is still busy.
/// </remarks>
internal static class OriginalHumidAir
{
    private const string Endless = "The search does not end, or it was not started because others did not end.";

    /// <summary>
    /// A lost thread keeps a processor busy until the program ends. After this number no more risk is taken.
    /// </summary>
    private const int MostLostThreads = 3;

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(5);
    private static Worker s_worker = new();
    private static int s_lostThreads;

    public static Answer Ask(Question question, double pressure)
    {
        if (s_lostThreads >= MostLostThreads && MayBeEndless(question))
        {
            return Answer.Refused(Endless);
        }

        if (s_worker.TryRun(question, pressure, s_patience) is not { } value)
        {
            s_lostThreads++;
            s_worker = new Worker();
            return Answer.Refused(Endless);
        }

        return double.IsFinite(value)
            ? Answer.Of(value)
            : Answer.Refused(OriginalCoolProp.GlobalInformation("errstring"));
    }

    /// <summary>Whether there is no answer because the search does not end.</summary>
    public static bool IsEndless(Answer answer) => answer.Message == Endless;

    private static bool MayBeEndless(Question question) =>
        question.Output == "W" && question.Inputs.Has("T") && (question.Inputs.Has("S") || question.Inputs.Has("Sha"));

    [DllImport("CoolProp", CharSet = CharSet.Ansi)]
    private static extern double HAPropsSI(
        string output, string name1, double value1, string name2, double value2, string name3, double value3);

    /// <summary>A thread that waits for questions.</summary>
    [SuppressMessage(
        "Design",
        "CA1001:Types that own disposable fields should be disposable",
        Justification = "The thread never ends, so nobody could tell when the worker is no longer needed.")]
    private sealed class Worker
    {
        private readonly SemaphoreSlim _asked = new(0);
        private readonly SemaphoreSlim _answered = new(0);
        private Question? _question;
        private double _pressure;
        private double _value;

        public Worker() => new Thread(Work) { IsBackground = true }.Start();

        /// <summary>Returns null when the patience was not enough.</summary>
        public double? TryRun(Question question, double pressure, TimeSpan patience)
        {
            (_question, _pressure) = (question, pressure);
            _asked.Release();
            return _answered.Wait(patience) ? _value : null;
        }

        private void Work()
        {
            while (true)
            {
                _asked.Wait();
                Inputs inputs = _question!.Inputs;
                _value = HAPropsSI(
                    _question.Output, inputs.Name1, inputs.Value1, inputs.Name2, inputs.Value2, "P", _pressure);
                _answered.Release();
            }
        }
    }
}
