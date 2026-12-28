using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;

namespace MediaStation.App.Shell;

/// <summary>Jedna dostawa z <see cref="ShellOutbox.Drain"/>, w kolejności wysyłki.</summary>
public abstract record ShellDelivery
{
    /// <summary>Snapshot do wysłania (latest-wins).</summary>
    public sealed record SnapshotDelivery(ShellSnapshot Snapshot) : ShellDelivery;

    /// <summary>The settings values to send (latest wins, AD-26).</summary>
    public sealed record SettingsDelivery(ShellSettings Settings) : ShellDelivery;

    /// <summary>The state of the learning of the remote to send, after the settings (latest wins, AD-28).</summary>
    public sealed record LearningDelivery(ShellLearning Learning) : ShellDelivery;

    /// <summary>The computers of Moonlight and their games (latest wins), after the settings (AD-26, AD-29).</summary>
    public sealed record MoonlightDelivery(ShellMoonlight Moonlight) : ShellDelivery;

    /// <summary>The program list to send, after the settings and before the setting results (AD-26).</summary>
    public sealed record ProgramsDelivery(ShellPrograms Programs) : ShellDelivery;

    /// <summary>A program list that came before <c>ready</c>: it is not kept (AD-26).</summary>
    public sealed record DroppedPrograms(ShellPrograms Programs) : ShellDelivery;

    /// <summary>One <c>settingResult</c> to send.</summary>
    public sealed record SettingResultDelivery(SettingResult Result) : ShellDelivery;

    /// <summary>A <c>settingResult</c> that came before <c>ready</c>: it is not kept (AD-26).</summary>
    public sealed record DroppedSettingResult(SettingResult Result) : ShellDelivery;

    /// <summary>One <c>gameResult</c> to send, after the <c>moonlight</c> of the same step (AD-30).</summary>
    public sealed record GameResultDelivery(GameResult Result) : ShellDelivery;

    /// <summary>A <c>gameResult</c> that came before <c>ready</c>: it is not kept (AD-26).</summary>
    public sealed record DroppedGameResult(GameResult Result) : ShellDelivery;

    /// <summary>One message of a text field to send (AD-27).</summary>
    public sealed record TextDelivery(TextFieldMessage Message) : ShellDelivery;

    /// <summary>A message of a text field that came before <c>ready</c>: it is not kept (AD-27).</summary>
    public sealed record DroppedText(TextFieldMessage Message) : ShellDelivery;

    /// <summary><c>action</c> do wysłania.</summary>
    public sealed record ActionDelivery(Action Action) : ShellDelivery;

    /// <summary><c>action</c> odrzucona (<see cref="ShellOutbox.NotReady"/> albo <see cref="ShellOutbox.Stale"/>), bez buforowania.</summary>
    public sealed record DroppedAction(Action Action, string Reason) : ShellDelivery;
}

/// <summary>
/// Kolejka host → UI (AD-14, AD-16) bez WebView2 i Dispatchera: snapshot latest-wins oraz Actions w kolejności FIFO.
/// <c>Publish*</c> woła wątek Orchestratora (tylko pod lockiem, bez czekania na UI) i zwraca, czy trzeba zaplanować
/// <see cref="Drain"/> na wątku UI. Oczekujący snapshot idzie przed Actions, więc Action jest oceniana na stanie
/// z kroku lub nowszym. Action jest odrzucana, gdy UI nie zgłosił <c>ready</c> (od startu albo od ostatniej
/// nawigacji) lub jest starsza niż <see cref="MaxActionAgeMs"/>; nic nie jest buforowane do późniejszego <c>ready</c>.
/// A snapshot (DW-323) waits in the slot for <c>ready</c>. It is not delivered and not taken off the slot before that.
/// The page gets it in the answer to <c>ready</c> (<see cref="MarkReady"/>), so a delivered snapshot means the page said <c>ready</c>.
/// </summary>
public sealed class ShellOutbox
{
    /// <summary>Powód odrzucenia: brak <c>ready</c> od startu lub od ostatniej nawigacji.</summary>
    public const string NotReady = "notReady";

    /// <summary>Powód odrzucenia: Action starsza niż <see cref="MaxActionAgeMs"/>.</summary>
    public const string Stale = "stale";

    /// <summary>Maksymalny wiek Action w chwili wysyłki (jedna wartość z <see cref="ActionAge.MaxMs"/>, wspólna z panelem OSK, AD-16).</summary>
    public const long MaxActionAgeMs = ActionAge.MaxMs;

    private readonly object _gate = new();
    private readonly LatestSnapshotSlot _slot;
    private readonly Func<long> _nowMs;
    private readonly Queue<Action> _actions = new();
    private readonly Queue<SettingResult> _results = new();
    private readonly Queue<GameResult> _gameResults = new();
    private readonly Queue<TextFieldMessage> _texts = new();
    private ShellSettings? _settings;
    private bool _settingsPending;
    private ShellLearning? _learning;
    private bool _learningPending;
    private ShellPrograms? _programs;
    private ShellMoonlight? _moonlight;
    private bool _moonlightPending;

    // One flag for the settings, the program list, the setting and game results, the text messages and the Actions: at most one planned Drain for them.
    private bool _flushScheduled;
    private bool _ready;

    /// <param name="initial">Snapshot startowy, odsyłany na <c>ready</c> przed pierwszą publikacją.</param>
    /// <param name="nowMs">
    /// Zegar w milisekundach o tej samej skali co <see cref="Action.TsMono"/> (ms od startu systemu, jak <c>time</c> hooka LL).
    /// Wiek liczony jest modulo 2^32, bo <c>TsMono</c> pochodzi z 32-bitowego licznika.
    /// </param>
    public ShellOutbox(ShellSnapshot initial, Func<long> nowMs)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(nowMs);

        _slot = new LatestSnapshotSlot(initial);
        _nowMs = nowMs;
    }

    /// <summary>Najnowszy snapshot, także przed pierwszą publikacją; odpowiedź na <c>ready</c>.</summary>
    public ShellSnapshot Latest => _slot.Latest;

    /// <summary>Zapisuje najnowszy snapshot; <c>true</c>, gdy wywołujący ma zaplanować <see cref="Drain"/>.</summary>
    public bool PublishSnapshot(ShellSnapshot snapshot) => _slot.Publish(snapshot);

    /// <summary>Dokłada Action na koniec kolejki; <c>true</c>, gdy wywołujący ma zaplanować <see cref="Drain"/>.</summary>
    public bool PublishAction(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        lock (_gate)
        {
            _actions.Enqueue(action);
            return ScheduleLocked();
        }
    }

    /// <summary>The latest settings values, or <c>null</c> before the first; the answer to <c>ready</c> together with the snapshot.</summary>
    public ShellSettings? LatestSettings
    {
        get
        {
            lock (_gate)
            {
                return _settings;
            }
        }
    }

    /// <summary>Keeps the latest settings values; <c>true</c> when the caller must plan a <see cref="Drain"/>.</summary>
    public bool PublishSettings(ShellSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        lock (_gate)
        {
            _settings = settings;
            _settingsPending = true;
            return ScheduleLocked();
        }
    }

    /// <summary>The latest <c>learning</c> message, or <c>null</c> before the first; the answer to <c>ready</c> after the settings.</summary>
    public ShellLearning? LatestLearning
    {
        get
        {
            lock (_gate)
            {
                return _learning;
            }
        }
    }

    /// <summary>Keeps the latest <c>learning</c> message; <c>true</c> when the caller must plan a <see cref="Drain"/>.</summary>
    public bool PublishLearning(ShellLearning learning)
    {
        ArgumentNullException.ThrowIfNull(learning);

        lock (_gate)
        {
            _learning = learning;
            _learningPending = true;
            return ScheduleLocked();
        }
    }

    /// <summary>The latest content of the screen of a computer, or <c>null</c> before the first; the answer to <c>ready</c> together with the snapshot.</summary>
    public ShellMoonlight? LatestMoonlight
    {
        get
        {
            lock (_gate)
            {
                return _moonlight;
            }
        }
    }

    /// <summary>Keeps the latest content of the screen of a computer; <c>true</c> when the caller must plan a <see cref="Drain"/>.</summary>
    public bool PublishMoonlight(ShellMoonlight moonlight)
    {
        ArgumentNullException.ThrowIfNull(moonlight);

        lock (_gate)
        {
            _moonlight = moonlight;
            _moonlightPending = true;
            return ScheduleLocked();
        }
    }

    /// <summary>Keeps the newest program list; <c>true</c> when the caller must plan a <see cref="Drain"/>.</summary>
    public bool PublishPrograms(ShellPrograms programs)
    {
        ArgumentNullException.ThrowIfNull(programs);

        lock (_gate)
        {
            _programs = programs;
            return ScheduleLocked();
        }
    }

    /// <summary>Adds one <c>settingResult</c>; <c>true</c> when the caller must plan a <see cref="Drain"/>.</summary>
    public bool PublishSettingResult(SettingResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        lock (_gate)
        {
            _results.Enqueue(result);
            return ScheduleLocked();
        }
    }

    /// <summary>Adds one <c>gameResult</c>; <c>true</c> when the caller must plan a <see cref="Drain"/>.</summary>
    public bool PublishGameResult(GameResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        lock (_gate)
        {
            _gameResults.Enqueue(result);
            return ScheduleLocked();
        }
    }

    /// <summary>Adds one message of a text field, FIFO; <c>true</c> when the caller must plan a <see cref="Drain"/>.</summary>
    public bool PublishText(TextFieldMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        lock (_gate)
        {
            _texts.Enqueue(message);
            return ScheduleLocked();
        }
    }

    private bool ScheduleLocked()
    {
        if (_flushScheduled)
        {
            return false;
        }

        _flushScheduled = true;
        return true;
    }

    /// <summary>
    /// UI said <c>ready</c>: from now on snapshots and Actions are delivered. Returns the latest snapshot, the answer to
    /// <c>ready</c> (DW-323). A snapshot that waited in the slot for the page is taken off the slot here, before
    /// <see cref="Latest"/> is read, so the page gets it once, with the answer; the wrong order could lose a publication, and no
    /// <c>TakePending</c> would leave the flush flag set, so no later <c>Publish</c> would ask for a flush.
    /// </summary>
    public ShellSnapshot MarkReady()
    {
        lock (_gate)
        {
            _ready = true;
            _settingsPending = false;
            _learningPending = false;
            _moonlightPending = false;
            _slot.TakePending();
            return _slot.Latest;
        }
    }

    /// <summary>Nawigacja strony (<c>NavigationStarting</c>): Actions są odrzucane do kolejnego <c>ready</c>.</summary>
    public void MarkNavigated()
    {
        lock (_gate)
        {
            _ready = false;
        }
    }

    /// <summary>Takes all that waits: the snapshot, the settings, the computers of Moonlight, the program list, the setting results, the game results, the text messages and then the Actions, each in the order of publication (AD-26).</summary>
    public IReadOnlyList<ShellDelivery> Drain()
    {
        // Kolejność jest istotna: Orchestrator publikuje snapshot kroku przed jego Action, więc Actions zabrane
        // jako pierwsze mają snapshot swojego kroku już w slocie (albo już dostarczony). Odwrotna kolejność
        // pozwoliłaby wyprzedzić snapshot przez Action opublikowane między tymi dwoma krokami.
        // The snapshot is taken only while the page is ready (DW-323): before the first `ready` and after an allowed main-frame
        // navigation it stays in the slot, and `MarkReady` hands it to the page. The take is inside the lock, so a navigation
        // cannot slip between the read of `_ready` and the take.
        Action[] actions;
        SettingResult[] results;
        TextFieldMessage[] texts;
        GameResult[] gameResults;
        bool ready;
        ShellSettings? settings = null;
        ShellLearning? learning = null;
        ShellMoonlight? moonlight = null;
        ShellSnapshot? snapshot = null;
        ShellPrograms? programs;
        lock (_gate)
        {
            actions = [.. _actions];
            _actions.Clear();
            results = [.. _results];
            _results.Clear();
            gameResults = [.. _gameResults];
            _gameResults.Clear();
            texts = [.. _texts];
            _texts.Clear();
            programs = _programs;
            _programs = null;
            _flushScheduled = false;
            ready = _ready;
            if (ready)
            {
                if (_settingsPending)
                {
                    settings = _settings;
                    _settingsPending = false;
                }

                if (_learningPending)
                {
                    learning = _learning;
                    _learningPending = false;
                }

                if (_moonlightPending)
                {
                    moonlight = _moonlight;
                    _moonlightPending = false;
                }

                snapshot = _slot.TakePending();
            }
        }

        var deliveries = new List<ShellDelivery>();
        if (snapshot is not null)
        {
            deliveries.Add(new ShellDelivery.SnapshotDelivery(snapshot));
        }

        if (settings is not null)
        {
            deliveries.Add(new ShellDelivery.SettingsDelivery(settings));
        }

        if (learning is not null)
        {
            deliveries.Add(new ShellDelivery.LearningDelivery(learning));
        }

        if (moonlight is not null)
        {
            deliveries.Add(new ShellDelivery.MoonlightDelivery(moonlight));
        }

        if (programs is not null)
        {
            deliveries.Add(ready ? new ShellDelivery.ProgramsDelivery(programs) : new ShellDelivery.DroppedPrograms(programs));
        }

        foreach (var result in results)
        {
            deliveries.Add(ready ? new ShellDelivery.SettingResultDelivery(result) : new ShellDelivery.DroppedSettingResult(result));
        }

        foreach (var result in gameResults)
        {
            deliveries.Add(ready ? new ShellDelivery.GameResultDelivery(result) : new ShellDelivery.DroppedGameResult(result));
        }

        foreach (var text in texts)
        {
            deliveries.Add(ready ? new ShellDelivery.TextDelivery(text) : new ShellDelivery.DroppedText(text));
        }

        var now = _nowMs();
        foreach (var action in actions)
        {
            if (!ready)
            {
                deliveries.Add(new ShellDelivery.DroppedAction(action, NotReady));
            }
            else if (ActionAge.IsStale(now, action.TsMono))
            {
                deliveries.Add(new ShellDelivery.DroppedAction(action, Stale));
            }
            else
            {
                deliveries.Add(new ShellDelivery.ActionDelivery(action));
            }
        }

        return deliveries;
    }
}
