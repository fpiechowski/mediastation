using System;
using System.Threading;

namespace MediaStation.App.Platform.Audio;

/// <summary>
/// The handoff of the last chance (AD-5) between a dying process and the <c>audio-router</c> thread: the caller asks for "unmute everything" and waits at most a timeout,
/// the thread answers from its own loop, so the engine is never touched from another thread. One request at a time; once the thread has ended, <see cref="Close"/>
/// releases a caller that waits and answers every later one at once, so a crash never waits for a thread that is gone. No Win32, so tests run it as it is.
/// </summary>
internal sealed class UnmuteAllHandoff
{
    private Request? _pending;
    private volatile bool _closed;

    /// <summary>
    /// Stores the request, calls <paramref name="wake"/> to get the thread to its loop and waits at most <paramref name="timeout"/> for the answer.
    /// <c>false</c> when the handoff is closed, another request is waiting, the thread did not answer in time or its unmuting did not finish. Never throws.
    /// </summary>
    public bool Ask(TimeSpan timeout, global::System.Action wake)
    {
        ArgumentNullException.ThrowIfNull(wake);

        try
        {
            if (_closed)
            {
                return false;
            }

            var request = new Request();
            if (Interlocked.CompareExchange(ref _pending, request, null) is not null)
            {
                return false;
            }

            // The thread may have been closed between the check and the store: nobody would answer, and Close sets the flag before it looks for a request.
            if (_closed)
            {
                Interlocked.Exchange(ref _pending, null)?.Complete(static () => false);
                return false;
            }

            wake();
            return request.Done.Wait(timeout) && request.Result;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }

    /// <summary>The thread's side: answers the waiting request, if any, with what <paramref name="unmuteAll"/> says. Returns whether there was one.</summary>
    public bool Serve(Func<bool> unmuteAll)
    {
        ArgumentNullException.ThrowIfNull(unmuteAll);

        if (Interlocked.Exchange(ref _pending, null) is not { } request)
        {
            return false;
        }

        request.Complete(unmuteAll);
        return true;
    }

    /// <summary>The thread has ended: the request that waits is answered <c>false</c>, and so is every later one.</summary>
    public void Close()
    {
        _closed = true;
        Interlocked.Exchange(ref _pending, null)?.Complete(static () => false);
    }

    private sealed class Request
    {
        public ManualResetEventSlim Done { get; } = new(initialState: false);

        public bool Result { get; private set; }

        public void Complete(Func<bool> unmuteAll)
        {
            try
            {
                Result = unmuteAll();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Result = false;
            }
            finally
            {
                Done.Set();
            }
        }
    }
}
