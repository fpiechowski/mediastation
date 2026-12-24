using System.Globalization;
using System.Text.Json;
using MediaStation.App.Platform.Window;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 1.7 (AD-27, "Dodatkowy rząd"): the panel over a <c>web</c>, a <c>foreground</c> and a <c>none</c> target is the one of before the ticket. The file
/// <c>tests/fixtures/osk-panel-before-1.7.json</c> was written by this script from the code of before the change: the keys of both layers, then every view the
/// port drew and everything it typed or asked for over a fixed walk of Actions and clicks.
/// </summary>
public class OskPanelBeforeTests
{
    private static readonly string FixturePath = Fixture("osk-panel-before-1.7.json");

    [Fact]
    public void The_panel_over_a_web_a_foreground_and_no_target_is_the_one_from_before_the_ticket()
    {
        var actual = Record();

        if (Environment.GetEnvironmentVariable("MS_WRITE_OSK_FIXTURE") == "1")
        {
            File.WriteAllText(FixturePath, actual + "\n");
        }

        Assert.Equal(File.ReadAllText(FixturePath).ReplaceLineEndings("\n"), actual + "\n");
    }

    private static string Record()
    {
        var record = new Dictionary<string, object>
        {
            ["letters"] = OskPanelModel.Rows.Select(row => row.Select(Describe).ToList()).ToList(),
            ["symbols"] = OskPanelModel.SymbolLayerRows.Select(row => row.Select(Describe).ToList()).ToList(),
            ["web"] = Walk(OskTarget.Web("netflix")),
            ["foreground"] = Walk(OskTarget.Foreground(0x1234)),
            ["none"] = Walk(OskTarget.None),
        };
        return JsonSerializer.Serialize(record, new JsonSerializerOptions { WriteIndented = true }).ReplaceLineEndings("\n");
    }

    private static List<string> Walk(OskTarget target)
    {
        var steps = new List<string>();
        var queue = new Queue<global::System.Action>();
        var surface = new Surface(steps);
        var sinks = new Sinks(steps);
        var port = new WindowOskPort(
            surface,
            new Visibility(),
            sinks,
            sinks,
            message => steps.Add($"post {Describe(message)}"),
            () => 10_000,
            queue.Enqueue,
            new RecordingLog());

        void Run()
        {
            while (queue.TryDequeue(out var work))
            {
                work();
            }
        }

        void Act(ActionKind kind, ActionPhase phase = ActionPhase.Press, int times = 1)
        {
            for (var i = 0; i < times; i++)
            {
                steps.Add($"action {kind} {phase}");
                port.Deliver(new SendOskAction(2, 1, new Action(kind, phase, ActionSource.Remote, 10_000)));
                Run();
            }
        }

        var x = 0;
        void Click(OskKey key)
        {
            steps.Add($"click {Describe(key)}");
            surface.Raise(new OskPointerEvent(OskPointerKind.Move, ++x, 0, key, LeftButtonDown: false));
            surface.Raise(new OskPointerEvent(OskPointerKind.Down, x, 0, key, LeftButtonDown: true));
            surface.Raise(new OskPointerEvent(OskPointerKind.Up, x, 0, key, LeftButtonDown: false));
            Run();
        }

        port.Show(new ShowOsk(1, target, 1));
        Run();

        // Letters, a variants row, "Usuń" with its series, the layer key and every row of both layers.
        Act(ActionKind.Right, times: 2);
        Act(ActionKind.Ok);
        Act(ActionKind.Ok, ActionPhase.Long);
        Act(ActionKind.Up);
        Act(ActionKind.Right);
        Act(ActionKind.Ok);
        Act(ActionKind.Up);
        Act(ActionKind.Left);
        Act(ActionKind.Down);
        Act(ActionKind.Ok);
        Act(ActionKind.Down);
        Act(ActionKind.Right, times: 9);
        Act(ActionKind.Ok);
        Act(ActionKind.Ok, ActionPhase.Long);
        Act(ActionKind.Ok, ActionPhase.Repeat);
        Act(ActionKind.Down);
        Act(ActionKind.Left, times: 3);
        Act(ActionKind.Ok);
        Act(ActionKind.Up, times: 4);
        Act(ActionKind.Ok);
        Act(ActionKind.Ok, ActionPhase.Long);
        Act(ActionKind.Right, times: 3);
        Act(ActionKind.Down);
        Act(ActionKind.Ok);
        Act(ActionKind.Down, times: 2);
        Act(ActionKind.Right);
        Act(ActionKind.Ok);
        Act(ActionKind.Right);
        Act(ActionKind.Ok);

        // Back with and without the variants row.
        Act(ActionKind.Up, times: 4);
        Act(ActionKind.Down, times: 3);
        Act(ActionKind.Left, times: 2);
        Act(ActionKind.Ok);
        Act(ActionKind.Up, times: 2);
        Act(ActionKind.Left, times: 9);
        Act(ActionKind.Ok, ActionPhase.Long);
        Act(ActionKind.Back);
        Act(ActionKind.Back);

        // Clicks, also on a variant and outside the row.
        var a = OskPanelModel.Rows[1][0];
        Click(a);
        Click(a);
        Act(ActionKind.Ok, ActionPhase.Long);
        Click(OskPanelModel.Rows[0][4]);
        Click(OskPanelModel.Rows[3][1]);
        Click(OskPanelModel.Rows[2][7]);
        Click(OskPanelModel.Rows[3][0]);
        Click(OskPanelModel.SymbolLayerRows[1][0]);
        Click(OskPanelModel.SymbolLayerRows[3][2]);

        // The next show starts as the first one did.
        port.Hide(new HideOsk(3, 1));
        port.Show(new ShowOsk(4, target, 2));
        Run();
        return steps;
    }

    private static string Describe(OskKey key) =>
        string.Create(CultureInfo.InvariantCulture, $"{key.Kind} '{key.Text}' r{key.Row} c{key.Column} x{key.CenterX} w{key.Width} {key.Layer}");

    private static string Describe(OskView view) =>
        $"layer {view.Layer}, focus [{Describe(view.Focus)}], variants [{string.Join("; ", view.Variants.Select(Describe))}], " +
        $"source [{(view.Source is { } source ? Describe(source) : "")}], hint {view.Hint}, slot {view.HintSlot}";

    private static string Describe(IOrchestratorMessage message) =>
        message is OskCloseRequested close ? $"close {close.ShowId} {close.Key}" : message.GetType().Name;

    private static string Fixture(string file)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "MediaStation.slnx")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder!.FullName, "tests", "fixtures", file);
    }

    private sealed class Surface(List<string> steps) : IOskSurface
    {
        public long Hwnd => 0x7777;

        public void Reposition() => steps.Add("reposition");

        public void Present(OskView view) => steps.Add($"present {Describe(view)}");

        public string? LoadedFontFamily() => "Roboto Flex";

        public string? LoadedBodyFontFamily() => "Roboto Flex";

        public event global::System.Action<OskPointerEvent>? Pointer;

        public void Raise(OskPointerEvent pointer) => Pointer?.Invoke(pointer);
    }

    private sealed class Visibility : IOskWindowVisibility
    {
        public event global::System.Action<long>? OskShowFailed
        {
            add { }
            remove { }
        }

        public void ShowOsk(long hwnd, long showId)
        {
        }

        public void HideOsk(long hwnd, long showId)
        {
        }
    }

    private sealed class Sinks(List<string> steps) : IWebTextSink, IForegroundTextSink
    {
        public void InsertText(string appId, string text) => steps.Add($"web type {appId} '{text}'");

        public void DeleteBackward(string appId) => steps.Add($"web delete {appId}");

        public void TypeText(long hwnd, string text) => steps.Add($"foreground type {hwnd} '{text}'");

        public void EraseBackward(long hwnd) => steps.Add($"foreground erase {hwnd}");
    }
}
