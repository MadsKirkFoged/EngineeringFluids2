using System.Diagnostics;

namespace ReferenceComparison.Libraries;

/// <summary>Passes questions on and measures how long the answers take.</summary>
internal sealed class TimedLibrary(ILibrary inner) : ILibrary
{
    public TimeSpan Total { get; private set; }

    public long Calls { get; private set; }

    public TimeSpan Slowest { get; private set; }

    public Question? SlowestQuestion { get; private set; }

    public Answer Ask(Question question)
    {
        long start = Stopwatch.GetTimestamp();
        Answer answer = inner.Ask(question);
        TimeSpan elapsed = Stopwatch.GetElapsedTime(start);

        Total += elapsed;
        Calls++;
        if (elapsed > Slowest)
        {
            Slowest = elapsed;
            SlowestQuestion = question;
        }

        return answer;
    }
}
