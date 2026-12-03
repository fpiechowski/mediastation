using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>
/// Simulator of AD-8, "Długi Home = klawisz Windows" (ticket backlog-29), from the hook to <c>SendInput</c>:
/// <see cref="InputPolicy"/> on a <see cref="FakeTimeProvider"/> gives the Actions, the Orchestrator turns them into commands,
/// each <see cref="SendKey"/> goes to <see cref="KeyInjectionPump"/> on a started <see cref="InputInjectionQueue"/>, and the injection
/// delegate records the VK. The delegate stands in for <c>KeyInjector.TrySendKey</c>, the last step before Win32.
/// </summary>
public class LongHomeWindowsKeyTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static InputPolicy CreatePolicy(FakeTimeProvider time) => new(
        new InputConfig(
            [
                new InputDevice(
                    InputDevice.WildcardSignature,
                    ActionSource.Keyboard,
                    new Dictionary<string, ActionKind> { ["0x24"] = ActionKind.Home }),
            ],
            [GamepadButton.Back, GamepadButton.Start]),
        time,
        new InputRoutingState());

    /// <summary>Hands the Actions to the Orchestrator and each <see cref="SendKey"/> it answers with to the pump, like the App does; returns all commands.</summary>
    private static List<Command> Deliver(IReadOnlyList<Contracts.Action> actions, Orchestrator.Orchestrator orchestrator, KeyInjectionPump pump)
    {
        var commands = new List<Command>();
        foreach (var action in actions)
        {
            foreach (var command in orchestrator.Handle(action).Commands)
            {
                commands.Add(command);
                if (command is SendKey sendKey)
                {
                    pump.Execute(sendKey);
                }
            }
        }

        return commands;
    }

    /// <summary>Waits until the queue has run everything queued before this call.</summary>
    private static void Drain(InputInjectionQueue queue)
    {
        using var reached = new ManualResetEventSlim();
        queue.Enqueue(() =>
        {
            reached.Set();
            return false;
        });
        Assert.True(reached.Wait(Timeout, TestContext.Current.CancellationToken), "the queue did not reach the marker item");
    }

    [Fact]
    public void Held_home_reaches_the_injection_queue_as_the_windows_key()
    {
        var time = new FakeTimeProvider(T0);
        var policy = CreatePolicy(time);
        var (orchestrator, _) = Started(time);
        var sent = new List<int>();
        var log = new RecordingLog();
        using var queue = new InputInjectionQueue(log);
        queue.Start();
        using var pump = new KeyInjectionPump(queue, vk =>
        {
            lock (sent)
            {
                sent.Add(vk);
            }

            return true;
        }, log);

        Deliver(policy.OnKey(new KeyStroke(0x24, KeyTransition.Down, false, 1000)).Actions, orchestrator, pump);
        time.Advance(TimeSpan.FromMilliseconds(600));
        Deliver(policy.OnTimer(time.GetUtcNow()).Actions, orchestrator, pump);
        Deliver(policy.OnKey(new KeyStroke(0x24, KeyTransition.Up, false, 1900)).Actions, orchestrator, pump);

        Drain(queue);
        lock (sent)
        {
            Assert.Equal([0x5B], sent);
        }
    }

    [Fact]
    public void Short_home_reaches_the_orchestrator_as_show_shell_and_injects_nothing()
    {
        var time = new FakeTimeProvider(T0);
        var policy = CreatePolicy(time);
        var (orchestrator, _) = Started(time);
        var sent = new List<int>();
        var log = new RecordingLog();
        using var queue = new InputInjectionQueue(log);
        queue.Start();
        using var pump = new KeyInjectionPump(queue, vk =>
        {
            lock (sent)
            {
                sent.Add(vk);
            }

            return true;
        }, log);

        var down = policy.OnKey(new KeyStroke(0x24, KeyTransition.Down, false, 1000));
        Assert.Empty(down.Actions);

        var up = policy.OnKey(new KeyStroke(0x24, KeyTransition.Up, false, 1150));
        var commands = Deliver(up.Actions, orchestrator, pump);

        Assert.Contains(commands, command => command is ShowShell);

        time.Advance(TimeSpan.FromMilliseconds(2000));
        Deliver(policy.OnTimer(time.GetUtcNow()).Actions, orchestrator, pump);
        Drain(queue);
        lock (sent)
        {
            Assert.Empty(sent);
        }
    }
}
