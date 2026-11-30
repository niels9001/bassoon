using System.Runtime.CompilerServices;

namespace Bassoon;

/// <summary>
/// Counts background work that changes what the window shows, such as image decodes and
/// shadow passes. A capture waits until the count is zero, so it never records a half-built
/// frame.
/// </summary>
internal static class FidelityGate
{
    private static readonly Lock s_holdersGate = new();
    private static readonly HashSet<Token> s_holders = [];
    private static int s_pending;

    public static bool IsIdle => Volatile.Read(ref s_pending) == 0;

    /// <summary>
    /// Marks one piece of work as started. Dispose the result when it finishes. The caller's
    /// source line names the work if a capture times out waiting for it.
    /// </summary>
    public static IDisposable Begin([CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        var token = new Token($"{System.IO.Path.GetFileName(file)}:{line}");
        lock (s_holdersGate)
        {
            s_holders.Add(token);
        }

        Interlocked.Increment(ref s_pending);
        return token;
    }

    /// <summary>
    /// Waits until no work is pending. The count must read zero twice, a frame apart, because
    /// finished work often hands its result to a render that starts more work. On a timeout the
    /// work still pending is listed on stderr, so a slow capture says what it waited for.
    /// </summary>
    public static async Task<bool> WaitIdleAsync(TimeSpan timeout)
    {
        var deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        var idleReads = 0;
        while (Environment.TickCount64 < deadline)
        {
            idleReads = IsIdle ? idleReads + 1 : 0;
            if (idleReads >= 2)
            {
                return true;
            }

            await Task.Delay(32);
        }

        if (IsIdle)
        {
            return true;
        }

        Console.Error.WriteLine($"capture: still busy after {timeout.TotalSeconds:0.#} s: {Describe()}");
        return false;
    }

    /// <summary>The work still pending, by the source line that started it.</summary>
    private static string Describe()
    {
        lock (s_holdersGate)
        {
            return string.Join(", ", s_holders
                .GroupBy(token => token.Holder)
                .Select(group => group.Count() > 1 ? $"{group.Key} x{group.Count()}" : group.Key));
        }
    }

    private sealed class Token(string holder) : IDisposable
    {
        private int _disposed;

        public string Holder { get; } = holder;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                lock (s_holdersGate)
                {
                    s_holders.Remove(this);
                }

                Interlocked.Decrement(ref s_pending);
            }
        }
    }
}