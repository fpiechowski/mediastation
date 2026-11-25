using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using MediaStation.App.Platform.Input;
using MediaStation.App.Platform.Window;
using MediaStation.App.Shell;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using MediaStation.Core.Tests;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 8.7 (AD-8, AD-9; DW-10, DW-221): the <c>foreground</c> text route on the real system, with a real Notepad. The test starts Notepad itself
/// (<c>Process.Start</c>), finds its window by enumerating windows (Notepad of Windows 11 is a packaged app, so the started process is not the window's owner),
/// puts it in the foreground, types through the real <see cref="ForegroundTextSink"/> (<c>SendInput</c> Unicode and <c>VK_BACK</c>) and reads the control back
/// with <c>WM_GETTEXT</c>. A <c>WH_KEYBOARD_LL</c> hook of this process feeds the real <see cref="InputPolicy"/> with every key it sees, the same decision as in
/// the <c>InputHub</c>, and the test asserts that the injected events reached the hook with the marker and gave no Action. The test types only into a document
/// of its own: Notepad is started on an empty file the test created, and every key is sent only while that file is the active tab and the window is in the
/// foreground. Notepad of Windows 11 restores the tabs of the person's last session into the new window and, without a file, makes one of them the active tab
/// (measured on UM760, review of ticket 8.7), so a plain start would type into a person's document. The test erases what it typed, closes only its own tab
/// (UI Automation), then the window it opened (<c>WM_CLOSE</c>, which keeps the restored tabs as they were; no <c>taskkill</c>), and deletes its file. The
/// foreign-window case puts a window of the test over the target and sends nothing anywhere (DW-221).
/// </summary>
/// <remarks>
/// The keys are sent one call at a time and each is waited for, as the keyboard does when a person presses its keys: Notepad (a WinUI window) reads the character
/// of a Unicode packet when it translates the message, not when the message is queued, so several separate calls queued faster than it translates them all
/// come out as the last character (measured on UM760, ticket 8.7). One call with several characters, such as a surrogate pair, is not affected. The sink keeps
/// the least gap between two sends for that (<see cref="InputInjectionQueue.DefaultMinGap"/>, DW-247), and the burst case queues keys with no wait at all.
/// </remarks>
[Collection("ForegroundHarness")]
public class ForegroundTextSinkNotepadTests
{
    private const string Polish = "ąćęłńóśźż";

    /// <summary>Virtual-key codes the test policy maps: the Backspace of "Usuń" (<c>Back</c>) and the key of a Unicode packet (<c>Ok</c>).</summary>
    private const int VkBack = 0x08;

    private const int VkPacket = 0xE7;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    /// <summary>The pause after a key shows in the control, before the next one: far below the gap between two presses of a person.</summary>
    private static readonly TimeSpan KeyPause = TimeSpan.FromMilliseconds(30);

    [Fact]
    public void Polish_letters_a_space_and_one_erase_land_in_a_real_notepad_and_the_hook_gives_no_action()
    {
        SkipWithoutDesktop();

        var log = new RecordingLog();
        var policy = NewPolicy();
        AssertPolicyDistinguishesTheMarker();

        using var notepad = NotepadWindow.Open();
        using var hook = new KeyHookProbe(policy);
        using var sink = NewSink(log);
        var baseline = notepad.Text();
        try
        {
            // One call per key, as the panel does: nine letters, a space, a letter, then "Usuń" for that letter.
            foreach (var letter in Polish)
            {
                Step(notepad, () => sink.TypeText(notepad.Hwnd, letter.ToString()), delta: 1);
            }

            Step(notepad, () => sink.TypeText(notepad.Hwnd, " "), delta: 1);
            Step(notepad, () => sink.TypeText(notepad.Hwnd, "k"), delta: 1);
            Step(notepad, () => sink.EraseBackward(notepad.Hwnd), delta: -1);

            const int calls = 9 + 1 + 1 + 1;
            Assert.True(WaitFor(() => log.Entries.Count >= calls), $"the sink logged {log.Entries.Count} of {calls} entries: {Describe(log)}");
            var expected = Polish + " ";
            Assert.True(WaitFor(() => Appended(notepad.Text(), baseline, expected)), $"Notepad holds '{notepad.Text()}', baseline '{baseline}'");

            // Every call is one info without the text: the operation only.
            Assert.All(log.Entries, entry =>
            {
                Assert.Equal(LogLevel.Info, entry.Level);
                Assert.Equal("foregroundTextSent", entry.Msg);
                Assert.Equal(["op"], entry.Data!.Keys);
            });
            Assert.Equal(calls - 1, log.Entries.Count(entry => (string)entry.Data!["op"]! == "type"));
            Assert.Equal(1, log.Entries.Count(entry => (string)entry.Data!["op"]! == "erase"));
            Assert.DoesNotContain(log.Entries, entry => entry.Data!.Values.OfType<string>().Any(value => value.Any(c => (Polish + "k").Contains(c))));

            // The hook saw the injected events, every one with the marker, and none of them became an Action.
            const int events = ((calls - 1) * 2) + 2;
            Assert.True(WaitFor(() => hook.Marked().Count >= events), $"the hook saw {hook.Marked().Count} of {events} marked events");
            var marked = hook.Marked();
            Assert.Equal(events, marked.Count);
            Assert.All(marked, seen =>
            {
                Assert.True(seen.Injected);
                Assert.Equal(InjectionMarker.MediaStation, seen.ExtraInfo);
                Assert.Equal(0, seen.Actions);
            });
            Assert.Equal((calls - 1) * 2, marked.Count(seen => seen.VirtualKey == VkPacket));
            Assert.Equal(2, marked.Count(seen => seen.VirtualKey == VkBack));
        }
        finally
        {
            RestoreBaseline(sink, notepad, baseline);
        }
    }

    [Fact]
    public void A_surrogate_pair_is_typed_by_one_call_into_a_real_notepad()
    {
        SkipWithoutDesktop();

        var log = new RecordingLog();
        var pair = char.ConvertFromUtf32(0x1F600);

        using var notepad = NotepadWindow.Open();
        using var sink = NewSink(log);
        var baseline = notepad.Text();
        try
        {
            Step(notepad, () => sink.TypeText(notepad.Hwnd, pair), delta: 2);

            Assert.True(WaitFor(() => Appended(notepad.Text(), baseline, pair)), $"Notepad holds '{notepad.Text()}', baseline '{baseline}'");
        }
        finally
        {
            RestoreBaseline(sink, notepad, baseline);
        }
    }

    /// <summary>
    /// DW-247 (review of ticket 8.7): keys queued faster than Notepad translates them (a backlog behind a stalled sink, or a burst of panel Actions) reach the
    /// control in the order of calls, because the sink keeps the least gap between two sends.
    /// </summary>
    [Fact]
    public void A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order()
    {
        SkipWithoutDesktop();

        var log = new RecordingLog();

        using var notepad = NotepadWindow.Open();
        using var sink = NewSink(log);
        var baseline = notepad.Text();
        try
        {
            notepad.AssertOwnDocumentIsActive();
            var sinceForeground = notepad.SinceForeground;
            Burst(sink, notepad.Hwnd);

            // DW-301 (ticket 10.8): a failure names what the control holds (only the text this test typed into its own document), the log of the sink and the time
            // from the foreground to the first call, so the next failure is a measurement and not a length.
            var logged = WaitFor(() => log.Entries.Count >= 5);
            Assert.True(logged, logged ? string.Empty : $"the sink logged {log.Entries.Count} of 5 entries: {Describe(log)}; {FailureContext(notepad, baseline, sinceForeground)}");
            // A drop is named apart from an order failure: a foregroundMismatch drop is the foreground lost after the take (DW-310), not the order of SendInput.
            var drops = log.Entries.Count(entry => entry.Msg == "textInsertDropped");
            Assert.True(drops == 0, drops == 0 ? string.Empty : $"the sink dropped {drops} of 5 entries (foregroundMismatch: the foreground was lost after the take, DW-310): {Describe(log)}; {FailureContext(notepad, baseline, sinceForeground)}");
            Assert.All(log.Entries, entry => Assert.Equal("foregroundTextSent", entry.Msg));
            var inOrder = WaitFor(() => Appended(notepad.Text(), baseline, "acź"));
            Assert.True(inOrder, inOrder ? string.Empty : $"Notepad does not hold the burst in order; {FailureContext(notepad, baseline, sinceForeground)}; the sink logged: {Describe(log)}");
        }
        finally
        {
            RestoreBaseline(sink, notepad, baseline);
        }
    }

    /// <summary>DW-301 (review of ticket 10.8): the rule of the Alt tap of the take, with no desktop: never the first attempt, at most three taps, never at a Notepad.</summary>
    [Theory]
    [InlineData(0, 0, false, false)]
    [InlineData(1, 0, false, true)]
    [InlineData(3, 2, false, true)]
    [InlineData(4, 3, false, false)]
    [InlineData(50, 3, false, false)]
    [InlineData(10, 0, false, true)]
    [InlineData(1, 0, true, false)]
    [InlineData(2, 1, true, false)]
    public void The_alt_tap_of_the_take_is_bounded_and_never_goes_to_a_notepad(int attempt, int tapsSoFar, bool foregroundIsNotepad, bool expected) =>
        Assert.Equal(expected, ForegroundHelper.ShouldTapAlt(attempt, tapsSoFar, foregroundIsNotepad));

    /// <summary>DW-301 (review of ticket 10.8): the classes of the opt-in measurement, with no desktop; <c>wrongOrder</c> is only what no other class explains.</summary>
    [Theory]
    [InlineData(true, false, true, 5, 0, 0, true, true, "ok")]
    [InlineData(true, false, true, 3, 2, 0, true, true, "foregroundLost")]
    [InlineData(false, false, true, 0, 5, 0, true, true, "foregroundLost")]
    [InlineData(false, false, true, 3, 1, 1, true, true, "foregroundLost")]
    [InlineData(false, false, true, 4, 0, 1, true, true, "sendFailed")]
    [InlineData(false, false, false, 3, 0, 0, true, true, "sinkIncomplete")]
    [InlineData(true, false, true, 4, 0, 0, true, true, "sinkIncomplete")]
    [InlineData(false, true, true, 5, 0, 0, true, true, "slowArrival")]
    [InlineData(false, false, true, 5, 0, 0, false, true, "ownTabLost")]
    [InlineData(false, false, true, 5, 0, 0, true, false, "foregroundLostAfterSend")]
    [InlineData(false, false, true, 5, 0, 0, true, true, "wrongOrder")]
    public void A_burst_of_the_measurement_is_classed_wrong_order_only_when_nothing_else_explains_it(
        bool arrived, bool arrivedLate, bool logged, int sent, int mismatch, int failed, bool ownActive, bool stillForeground, string expected) =>
        Assert.Equal(expected, ClassifyBurst(new BurstObservation(arrived, arrivedLate, logged, sent, mismatch, failed, ownActive, stillForeground)));

    /// <summary>The burst of the subject test: five calls, none of them waits for the one before.</summary>
    private static void Burst(SinkOnQueue sink, long hwnd)
    {
        sink.TypeText(hwnd, "a");
        sink.TypeText(hwnd, "ł");
        sink.EraseBackward(hwnd);
        sink.TypeText(hwnd, "c");
        sink.TypeText(hwnd, "ź");
    }

    /// <summary>What a failed burst reports: the text of the own document (the active tab is the test's, or the text is empty and says so), the baseline length and the time since the foreground.</summary>
    private static string FailureContext(NotepadWindow notepad, string baseline, TimeSpan sinceForegroundAtFirstCall)
    {
        try
        {
            var active = notepad.IsOwnDocumentActive();
            var text = notepad.Text();
            return $"own document active: {active}, text '{text}' ({text.Length} characters, baseline {baseline.Length}), " +
                $"{sinceForegroundAtFirstCall.TotalMilliseconds:F0} ms from the foreground to the first call, Notepad {notepad.Version}";
        }
        catch (Exception ex) when (ex is InvalidOperationException or global::System.ComponentModel.Win32Exception or ArgumentException)
        {
            return $"the state of the window could not be read ({ex.GetType().Name})";
        }
    }

    // ── DW-301 (ticket 10.8): the opt-in measurement ─────────────────────────

    /// <summary>
    /// The measurement of ticket 10.8 (DW-301): skipped unless <c>MEDIASTATION_DW301_RUNS</c> is set. It repeats the burst of the subject test on this rig,
    /// one fresh Notepad window per run, and appends one JSON line per run to <c>MEDIASTATION_DW301_OUT</c>. Conditions (all optional): <c>MEDIASTATION_DW301_GAP_MS</c>
    /// (the sink's least gap, 10), <c>MEDIASTATION_DW301_HOOK</c> (1: a <c>WH_KEYBOARD_LL</c> hook as the <c>InputHub</c> has it), <c>MEDIASTATION_DW301_WARMUP</c>
    /// (1: one key typed and erased, waiting for each, before the burst), <c>MEDIASTATION_DW301_SETTLE_MS</c> (the wait after the foreground, 500) and
    /// <c>MEDIASTATION_DW301_SECOND_THREAD</c> (1: a second thread sends <c>KeyInjector.TrySendKey(VK_SHIFT)</c> during the burst, the model of DW-251).
    /// Run it with the filter of this method only; it changes nothing of the regular run beyond one skipped test.
    /// </summary>
    [Fact]
    public void Dw301_burst_measurement_opt_in()
    {
        var runsText = Environment.GetEnvironmentVariable("MEDIASTATION_DW301_RUNS");
        if (string.IsNullOrWhiteSpace(runsText))
        {
            Assert.Skip("The DW-301 measurement runs only with MEDIASTATION_DW301_RUNS set.");
        }

        SkipWithoutDesktop();

        Assert.True(
            int.TryParse(runsText, global::System.Globalization.NumberStyles.Integer, global::System.Globalization.CultureInfo.InvariantCulture, out var runs) && runs >= 1,
            "MEDIASTATION_DW301_RUNS must be a whole number of at least 1");
        var outFile = Environment.GetEnvironmentVariable("MEDIASTATION_DW301_OUT");
        Assert.False(string.IsNullOrEmpty(outFile), "MEDIASTATION_DW301_OUT must name the file the measurement writes to");
        outFile = global::System.IO.Path.GetFullPath(outFile!);
        global::System.IO.Directory.CreateDirectory(global::System.IO.Path.GetDirectoryName(outFile)!);
        var gap = TimeSpan.FromMilliseconds(Math.Max(0, EnvInt("MEDIASTATION_DW301_GAP_MS", 10)));
        var withHook = EnvInt("MEDIASTATION_DW301_HOOK", 0) == 1;
        var warmup = EnvInt("MEDIASTATION_DW301_WARMUP", 0) == 1;
        var settle = TimeSpan.FromMilliseconds(Math.Max(0, EnvInt("MEDIASTATION_DW301_SETTLE_MS", 500)));
        var secondThread = EnvInt("MEDIASTATION_DW301_SECOND_THREAD", 0) == 1;
        var cell = Environment.GetEnvironmentVariable("MEDIASTATION_DW301_CELL") ?? string.Empty;

        for (var run = 1; run <= runs; run++)
        {
            var record = MeasureOneBurst(gap, withHook, warmup, settle, secondThread);
            record["cell"] = cell;
            record["run"] = run;
            record["gapMs"] = gap.TotalMilliseconds;
            record["hook"] = withHook;
            record["warmup"] = warmup;
            record["settleMs"] = settle.TotalMilliseconds;
            record["secondThread"] = secondThread;
            var line = global::System.Text.Json.JsonSerializer.Serialize(record);
            global::System.IO.File.AppendAllText(outFile, line + Environment.NewLine);

            // A second thread that did not stop would tap Shift into the next runs: the cell stops here instead of measuring with it.
            Assert.False(record.TryGetValue("secondJoined", out var joined) && joined is false, $"run {run}: the second SendInput thread did not stop within 2 s, so the cell stops");
        }
    }

    private static int EnvInt(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), global::System.Globalization.NumberStyles.Integer, global::System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : fallback;

    /// <summary>What one burst of the measurement saw, the input of <see cref="ClassifyBurst"/>.</summary>
    internal readonly record struct BurstObservation(bool Arrived, bool ArrivedLate, bool Logged, int Sent, int Mismatch, int Failed, bool OwnActive, bool StillForeground);

    /// <summary>
    /// The class of one burst (DW-301), in this order: a drop wins over the text, so a drop the text hides is never <c>ok</c> (<c>foregroundLost</c> for
    /// <c>foregroundMismatch</c>, <c>sendFailed</c> for any other reason); fewer than five sent entries is <c>sinkIncomplete</c>; the burst in order within 3 s is
    /// <c>ok</c>, within 10 s <c>slowArrival</c>; the own tab no longer active is <c>ownTabLost</c>; Notepad no longer the foreground is
    /// <c>foregroundLostAfterSend</c>; only what is left, five sent entries, no drop, the own tab active and Notepad still the foreground, is <c>wrongOrder</c>.
    /// </summary>
    internal static string ClassifyBurst(BurstObservation seen) =>
        seen.Mismatch > 0 ? "foregroundLost"
        : seen.Failed > 0 ? "sendFailed"
        : !seen.Logged || seen.Sent < 5 ? "sinkIncomplete"
        : seen.Arrived ? "ok"
        : seen.ArrivedLate ? "slowArrival"
        : !seen.OwnActive ? "ownTabLost"
        : !seen.StillForeground ? "foregroundLostAfterSend"
        : "wrongOrder";

    /// <summary>One run: a fresh window, the burst, and the class of the outcome (<see cref="ClassifyBurst"/>), or, when the window could not be prepared, <c>foregroundTakeFailed</c> (Notepad could not be put in the foreground before the burst), <c>ownTabNotActive</c> or <c>noWindow</c>.</summary>
    private static Dictionary<string, object?> MeasureOneBurst(TimeSpan gap, bool withHook, bool warmup, TimeSpan settle, bool secondThread)
    {
        var record = new Dictionary<string, object?>();
        var log = new RecordingLog();
        NotepadWindow notepad;
        try
        {
            notepad = NotepadWindow.Open(settle);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            record["class"] = ex.Message.Contains("could not be put in the foreground", StringComparison.OrdinalIgnoreCase) ? "foregroundTakeFailed"
                : ex.Message.Contains("is not the document of the test", StringComparison.OrdinalIgnoreCase) ? "ownTabNotActive"
                : "noWindow";
            record["ok"] = false;
            record["error"] = ex.Message;
            return record;
        }

        KeyHookProbe? hook = null;
        SinkOnQueue? sink = null;
        try
        {
            hook = withHook ? new KeyHookProbe(NewPolicy()) : null;
            sink = NewSink(log, gap);
            var baseline = notepad.Text();
            try
            {
                if (warmup)
                {
                    Step(notepad, () => sink.TypeText(notepad.Hwnd, "w"), delta: 1);
                    Step(notepad, () => sink.EraseBackward(notepad.Hwnd), delta: -1);
                }

                var before = log.Entries.Count;
                notepad.AssertOwnDocumentIsActive();
                var sinceForeground = notepad.SinceForeground;
                var stopSecond = new ManualResetEventSlim();
                Thread? second = null;
                var secondSent = 0;
                if (secondThread)
                {
                    second = new Thread(() =>
                    {
                        while (!stopSecond.IsSet)
                        {
                            if (KeyInjector.TrySendKey(0x10))
                            {
                                Interlocked.Increment(ref secondSent);
                            }

                            Thread.Sleep(3);
                        }
                    }) { IsBackground = true, Name = "dw301-second-sendinput" };
                    second.Start();
                }

                var watch = Stopwatch.StartNew();
                bool logged;
                TimeSpan loggedAt;
                bool arrived;
                TimeSpan arrivedAt;
                var secondJoined = true;
                try
                {
                    Burst(sink, notepad.Hwnd);
                    logged = WaitFor(() => log.Entries.Count >= before + 5, timeout: TimeSpan.FromSeconds(5));
                    loggedAt = watch.Elapsed;
                    arrived = WaitFor(() => Appended(notepad.Text(), baseline, "acź"), timeout: TimeSpan.FromSeconds(3));
                    arrivedAt = watch.Elapsed;
                }
                finally
                {
                    stopSecond.Set();
                    secondJoined = second?.Join(TimeSpan.FromSeconds(2)) ?? true;
                }

                // The state right after the wait, before any longer wait can change it: the own tab and the foreground.
                var ownActive = notepad.IsOwnDocumentActive();
                var stillForeground = Win32ForegroundTarget.IsForeground(notepad.Hwnd);
                var arrivedLate = !arrived && WaitFor(() => Appended(notepad.Text(), baseline, "acź"), timeout: TimeSpan.FromSeconds(7));
                var entries = log.Entries.Skip(before).ToArray();
                string Reason(LogEntry entry) => entry.Data is { } data && data.TryGetValue("reason", out var reason) ? reason?.ToString() ?? "?" : "?";
                string Op(LogEntry entry) => entry.Data is { } data && data.TryGetValue("op", out var op) ? op?.ToString() ?? "?" : "?";
                var sent = entries.Count(entry => entry.Msg == "foregroundTextSent");
                var mismatch = entries.Count(entry => entry.Msg == "textInsertDropped" && Reason(entry) == ForegroundTextSink.ForegroundMismatch);
                var failed = entries.Count(entry => entry.Msg == "textInsertDropped" && Reason(entry) != ForegroundTextSink.ForegroundMismatch);
                var outcome = ClassifyBurst(new BurstObservation(arrived, arrivedLate, logged, sent, mismatch, failed, ownActive, stillForeground));
                record["ok"] = outcome == "ok";
                record["class"] = outcome;
                record["text"] = notepad.Text();
                record["ownActive"] = ownActive;
                record["stillForeground"] = stillForeground;
                record["secondJoined"] = secondJoined;
                record["logged"] = logged;
                record["entries"] = string.Join(",", entries.Select(entry => entry.Msg == "foregroundTextSent" ? "s:" + Op(entry) : "d:" + Reason(entry)));
                record["foregroundToFirstCallMs"] = Math.Round(sinceForeground.TotalMilliseconds);
                record["loggedMs"] = Math.Round(loggedAt.TotalMilliseconds);
                record["arrivedMs"] = Math.Round(arrivedAt.TotalMilliseconds);
                record["secondSent"] = secondSent;
            }
            finally
            {
                try
                {
                    RestoreBaseline(sink, notepad, baseline);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    // The result of the burst is already recorded: a failed clean-up is a note of its own, never the result.
                    record["cleanupError"] = ex.Message;
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            record["ok"] = false;
            record["class"] = "error";
            record["error"] = ex.Message;
        }
        finally
        {
            record["notepad"] = notepad.Version;
            sink?.Dispose();
            hook?.Dispose();
            notepad.Dispose();
        }

        return record;
    }

    [Fact]
    public void The_foreground_gate_accepts_a_child_of_the_target_and_rejects_zero_and_a_closed_window()
    {
        SkipWithoutDesktop();

        var notepad = NotepadWindow.Open();
        try
        {
            var top = notepad.Hwnd;
            var edit = notepad.EditHwnd;
            Assert.NotEqual(top, edit);

            // The handle of the target may be the text control: its top-level parent is the foreground window, so it counts as the target.
            Assert.True(Win32ForegroundTarget.IsForeground(top), "the top-level window of Notepad is not the foreground");
            Assert.True(Win32ForegroundTarget.IsForeground(edit), "the text control of Notepad is not taken for the foreground window");
            Assert.False(Win32ForegroundTarget.IsForeground(0));

            // The owner the keyboard keeps from the moment of the show (DW-250): a real window has one (its process and thread), a zero handle none.
            var owner = Win32ForegroundTarget.OwnerOf(top);
            Assert.NotEqual(0, owner);
            Assert.Equal(notepad.ProcessId, owner >> 32);
            Assert.NotEqual(Environment.ProcessId, owner >> 32);
            // The text control may live on another thread of the same process (a WinUI island), so only the process is shared; the port compares a handle with itself over time.
            Assert.Equal(owner >> 32, Win32ForegroundTarget.OwnerOf(edit) >> 32);
            Assert.Equal(Win32ForegroundTarget.OwnerOf(edit), Win32ForegroundTarget.OwnerOf(edit));
            Assert.Equal(0, Win32ForegroundTarget.OwnerOf(0));

            // Only the tab and the window this test opened are closed; nothing was typed, so neither asks to save.
            notepad.Dispose();
            Assert.True(WaitFor(() => !PInvoke.IsWindow(new HWND((nint)top)), timeout: TimeSpan.FromSeconds(5)), "the Notepad window of the test did not close");
            Assert.False(Win32ForegroundTarget.IsForeground(top));
            Assert.False(Win32ForegroundTarget.IsForeground(edit));
            Assert.Equal(0, Win32ForegroundTarget.OwnerOf(top));
        }
        finally
        {
            notepad.Dispose();
        }
    }

    [Fact]
    public void A_foreign_window_in_the_foreground_gets_nothing_and_neither_does_the_target()
    {
        SkipWithoutDesktop();

        var log = new RecordingLog();
        var policy = NewPolicy();

        using var notepad = NotepadWindow.Open();
        using var hook = new KeyHookProbe(policy);
        using var sink = NewSink(log);
        var baseline = notepad.Text();

        StaThread.Run(() =>
        {
            var box = new TextBox { Width = 300, Height = 40, AcceptsReturn = false };
            var foreign = new Window
            {
                Title = "MediaStation test: foreign window",
                Width = 400,
                Height = 120,
                Content = box,
                Topmost = true,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
            };
            foreign.Show();
            try
            {
                var foreignHwnd = new WindowInteropHelper(foreign).Handle;
                Assert.True(
                    ForegroundHelper.Take(foreignHwnd, () => Pump(foreign)),
                    "the window of the test could not be put in the foreground");
                box.Focus();
                Pump(foreign);

                sink.TypeText(notepad.Hwnd, "ś");
                sink.EraseBackward(notepad.Hwnd);
                sink.TypeText(notepad.Hwnd, " ");

                Assert.True(WaitFor(() => log.Entries.Count >= 3, () => Pump(foreign)), $"the sink logged {log.Entries.Count} of 3 entries: {Describe(log)}");

                // Nothing was sent: nothing in the foreign window, nothing in the target, nothing at the hook.
                Pump(foreign);
                Thread.Sleep(300);
                Pump(foreign);
                Assert.Equal(string.Empty, box.Text);
                Assert.Equal(baseline, notepad.Text());
                Assert.Empty(hook.Marked());
                Assert.All(log.Entries, entry =>
                {
                    Assert.Equal(LogLevel.Warn, entry.Level);
                    Assert.Equal("textInsertDropped", entry.Msg);
                    Assert.Equal(["reason"], entry.Data!.Keys);
                    Assert.Equal(ForegroundTextSink.ForegroundMismatch, entry.Data["reason"]);
                });
            }
            finally
            {
                foreign.Close();
            }
        });
    }

    /// <summary>
    /// Ticket 11.7 (DW-250, AD-9): the real <see cref="WindowOskPort"/> over a real Notepad. A foreign window takes the foreground after the keyboard was shown for
    /// Notepad; the first character asked from the keyboard reaches nobody (not the foreign window, not Notepad, not the hook), the log has one
    /// <c>oskTextDropped targetNotForeground</c> per refused key and no <c>foregroundTextSent</c>, and the port asks to close the keyboard with
    /// <c>targetLost</c>, once.
    /// </summary>
    [Fact]
    public void A_foreign_window_in_front_of_a_shown_foreground_keyboard_drops_the_character_and_asks_to_close_with_target_lost_once()
    {
        SkipWithoutDesktop();

        var log = new RecordingLog();
        var policy = NewPolicy();

        using var notepad = NotepadWindow.Open();
        using var hook = new KeyHookProbe(policy);
        using var sink = NewSink(log);
        using var port = new PortOnNotepad(log, sink.Sink, notepad.Hwnd);
        var baseline = notepad.Text();
        port.Show(showId: 1);

        StaThread.Run(() =>
        {
            var box = new TextBox { Width = 300, Height = 40, AcceptsReturn = false };
            var foreign = new Window
            {
                Title = "MediaStation test: foreign window",
                Width = 400,
                Height = 120,
                Content = box,
                Topmost = true,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
            };
            foreign.Show();
            try
            {
                var foreignHwnd = new WindowInteropHelper(foreign).Handle;
                Assert.True(
                    ForegroundHelper.Take(foreignHwnd, () => Pump(foreign)),
                    "the window of the test could not be put in the foreground");
                box.Focus();
                Pump(foreign);

                port.Ok(showId: 1);
                Assert.True(WaitFor(() => port.Posted().Length >= 1, () => Pump(foreign)), "the port did not ask to close the keyboard");
                port.Ok(showId: 1);
                Assert.True(WaitFor(() => port.Dropped(log) >= 2, () => Pump(foreign)), $"the port logged {port.Dropped(log)} of 2 drops: {Describe(log)}");

                Pump(foreign);
                Thread.Sleep(300);
                Pump(foreign);
                Assert.Equal(string.Empty, box.Text);
                Assert.Equal(baseline, notepad.Text());
                Assert.Empty(hook.Marked());
                Assert.Equal([new OskCloseRequested(1, OskCloseKey.TargetLost)], port.Posted());
                Assert.DoesNotContain(log.Entries, entry => entry.Msg == "foregroundTextSent" || entry.Msg == "textInsertDropped");
                var dropped = log.Entries.Where(entry => entry.Msg == "oskTextDropped").ToArray();
                Assert.Equal(2, dropped.Length);
                Assert.All(dropped, entry =>
                {
                    Assert.Equal(LogLevel.Warn, entry.Level);
                    Assert.Equal(["showId", "reason"], entry.Data!.Keys);
                    Assert.Equal(1L, entry.Data["showId"]);
                    Assert.Equal("targetNotForeground", entry.Data["reason"]);
                });
            }
            finally
            {
                foreign.Close();
            }
        });
    }

    /// <summary>The control of the test above: Notepad in front, the same port types the character and asks for nothing.</summary>
    [Fact]
    public void A_foreground_keyboard_over_a_notepad_in_front_types_through_the_port_and_asks_for_nothing()
    {
        SkipWithoutDesktop();

        var log = new RecordingLog();

        using var notepad = NotepadWindow.Open();
        using var sink = NewSink(log);
        using var port = new PortOnNotepad(log, sink.Sink, notepad.Hwnd);
        var baseline = notepad.Text();
        try
        {
            port.Show(showId: 1);
            notepad.AssertOwnDocumentIsActive();
            port.Ok(showId: 1);

            Assert.True(WaitFor(() => Appended(notepad.Text(), baseline, "q")), $"Notepad holds '{notepad.Text()}', baseline '{baseline}'");
            Assert.Empty(port.Posted());
            Assert.DoesNotContain(log.Entries, entry => entry.Msg == "oskTextDropped");
        }
        finally
        {
            RestoreBaseline(sink, notepad, baseline);
        }
    }

    /// <summary>
    /// The real <see cref="WindowOskPort"/> with the real owner and front-window checks, a window surface that only records and a visibility that accepts
    /// every show, so a command of the port reaches the real <see cref="ForegroundTextSink"/> and nothing else on screen. The port runs on the thread pool
    /// (it needs only that its work runs one at a time after the caller returns).
    /// </summary>
    private sealed class PortOnNotepad : IDisposable
    {
        private readonly WindowOskPort _port;
        private readonly long _hwnd;
        private readonly System.Collections.Concurrent.ConcurrentQueue<IOrchestratorMessage> _posted = new();

        public PortOnNotepad(RecordingLog log, IForegroundTextSink sink, long hwnd)
        {
            _hwnd = hwnd;
            _port = new WindowOskPort(
                new SilentSurface(),
                new AcceptingVisibility(),
                new NoWebSink(),
                sink,
                _posted.Enqueue,
                static () => Environment.TickCount64,
                static work => ThreadPool.QueueUserWorkItem(_ => work()),
                log,
                hold: null,
                windowOwner: Win32ForegroundTarget.OwnerOf,
                isForeground: Win32ForegroundTarget.IsForeground);
        }

        public void Show(long showId) => _port.Show(new ShowOsk(100 + showId, OskTarget.Foreground(_hwnd), showId));

        /// <summary>The OK of the panel's first key ("q"), fresh by the clock the port reads.</summary>
        public void Ok(long showId) =>
            _port.Deliver(new SendOskAction(200, showId, new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, Environment.TickCount64)));

        public IOrchestratorMessage[] Posted() => _posted.ToArray();

        public int Dropped(RecordingLog log) => log.Entries.Count(entry => entry.Msg == "oskTextDropped");

        public void Dispose() => _port.Dispose();

        private sealed class SilentSurface : IOskSurface
        {
            public long Hwnd => 0x7777;

            public void Reposition()
            {
            }

            public void Present(OskView view)
            {
            }

            public string? LoadedFontFamily() => null;

            public string? LoadedBodyFontFamily() => null;

#pragma warning disable CS0067
            public event global::System.Action<OskPointerEvent>? Pointer;
#pragma warning restore CS0067
        }

        private sealed class AcceptingVisibility : IOskWindowVisibility
        {
#pragma warning disable CS0067
            public event global::System.Action<long>? OskShowFailed;
#pragma warning restore CS0067

            public void ShowOsk(long hwnd, long showId)
            {
            }

            public void HideOsk(long hwnd, long showId)
            {
            }
        }

        private sealed class NoWebSink : IWebTextSink
        {
            public void InsertText(string appId, string text)
            {
            }

            public void DeleteBackward(string appId)
            {
            }
        }
    }

    // ── The rig ──────────────────────────────────────────────────────────────

    private static void SkipWithoutDesktop()
    {
        if (PInvoke.GetForegroundWindow().IsNull)
        {
            Assert.Skip("There is no window in the foreground (a locked session): SendInput has no desktop to type into.");
        }
    }

    private static SinkOnQueue NewSink(RecordingLog log, TimeSpan? minGap = null) => new(log, minGap);

    /// <summary>
    /// The sink on its own <see cref="InputInjectionQueue"/> (ticket 10.9), started here and closed with it: the sink first, then the queue, as the teardown does.
    /// The queue gets the same <c>minGap</c> the sink had of its own before, so the measurements of DW-301 stay comparable.
    /// </summary>
    private sealed class SinkOnQueue : IDisposable
    {
        private readonly InputInjectionQueue _queue;
        private readonly ForegroundTextSink _sink;

        public SinkOnQueue(RecordingLog log, TimeSpan? minGap)
        {
            _queue = new InputInjectionQueue(log, minGap);
            _queue.Start();
            _sink = new ForegroundTextSink(_queue, Win32ForegroundTarget.IsForeground, KeyInjector.TrySendUnicode, KeyInjector.TrySendKey, log);
        }

        /// <summary>The real sink, for a rig that needs it as the <see cref="IForegroundTextSink"/> of another component.</summary>
        public IForegroundTextSink Sink => _sink;

        public void TypeText(long hwnd, string text) => _sink.TypeText(hwnd, text);

        public void EraseBackward(long hwnd) => _sink.EraseBackward(hwnd);

        public void Dispose()
        {
            _sink.Dispose();
            _queue.Dispose();
        }
    }

    /// <summary>
    /// One key of the keyboard: the call, then the wait until the control shows it (its length changed by <paramref name="delta"/>), so the next call
    /// does not queue before Notepad has translated this one (see the remarks of the class).
    /// </summary>
    private static void Step(NotepadWindow notepad, global::System.Action send, int delta)
    {
        notepad.AssertOwnDocumentIsActive();
        var expected = notepad.Text().Length + delta;
        send();
        Assert.True(WaitFor(() => notepad.Text().Length == expected), $"the control did not reach {expected} characters, it holds {notepad.Text().Length}");
        Thread.Sleep(KeyPause);
    }

    /// <summary>
    /// Erases what the test typed (the control is longer than at the start) through the same sink, so the document of the test closes without a dialog. Only
    /// while the document of the test is the active tab and the target is the foreground window: a key sent elsewhere would be a key sent to someone else.
    /// </summary>
    private static void RestoreBaseline(SinkOnQueue sink, NotepadWindow notepad, string baseline)
    {
        for (var guard = 0; guard < 64 && notepad.IsOwnDocumentActive() && notepad.Text().Length > baseline.Length; guard++)
        {
            var expected = notepad.Text().Length - 1;
            sink.EraseBackward(notepad.Hwnd);
            if (!WaitFor(() => notepad.Text().Length <= expected, timeout: TimeSpan.FromSeconds(3)))
            {
                return;
            }
        }
    }

    /// <summary>The policy of the hook: Backspace is <c>Back</c> and a Unicode packet is <c>Ok</c>, so an event without the marker would give an Action.</summary>
    private static InputPolicy NewPolicy()
    {
        var device = new InputDevice(
            InputDevice.WildcardSignature,
            ActionSource.Keyboard,
            new Dictionary<string, ActionKind> { ["0x08"] = ActionKind.Back, ["0xE7"] = ActionKind.Ok });
        var config = new InputConfig([device], [GamepadButton.Back, GamepadButton.Start]);
        return new InputPolicy(config, TimeProvider.System, new InputRoutingState());
    }

    /// <summary>The control of the rig: the same events without the marker are Actions, so zero Actions with it means something.</summary>
    private static void AssertPolicyDistinguishesTheMarker()
    {
        var unmarked = NewPolicy().OnKey(new KeyStroke(VkBack, KeyTransition.Down, Injected: true, TimeMs: 1));
        Assert.NotEmpty(unmarked.Actions);

        var marked = NewPolicy().OnKey(new KeyStroke(VkBack, KeyTransition.Down, Injected: true, TimeMs: 1, ExtraInfo: InjectionMarker.MediaStation));
        Assert.Empty(marked.Actions);
    }

    /// <summary>Whether the control holds the baseline with exactly <paramref name="appended"/> inserted somewhere in it (at the caret).</summary>
    private static bool Appended(string text, string baseline, string appended)
    {
        var index = text.IndexOf(appended, StringComparison.Ordinal);
        return index >= 0 && text.Remove(index, appended.Length) == baseline;
    }

    private static string Describe(RecordingLog log) => string.Join(", ", log.Entries.Select(entry => $"{entry.Level}:{entry.Msg}"));

    private static bool WaitFor(Func<bool> condition, global::System.Action? whileWaiting = null, TimeSpan? timeout = null)
    {
        var limit = timeout ?? Timeout;
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < limit)
        {
            if (condition())
            {
                return true;
            }

            whileWaiting?.Invoke();
            Thread.Sleep(10);
        }

        return condition();
    }

    /// <summary>Lets the WPF window of the test handle its pending messages.</summary>
    private static void Pump(Window window) =>
        window.Dispatcher.Invoke(DispatcherPriority.Background, () => { });

    /// <summary>One event of the keyboard hook: what the hook callback read and what the policy decided.</summary>
    private sealed record HookEvent(int VirtualKey, bool Down, bool Injected, long ExtraInfo, int Actions);

    /// <summary>
    /// A <c>WH_KEYBOARD_LL</c> hook on a thread of its own with a message loop, as the <c>InputHub</c> has it. It hands every key to the real policy, records
    /// the decision and always lets the key through, so Notepad receives what was sent.
    /// </summary>
    private sealed unsafe class KeyHookProbe : IDisposable
    {
        private readonly InputPolicy _policy;
        private readonly object _gate = new();
        private readonly List<HookEvent> _events = [];
        private readonly Thread _thread;
        private readonly ManualResetEventSlim _ready = new();
        private HOOKPROC? _proc;
        private HHOOK _hook;
        private uint _threadId;

        public KeyHookProbe(InputPolicy policy)
        {
            _policy = policy;
            _thread = new Thread(Run) { IsBackground = true, Name = "key-hook-probe" };
            _thread.Start();
            Assert.True(_ready.Wait(Timeout), "the keyboard hook did not start");
            Assert.False(_hook.IsNull, "SetWindowsHookEx failed");
        }

        /// <summary>The events that carried the marker of the application in <c>dwExtraInfo</c>.</summary>
        public IReadOnlyList<HookEvent> Marked()
        {
            lock (_gate)
            {
                return _events.Where(seen => InjectionMarker.IsOurs(seen.ExtraInfo)).ToArray();
            }
        }

        public void Dispose()
        {
            if (_threadId != 0)
            {
                PInvoke.PostThreadMessage(_threadId, PInvoke.WM_QUIT, default, default);
            }

            _thread.Join(TimeSpan.FromSeconds(5));
            _ready.Dispose();
        }

        private void Run()
        {
            _threadId = PInvoke.GetCurrentThreadId();
            _proc = Callback;
            _hook = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_KEYBOARD_LL, _proc, PInvoke.GetModuleHandle(default(PCWSTR)), 0);
            _ready.Set();
            if (_hook.IsNull)
            {
                return;
            }

            while (PInvoke.GetMessage(out var message, default, 0, 0))
            {
                PInvoke.TranslateMessage(message);
                PInvoke.DispatchMessage(message);
            }

            PInvoke.UnhookWindowsHookEx(_hook);
        }

        private LRESULT Callback(int code, WPARAM wParam, LPARAM lParam)
        {
            if (code >= 0)
            {
                try
                {
                    var data = *(KBDLLHOOKSTRUCT*)(nint)lParam;
                    var message = (uint)wParam;
                    var down = message == PInvoke.WM_KEYDOWN || message == PInvoke.WM_SYSKEYDOWN;
                    var injected = (data.flags & KBDLLHOOKSTRUCT_FLAGS.LLKHF_INJECTED) != 0;
                    var extra = unchecked((long)data.dwExtraInfo);
                    var stroke = new KeyStroke(
                        (int)data.vkCode,
                        down ? KeyTransition.Down : KeyTransition.Up,
                        injected,
                        data.time,
                        (int)data.scanCode,
                        extra);

                    var decision = _policy.OnKey(stroke);
                    lock (_gate)
                    {
                        _events.Add(new HookEvent((int)data.vkCode, down, injected, extra, decision.Actions.Count));
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    // A probe must never throw into the system: the key goes on.
                }
            }

            return PInvoke.CallNextHookEx(_hook, code, wParam, lParam);
        }
    }

    /// <summary>
    /// A Notepad document opened by the test: an empty file the test creates, opened with <c>Process.Start</c>, found as the new top-level window of a
    /// <c>Notepad</c> process whose title names that file (the title is the active tab's), and brought to the foreground. On dispose the tab of the file is closed
    /// (UI Automation), then the window (<c>WM_CLOSE</c>), and the file is deleted. Notepad of Windows 11 is a packaged app: the process started here is only a
    /// stub, the new window also holds the tabs restored from the person's last session, and an older window of the person may take the file as a tab instead of
    /// opening a window. None of those may get a key, so a key is sent only after <see cref="AssertOwnDocumentIsActive"/>, and <see cref="Text"/> never reads a
    /// document of someone else.
    /// </summary>
    internal sealed class NotepadWindow : IDisposable
    {
        private readonly HWND _window;
        private readonly string _stem;
        private readonly string _file;
        private readonly Stopwatch _sinceForeground = new();
        private bool _disposed;

        private NotepadWindow(HWND window, string stem, string file)
        {
            _window = window;
            _stem = stem;
            _file = file;
        }

        public unsafe long Hwnd => (long)(nint)_window.Value;

        /// <summary>The process that owns the window.</summary>
        public unsafe long ProcessId
        {
            get
            {
                uint pid;
                PInvoke.GetWindowThreadProcessId(_window, &pid);
                return pid;
            }
        }

        /// <summary>The time since this window was put in the foreground and settled (DW-301 diagnostics).</summary>
        public TimeSpan SinceForeground => _sinceForeground.Elapsed;

        /// <summary>The version of Notepad: the folder of its package in the path of the process of the window (DW-301 diagnostics); "unknown" when it cannot be read.</summary>
        public unsafe string Version
        {
            get
            {
                try
                {
                    uint pid;
                    if (PInvoke.GetWindowThreadProcessId(_window, &pid) == 0)
                    {
                        return "unknown";
                    }

                    using var process = Process.GetProcessById((int)pid);
                    var path = process.MainModule?.FileName ?? string.Empty;
                    var match = global::System.Text.RegularExpressions.Regex.Match(path, @"Microsoft\.WindowsNotepad_([0-9.]+)_");
                    return match.Success ? match.Groups[1].Value : "unknown";
                }
                catch (Exception ex) when (ex is global::System.ComponentModel.Win32Exception or InvalidOperationException or ArgumentException or NotSupportedException)
                {
                    return "unknown";
                }
            }
        }

        public static NotepadWindow Open(TimeSpan? settle = null)
        {
            var directory = global::System.IO.Path.Combine(global::System.IO.Path.GetTempPath(), "MediaStation.App.Tests");
            global::System.IO.Directory.CreateDirectory(directory);
            var stem = "mediastation-notepad-" + Guid.NewGuid().ToString("N")[..12];
            var file = global::System.IO.Path.Combine(directory, stem + ".txt");
            global::System.IO.File.WriteAllText(file, string.Empty);

            var before = TopLevelWindows();
            HWND window = default;
            try
            {
                using var stub = Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true, Arguments = $"\"{file}\"" });
                Assert.True(
                    WaitFor(() =>
                    {
                        window = TopLevelWindows().FirstOrDefault(candidate =>
                            !before.Contains(candidate) && IsNotepad(candidate) && TitleOf(candidate).Contains(stem, StringComparison.OrdinalIgnoreCase));
                        return !window.IsNull && !FindEdit(window).IsNull;
                    }),
                    "no new Notepad window with the document of the test appeared (a Notepad of the person may be open)");
            }
            catch
            {
                // The file may have opened as a tab of a window the person had open: close that tab only, never the window, then let the failure through.
                foreach (var stray in TopLevelWindows().Where(IsNotepad))
                {
                    CloseOwnTab(stray, stem, discardIfEmpty: false);
                }

                TryDelete(file);
                throw;
            }

            var opened = new NotepadWindow(window, stem, file);
            try
            {
                Assert.Equal(0, ReadText(window).Length);
                var taken = ForegroundHelper.Take(window, () => { });
                Assert.True(taken, taken ? string.Empty : "Notepad could not be put in the foreground; " + ForegroundHelper.Diagnose(window));
                opened._sinceForeground.Restart();
                Thread.Sleep(settle ?? TimeSpan.FromMilliseconds(500));
                opened.AssertOwnDocumentIsActive();
                return opened;
            }
            catch
            {
                opened.Dispose();
                throw;
            }
        }

        /// <summary>The handle of the text control of the active tab (a child of the top-level window).</summary>
        public unsafe long EditHwnd => (long)(nint)FindEdit(_window).Value;

        /// <summary>Whether the active tab of the window is the document of the test (the title of the window is the active tab's).</summary>
        public bool IsOwnDocumentActive() => PInvoke.IsWindow(_window) && TitleOf(_window).Contains(_stem, StringComparison.OrdinalIgnoreCase);

        /// <summary>The guard before every key: the document of the test is the active tab, so nothing can be typed into a tab of the person.</summary>
        public void AssertOwnDocumentIsActive() =>
            Assert.True(IsOwnDocumentActive(), "the active tab of Notepad is not the document of the test, so no key is sent");

        /// <summary>The text of the document of the test, read with <c>WM_GETTEXT</c>; empty when another tab is active, so a document of someone else is never read.</summary>
        public string Text() => IsOwnDocumentActive() ? ReadText(_window) : string.Empty;

        private static unsafe string ReadText(HWND window)
        {
            var edit = FindEdit(window);
            if (edit.IsNull)
            {
                return string.Empty;
            }

            var length = (int)(nint)PInvoke.SendMessage(edit, PInvoke.WM_GETTEXTLENGTH, default, default).Value;
            if (length <= 0)
            {
                return string.Empty;
            }

            var buffer = new char[length + 1];
            fixed (char* pointer = buffer)
            {
                var copied = (int)(nint)PInvoke.SendMessage(edit, PInvoke.WM_GETTEXT, (WPARAM)(nuint)buffer.Length, (LPARAM)(nint)pointer).Value;
                return new string(buffer, 0, Math.Clamp(copied, 0, length));
            }
        }

        /// <summary>Closes the tab of the test, then the window the test opened, then deletes the file; a second call is a no-op.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (PInvoke.IsWindow(_window))
            {
                CloseOwnTab(_window, _stem, discardIfEmpty: IsOwnDocumentActive() && ReadText(_window).Length == 0);
                Close(_window);
            }

            TryDelete(_file);
        }

        /// <summary>
        /// Closes the tab of the document of the test in <paramref name="window"/>, and no other tab. A clean tab has a <c>CloseButton</c> (UI Automation). A
        /// changed tab shows the mark of unsaved changes in its place (measured on UM760, review of ticket 8.7), so it is closed with Ctrl+W, and only while it is
        /// the active tab, empty (<paramref name="discardIfEmpty"/>) and in the foreground; Notepad then asks to save it in a dialog inside the window, and "do not
        /// save" discards it. A changed tab that is not empty is left open: nothing of a person's can be lost.
        /// </summary>
        private static unsafe bool CloseOwnTab(HWND window, string stem, bool discardIfEmpty)
        {
            try
            {
                var root = global::System.Windows.Automation.AutomationElement.FromHandle((nint)window.Value);
                var tab = OwnTab(root, stem);
                if (tab is null)
                {
                    return false;
                }

                if (tab.FindFirst(
                        global::System.Windows.Automation.TreeScope.Descendants,
                        new global::System.Windows.Automation.PropertyCondition(global::System.Windows.Automation.AutomationElement.AutomationIdProperty, "CloseButton"))
                    ?.GetCurrentPattern(global::System.Windows.Automation.InvokePattern.Pattern) is global::System.Windows.Automation.InvokePattern close)
                {
                    close.Invoke();
                }
                else if (discardIfEmpty
                    && TitleOf(window).Contains(stem, StringComparison.OrdinalIgnoreCase)
                    && ReadText(window).Length == 0
                    && Win32ForegroundTarget.IsForeground((long)(nint)window.Value))
                {
                    SendCloseTab();
                }
                else
                {
                    return false;
                }
                if (WaitFor(() => !PInvoke.IsWindow(window) || OwnTab(root, stem) is null, timeout: TimeSpan.FromSeconds(3)))
                {
                    return true;
                }

                return discardIfEmpty && DiscardChangesDialog.Invoke(window)
                    && WaitFor(() => !PInvoke.IsWindow(window) || OwnTab(root, stem) is null, timeout: TimeSpan.FromSeconds(3));
            }
            catch (Exception ex) when (ex is global::System.Windows.Automation.ElementNotAvailableException or InvalidOperationException or ArgumentException)
            {
                // The window or the tab went away meanwhile: there is nothing left to close.
                return false;
            }
        }

        /// <summary>Ctrl+W, the "close tab" of Notepad, in one <c>SendInput</c> with the marker of the application (so no hook of it takes them for Actions).</summary>
        private static unsafe void SendCloseTab()
        {
            var marker = (nuint)InjectionMarker.MediaStation;
            INPUT Key(VIRTUAL_KEY vk, bool up)
            {
                var input = new INPUT { type = INPUT_TYPE.INPUT_KEYBOARD };
                input.Anonymous.ki = new KEYBDINPUT { wVk = vk, dwFlags = up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : default, dwExtraInfo = marker };
                return input;
            }

            INPUT[] inputs = [Key(VIRTUAL_KEY.VK_CONTROL, false), Key(VIRTUAL_KEY.VK_W, false), Key(VIRTUAL_KEY.VK_W, true), Key(VIRTUAL_KEY.VK_CONTROL, true)];
            PInvoke.SendInput(inputs, sizeof(INPUT));
        }

        private static global::System.Windows.Automation.AutomationElement? OwnTab(global::System.Windows.Automation.AutomationElement root, string stem)
        {
            var tabs = root.FindAll(
                global::System.Windows.Automation.TreeScope.Descendants,
                new global::System.Windows.Automation.PropertyCondition(
                    global::System.Windows.Automation.AutomationElement.ControlTypeProperty,
                    global::System.Windows.Automation.ControlType.TabItem));
            return tabs.Cast<global::System.Windows.Automation.AutomationElement>()
                .FirstOrDefault(tab => tab.Current.Name.Contains(stem, StringComparison.OrdinalIgnoreCase));
        }

        private static void TryDelete(string file)
        {
            try
            {
                global::System.IO.File.Delete(file);
            }
            catch (Exception ex) when (ex is global::System.IO.IOException or UnauthorizedAccessException)
            {
                // A file of the test in the temp folder of the tests: left for the next clean-up, never a failure.
            }
        }

        private static void Close(HWND window)
        {
            // Only the window this test opened, after its own tab is gone: the tabs restored from the session close silently and come back as they were. If the
            // tab of the test could not be closed and was typed into, Notepad asks to save it in a dialog inside the window; it is discarded only when the
            // control is empty (nothing of a person's can be lost), otherwise the window is left open.
            PInvoke.PostMessage(window, PInvoke.WM_CLOSE, default, default);
            if (WaitFor(() => !PInvoke.IsWindow(window), timeout: TimeSpan.FromSeconds(3)))
            {
                return;
            }

            if (ReadText(window).Length == 0 && DiscardChangesDialog.Invoke(window))
            {
                WaitFor(() => !PInvoke.IsWindow(window), timeout: TimeSpan.FromSeconds(3));
            }
        }

        private static List<HWND> TopLevelWindows()
        {
            var windows = new List<HWND>();
            PInvoke.EnumWindows(
                (handle, _) =>
                {
                    if (PInvoke.IsWindowVisible(handle))
                    {
                        windows.Add(handle);
                    }

                    return true;
                },
                default);
            return windows;
        }

        private static unsafe bool IsNotepad(HWND window)
        {
            uint pid;
            if (PInvoke.GetWindowThreadProcessId(window, &pid) == 0)
            {
                return false;
            }

            try
            {
                using var process = Process.GetProcessById((int)pid);
                return string.Equals(process.ProcessName, "Notepad", StringComparison.OrdinalIgnoreCase) && ClassOf(window) == "Notepad";
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static HWND FindEdit(HWND window)
        {
            HWND found = default;
            PInvoke.EnumChildWindows(
                window,
                (child, _) =>
                {
                    if (ClassOf(child) is "RichEditD2DPT" or "RICHEDIT50W" or "Edit")
                    {
                        found = child;
                        return false;
                    }

                    return true;
                },
                default);
            return found;
        }

        private static unsafe string TitleOf(HWND window)
        {
            var buffer = stackalloc char[512];
            var length = PInvoke.GetWindowText(window, new PWSTR(buffer), 512);
            return length > 0 ? new string(buffer, 0, length) : string.Empty;
        }

        private static unsafe string ClassOf(HWND window)
        {
            var buffer = stackalloc char[256];
            var length = PInvoke.GetClassName(window, new PWSTR(buffer), 256);
            return length > 0 ? new string(buffer, 0, length) : string.Empty;
        }
    }

    /// <summary>The "save changes?" dialog of Notepad lives inside its window (WinUI), so UI Automation reaches it: its secondary button is "do not save".</summary>
    private static class DiscardChangesDialog
    {
        public static unsafe bool Invoke(HWND window)
        {
            try
            {
                var root = global::System.Windows.Automation.AutomationElement.FromHandle((nint)window.Value);
                var button = root.FindFirst(
                    global::System.Windows.Automation.TreeScope.Descendants,
                    new global::System.Windows.Automation.PropertyCondition(global::System.Windows.Automation.AutomationElement.AutomationIdProperty, "SecondaryButton"));
                if (button?.GetCurrentPattern(global::System.Windows.Automation.InvokePattern.Pattern) is global::System.Windows.Automation.InvokePattern invoke)
                {
                    invoke.Invoke();
                    return true;
                }
            }
            catch (Exception ex) when (ex is global::System.Windows.Automation.ElementNotAvailableException or InvalidOperationException)
            {
                // The dialog was not there or went away by itself: nothing to discard.
            }

            return false;
        }
    }

    /// <summary>The way a process takes the foreground when the system lets a thread that shares input with the current foreground thread do it.</summary>
    private static class ForegroundHelper
    {
        public static bool Take(HWND window, global::System.Action whileWaiting)
        {
            var watch = Stopwatch.StartNew();
            var taps = 0;
            for (var attempt = 0; watch.Elapsed < Timeout; attempt++)
            {
                if (IsForeground(window))
                {
                    return true;
                }

                var foreground = PInvoke.GetForegroundWindow();
                uint foregroundThread = foreground.IsNull ? 0 : GetThread(foreground);
                var current = PInvoke.GetCurrentThreadId();
                var attached = foregroundThread != 0 && foregroundThread != current && PInvoke.AttachThreadInput(current, foregroundThread, true);
                try
                {
                    PInvoke.ShowWindowAsync(window, SHOW_WINDOW_CMD.SW_SHOW);
                    // DW-301 (ticket 10.8): when the first attempt did not take the foreground, a tap of Alt (the classic unlock of the foreground lock, one key
                    // with no character) comes before the next attempts, at most three taps per take. Without it the take failed for 20 s whenever the window of
                    // another application (an Electron window on UM760) held the foreground, the first time a test process asked (29 of 31 runs of the test alone).
                    // The tap goes to the window that holds the foreground, read again right before it, and never when that window belongs to a Notepad process
                    // (a person's or this test's own; best effort: the foreground can still change between that read and the tap).
                    var now = PInvoke.GetForegroundWindow();
                    if (ShouldTapAlt(attempt, taps, IsNotepadProcess(now)))
                    {
                        TapAlt();
                        taps++;
                    }

                    PInvoke.SetForegroundWindow(window);
                }
                finally
                {
                    if (attached)
                    {
                        PInvoke.AttachThreadInput(current, foregroundThread, false);
                    }
                }

                whileWaiting();
                Thread.Sleep(100);
            }

            return IsForeground(window);
        }

        /// <summary>The rule of the Alt tap (DW-301): never on the first attempt, at most three taps per take, never while a Notepad process holds the foreground.</summary>
        internal static bool ShouldTapAlt(int attempt, int tapsSoFar, bool foregroundIsNotepad) =>
            attempt >= 1 && tapsSoFar < MaxAltTaps && !foregroundIsNotepad;

        internal const int MaxAltTaps = 3;

        private static unsafe bool IsNotepadProcess(HWND window)
        {
            if (window.IsNull)
            {
                return false;
            }

            uint pid;
            if (PInvoke.GetWindowThreadProcessId(window, &pid) == 0 || pid == 0)
            {
                return false;
            }

            try
            {
                using var owner = Process.GetProcessById((int)pid);
                return string.Equals(owner.ProcessName, "Notepad", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or global::System.ComponentModel.Win32Exception)
            {
                // A foreground window that cannot be read is not taken for a Notepad of the person; the take goes on as it did.
                return false;
            }
        }

        /// <summary>One tap of Alt (down and up in one <c>SendInput</c>, with the marker of the application so no hook of it takes it for an Action).</summary>
        private static unsafe void TapAlt()
        {
            INPUT Key(bool up)
            {
                var input = new INPUT { type = INPUT_TYPE.INPUT_KEYBOARD };
                input.Anonymous.ki = new KEYBDINPUT { wVk = VIRTUAL_KEY.VK_MENU, dwFlags = up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : default, dwExtraInfo = (nuint)InjectionMarker.MediaStation };
                return input;
            }

            INPUT[] inputs = [Key(false), Key(true)];
            PInvoke.SendInput(inputs, sizeof(INPUT));
        }

        public static bool Take(nint window, global::System.Action whileWaiting) => Take(new HWND(window), whileWaiting);

        /// <summary>DW-301 (ticket 10.8): who holds the foreground when a take fails (its class and process, never its title) and the state of the window the test wanted.</summary>
        public static unsafe string Diagnose(HWND window)
        {
            var foreground = PInvoke.GetForegroundWindow();
            var buffer = stackalloc char[256];
            var classLength = foreground.IsNull ? 0 : PInvoke.GetClassName(foreground, new PWSTR(buffer), 256);
            var className = classLength > 0 ? new string(buffer, 0, classLength) : string.Empty;
            uint pid = 0;
            var thread = foreground.IsNull ? 0u : PInvoke.GetWindowThreadProcessId(foreground, &pid);
            // Pid 0 is checked first: Process.GetProcessById(0) does not throw on Windows, it returns the Idle process.
            string process = "none";
            if (pid != 0)
            {
                try
                {
                    using var owner = Process.GetProcessById((int)pid);
                    process = owner.ProcessName;
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or global::System.ComponentModel.Win32Exception)
                {
                    process = "gone";
                }
            }

            return $"foreground is class '{className}' of process '{process}' (thread {thread}); the target is visible {PInvoke.IsWindowVisible(window)}, minimized {PInvoke.IsIconic(window)}";
        }

        private static unsafe bool IsForeground(HWND window) => Win32ForegroundTarget.IsForeground((long)(nint)window.Value);

        private static unsafe uint GetThread(HWND window)
        {
            uint pid;
            return PInvoke.GetWindowThreadProcessId(window, &pid);
        }
    }
}
