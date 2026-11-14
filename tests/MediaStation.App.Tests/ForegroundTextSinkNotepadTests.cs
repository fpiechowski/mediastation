using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Tests;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 8.7 (AD-8, AD-9; DW-10, DW-221): the <c>foreground</c> text route on the real system, with a real Notepad. The test starts Notepad itself
/// (<c>Process.Start</c>), finds its window by enumerating windows (Notepad of Windows 11 is a packaged app, so the started process is not the window's owner),
/// puts it in the foreground, types through the real <see cref="ForegroundTextSink"/> (<c>SendInput</c> Unicode and <c>VK_BACK</c>) and reads the control back
/// with <c>WM_GETTEXT</c>. A <c>WH_KEYBOARD_LL</c> hook of this process feeds the real <see cref="InputPolicy"/> with every key it sees, the same decision as in
/// the <c>InputHub</c>, and the test asserts that the injected events reached the hook with the marker and gave no Action. Only the window the test opened is
/// touched and closed (<c>WM_CLOSE</c>, no <c>taskkill</c>, no file written); only the text appended from the caret is compared, so a tab restored from the
/// session does not change the result, and the test erases what it typed before it closes the window. The last case puts a window of the test over the target
/// and sends nothing anywhere (DW-221).
/// </summary>
/// <remarks>
/// The keys are sent one call at a time and each is waited for, as the keyboard does when a person presses its keys: Notepad (a WinUI window) reads the character
/// of a Unicode packet when it translates the message, not when the message is queued, so several separate calls queued faster than it translates them all
/// come out as the last character (measured on UM760, ticket 8.7). One call with several characters, such as a surrogate pair, is not affected.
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

            // Only the window this test opened is closed; nothing was typed, so a restored tab closes without a dialog.
            notepad.Dispose();
            Assert.True(WaitFor(() => !PInvoke.IsWindow(new HWND((nint)top)), timeout: TimeSpan.FromSeconds(5)), "the Notepad window of the test did not close");
            Assert.False(Win32ForegroundTarget.IsForeground(top));
            Assert.False(Win32ForegroundTarget.IsForeground(edit));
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

    // ── The rig ──────────────────────────────────────────────────────────────

    private static void SkipWithoutDesktop()
    {
        if (PInvoke.GetForegroundWindow().IsNull)
        {
            Assert.Skip("There is no window in the foreground (a locked session): SendInput has no desktop to type into.");
        }
    }

    private static ForegroundTextSink NewSink(RecordingLog log)
    {
        var sink = new ForegroundTextSink(Win32ForegroundTarget.IsForeground, KeyInjector.TrySendUnicode, KeyInjector.TrySendKey, log);
        sink.Start();
        return sink;
    }

    /// <summary>
    /// One key of the keyboard: the call, then the wait until the control shows it (its length changed by <paramref name="delta"/>), so the next call
    /// does not queue before Notepad has translated this one (see the remarks of the class).
    /// </summary>
    private static void Step(NotepadWindow notepad, global::System.Action send, int delta)
    {
        var expected = notepad.Text().Length + delta;
        send();
        Assert.True(WaitFor(() => notepad.Text().Length == expected), $"the control did not reach {expected} characters, it holds {notepad.Text().Length}");
        Thread.Sleep(KeyPause);
    }

    /// <summary>
    /// Erases what the test typed (the control is longer than at the start) through the same sink, so the tab goes back as it was. Only while the target is the
    /// foreground window: a key sent elsewhere would be a key sent to someone else.
    /// </summary>
    private static void RestoreBaseline(ForegroundTextSink sink, NotepadWindow notepad, string baseline)
    {
        for (var guard = 0; guard < 64 && notepad.Text().Length > baseline.Length; guard++)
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
    /// A Notepad window opened by the test: started with <c>Process.Start</c>, found as the new top-level window of a <c>Notepad</c> process that was not there
    /// before the start, brought to the foreground and closed with <c>WM_CLOSE</c> on dispose. Notepad of Windows 11 is a packaged app: the process started
    /// here is only a stub, and an older window of the user (or its tab restored from the session) must not be mistaken for this one.
    /// </summary>
    internal sealed class NotepadWindow : IDisposable
    {
        private readonly HWND _window;

        private NotepadWindow(HWND window)
        {
            _window = window;
        }

        public unsafe long Hwnd => (long)(nint)_window.Value;

        public static NotepadWindow Open()
        {
            var before = TopLevelWindows();
            using var stub = Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true });

            HWND window = default;
            try
            {
                Assert.True(
                    WaitFor(() =>
                    {
                        window = TopLevelWindows().FirstOrDefault(candidate => !before.Contains(candidate) && IsNotepad(candidate));
                        return !window.IsNull && !FindEdit(window).IsNull;
                    }),
                    "no new Notepad window with a text control appeared");

                Assert.True(ForegroundHelper.Take(window, () => { }), "Notepad could not be put in the foreground");
                Thread.Sleep(500);
                return new NotepadWindow(window);
            }
            catch
            {
                // No instance exists to dispose yet: close the window that was found, the same way Dispose does, then let the failure through.
                if (!window.IsNull)
                {
                    Close(window);
                }

                throw;
            }
        }

        /// <summary>The handle of the text control of the active tab (a child of the top-level window).</summary>
        public unsafe long EditHwnd => (long)(nint)FindEdit(_window).Value;

        /// <summary>The text of the control of the active tab, read with <c>WM_GETTEXT</c>.</summary>
        public string Text() => ReadText(_window);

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

        public void Dispose() => Close(_window);

        private static void Close(HWND window)
        {
            // Only the window this test opened. A restored tab closes silently; an untitled document that was typed into asks to be saved in a dialog
            // inside the window, and it is discarded only when the control is empty (nothing of a person's can be lost), otherwise the window is left open.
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
            while (watch.Elapsed < Timeout)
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

        public static bool Take(nint window, global::System.Action whileWaiting) => Take(new HWND(window), whileWaiting);

        private static unsafe bool IsForeground(HWND window) => Win32ForegroundTarget.IsForeground((long)(nint)window.Value);

        private static unsafe uint GetThread(HWND window)
        {
            uint pid;
            return PInvoke.GetWindowThreadProcessId(window, &pid);
        }
    }
}
