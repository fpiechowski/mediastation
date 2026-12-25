using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Shell;

/// <summary>The layer of the panel that is drawn: the letters, or "123" with the digits and <c>@ . _ -</c>.</summary>
public enum OskLayer
{
    /// <summary>The QWERTY letters (the layer of every show).</summary>
    Letters,

    /// <summary>The digits and <c>@ . _ -</c>, reached with the "123" key and left with "abc".</summary>
    Symbols,
}

/// <summary>What a key of the panel does when it is pressed.</summary>
public enum OskKeyKind
{
    /// <summary>A letter: OK types it, long OK opens its variants row when it has one.</summary>
    Letter,

    /// <summary>A digit or <c>@ . _ -</c>: OK types it, long OK does nothing.</summary>
    Symbol,

    /// <summary>"Usuń": OK deletes the character before the caret; long OK deletes one and starts a series that the OK <c>repeat</c> goes on with (AD-8, ticket 8.16).</summary>
    Delete,

    /// <summary>"Spacja": OK types a space.</summary>
    Space,

    /// <summary>"123" on the letters layer and "abc" on the other: OK switches the layer.</summary>
    Layer,

    /// <summary>"Gotowe": OK closes the keyboard.</summary>
    Done,

    /// <summary>A key of the variants row: OK types it and closes the row.</summary>
    Variant,

    /// <summary>"Aa" of the name row: OK turns the capital for the next letter on or off (AD-27, "Dodatkowy rząd").</summary>
    Case,
}

/// <summary>The row above the letters that a field of MediaStation asks for (AD-27, DESIGN <c>osk-extra-row</c>); none over every other target.</summary>
public enum OskExtraRow
{
    None,

    /// <summary>The row of a name: <c>Aa</c>, <c>-</c>, <c>.</c> and <c>'</c>.</summary>
    Name,

    /// <summary>
    /// The row of an address (AD-27): <c>.</c> <c>/</c> <c>-</c> <c>:</c> <c>?</c> <c>=</c> <c>&amp;</c> and the two endings of the language, <c>.pl</c> <c>.com</c>
    /// in Polish and <c>.com</c> <c>.net</c> in English. It has no <c>Aa</c> and no count of the length.
    /// </summary>
    Address,
}

/// <summary>
/// One key of the panel layout. <see cref="Text"/> is the typed character for a <see cref="OskKeyKind.Letter"/>, <see cref="OskKeyKind.Symbol"/> and
/// <see cref="OskKeyKind.Variant"/> and <c>null</c> for the others; <see cref="Row"/> and <see cref="Column"/> place it in the rows of its
/// <see cref="Layer"/> (a variant sits in row <see cref="OskPanelModel.VariantsRow"/>, above them). <see cref="CenterX"/> is the distance of its center from the
/// center of the panel in layout units (the geometry of the mockup: a row is centered), which is what vertical focus moves compare.
/// </summary>
public sealed record OskKey(OskKeyKind Kind, string? Text, int Row, int Column, double CenterX, OskLayer Layer = OskLayer.Letters)
{
    /// <summary>Width of the key in layout units (mockup: <c>--key-w</c>, <c>.key.wide</c>, <c>.key.space</c>, <c>.key.done</c>).</summary>
    public double Width => OskPanelModel.WidthOf(Kind);

    /// <summary>Whether long OK on the key opens a variants row (the mark of the variants, DESIGN <c>osk-key</c>).</summary>
    public bool HasVariants => Kind == OskKeyKind.Letter && Text is { } letter && OskVariants.For(letter).Count > 0;
}

/// <summary>
/// What one Action did to the panel: <see cref="Text"/> to type, a character to <see cref="Delete"/>, a close request, or only a move of the key focus.
/// <see cref="FocusChanged"/> is also set when the layer or the variants row changed, because each of those moves the focus to another key, and when the
/// capital of <c>Aa</c> turned on or off, because the labels of the letters change: in each case the window draws again.
/// </summary>
public readonly record struct OskStep(bool FocusChanged, string? Text, OskCloseKey? Close, bool Delete = false)
{
    public static OskStep Nothing => default;
}

/// <summary>
/// What the window draws: the layer, the key with the focus (the <c>focus-pill</c>), with a variants row open its keys and the key they came from, and
/// <see cref="Hint"/>, the line of the keyboard without a field. No text of the field is in it, only the layout (AD-9, AD-13).
/// <see cref="HintSlot"/> says the strip of the hint stays reserved for the whole show, also after the hint went (a late <c>SetOskTarget</c>, DW-300): the window
/// keeps its height, so the cursor clip, which lies in the window, does not shrink under the cursor.
/// </summary>
public sealed record OskView(OskLayer Layer, OskKey Focus, IReadOnlyList<OskKey> Variants, OskKey? Source, bool Hint = false, bool HintSlot = false)
{
    /// <summary>The row above the letters; the window draws it in the place where the variants row opens.</summary>
    public OskExtraRow ExtraRow { get; init; }

    /// <summary>The keys of <see cref="ExtraRow"/> in <see cref="Layer"/>; empty without a row.</summary>
    public IReadOnlyList<OskKey> ExtraKeys { get; init; } = [];

    /// <summary>Whether <c>Aa</c> is on: the letters and the variants are drawn and typed as capitals. The keys keep their lower-case identity.</summary>
    public bool Caps { get; init; }

    /// <summary>Whether the variants row is open.</summary>
    public bool VariantsOpen => Variants.Count > 0;
}

/// <summary>The Polish variants of a letter of the keyboard (EXPERIENCE, OSK 4): <c>a c e l n o s z</c> have them, the other keys do not.</summary>
public static class OskVariants
{
    private static readonly Dictionary<string, IReadOnlyList<string>> Table = new(StringComparer.Ordinal)
    {
        ["a"] = ["ą"],
        ["c"] = ["ć"],
        ["e"] = ["ę"],
        ["l"] = ["ł"],
        ["n"] = ["ń"],
        ["o"] = ["ó"],
        ["s"] = ["ś"],
        ["z"] = ["ź", "ż"],
    };

    /// <summary>The variants of <paramref name="letter"/>, in the order they are drawn; empty when it has none.</summary>
    public static IReadOnlyList<string> For(string letter) => Table.TryGetValue(letter, out var variants) ? variants : [];
}

/// <summary>
/// The key layout and the focus of the on-screen keyboard panel (AD-9, DESIGN <c>osk-key</c>), without any WPF type, so tests link it. Two layers (letters,
/// "123"), the special keys "Usuń", "Spacja", the layer key and "Gotowe", and the variants row are all state of this model; the window only draws it. The focus
/// is one key (the <c>focus-pill</c>); a move at an edge stays, and a vertical move picks the key whose center is closest to where the focus came from
/// horizontally.
/// </summary>
public sealed class OskPanelModel
{
    /// <summary>Width of a letter key in layout units (mockup <c>--key-w</c>).</summary>
    public const double KeyWidth = 128;

    /// <summary>Width of "Usuń" and of the layer key in layout units (mockup <c>.key.wide</c>).</summary>
    public const double ActionKeyWidth = 200;

    /// <summary>Width of "Spacja" in layout units (mockup <c>.key.space</c>).</summary>
    public const double SpaceKeyWidth = 904;

    /// <summary>Width of the "Gotowe" key in layout units (mockup <c>.key.done</c>).</summary>
    public const double DoneKeyWidth = 260;

    /// <summary>Gap between keys in layout units (mockup <c>--key-gap</c>).</summary>
    public const double KeyGap = 12;

    /// <summary>The <see cref="OskKey.Row"/> of the keys of the variants row, which is above the rows of the layer.</summary>
    public const int VariantsRow = -1;

    /// <summary>The <see cref="OskKey.Row"/> of the keys of the extra row (<see cref="OskExtraRow"/>), above the rows of the layer.</summary>
    public const int ExtraRowIndex = -2;

    private static readonly string[] LetterRows = ["qwertyuiop", "asdfghjkl", "zxcvbnm"];
    private static readonly string[] SymbolRows = ["1234567890", "@._-"];
    private static readonly IReadOnlyList<IReadOnlyList<OskKey>> LettersLayer = BuildLayer(OskLayer.Letters);
    private static readonly IReadOnlyList<IReadOnlyList<OskKey>> SymbolsLayer = BuildLayer(OskLayer.Symbols);
    private static readonly IReadOnlyList<OskKey> NameRowOfLetters = BuildNameRow(OskLayer.Letters);
    private static readonly IReadOnlyList<OskKey> NameRowOfSymbols = BuildNameRow(OskLayer.Symbols);
    private static readonly string[] AddressSigns = [".", "/", "-", ":", "?", "=", "&"];
    private static readonly IReadOnlyList<OskKey> PolishAddressRowOfLetters = BuildAddressRow(OskLayer.Letters, ".pl", ".com");
    private static readonly IReadOnlyList<OskKey> PolishAddressRowOfSymbols = BuildAddressRow(OskLayer.Symbols, ".pl", ".com");
    private static readonly IReadOnlyList<OskKey> EnglishAddressRowOfLetters = BuildAddressRow(OskLayer.Letters, ".com", ".net");
    private static readonly IReadOnlyList<OskKey> EnglishAddressRowOfSymbols = BuildAddressRow(OskLayer.Symbols, ".com", ".net");

    private OskExtraRow _extraRow;

    // The language of the endings of the address row, fixed for the show.
    private SettingsLanguage _language;

    // The length of the text of the field as the panel counts it, from the length at the show: `null` without the row of a name, and after a physical keyboard typed,
    // when the panel cannot know it. The panel never sees the text.
    private int? _length;
    private int _limit;
    private bool _caps;

    private double _anchorX;
    private IReadOnlyList<OskKey> _variants = [];
    private OskKey? _source;

    // True from a long OK on "Usuń" until the focus changes (AD-8, "Przytrzymanie w `osk`"): the OK repeats delete only inside this series. The model has no clock;
    // the repeats come from InputHub as Actions, and the series of the mouse lives in the controller.
    private bool _okSeries;

    /// <summary>The rows of the letters layer, top to bottom: three of letters (the last with "Usuń") and the row of "123", "Spacja" and "Gotowe".</summary>
    public static IReadOnlyList<IReadOnlyList<OskKey>> Rows => LettersLayer;

    /// <summary>The rows of the "123" layer, top to bottom: digits, <c>@ . _ -</c>, "Usuń" alone and the row of "abc", "Spacja" and "Gotowe".</summary>
    public static IReadOnlyList<IReadOnlyList<OskKey>> SymbolLayerRows => SymbolsLayer;

    /// <summary>The key with the focus.</summary>
    public OskKey Focus { get; private set; } = LettersLayer[0][0];

    /// <summary>The layer that is drawn.</summary>
    public OskLayer Layer { get; private set; } = OskLayer.Letters;

    /// <summary>What the window draws now.</summary>
    public OskView View => new(Layer, Focus, _variants, _source) { ExtraRow = _extraRow, ExtraKeys = CurrentExtraRow(), Caps = _caps };

    public OskPanelModel() => Reset();

    /// <summary>The rows of <paramref name="layer"/>.</summary>
    public static IReadOnlyList<IReadOnlyList<OskKey>> RowsOf(OskLayer layer) => layer == OskLayer.Letters ? LettersLayer : SymbolsLayer;

    /// <summary>The keys of the extra row in <paramref name="layer"/>; empty without one. Only the address row depends on <paramref name="language"/>.</summary>
    public static IReadOnlyList<OskKey> ExtraRowOf(OskExtraRow extraRow, OskLayer layer, SettingsLanguage language = SettingsLanguage.Pl) => extraRow switch
    {
        OskExtraRow.Name => layer == OskLayer.Letters ? NameRowOfLetters : NameRowOfSymbols,
        OskExtraRow.Address when language == SettingsLanguage.En => layer == OskLayer.Letters ? EnglishAddressRowOfLetters : EnglishAddressRowOfSymbols,
        OskExtraRow.Address => layer == OskLayer.Letters ? PolishAddressRowOfLetters : PolishAddressRowOfSymbols,
        _ => [],
    };

    private IReadOnlyList<OskKey> CurrentExtraRow() => ExtraRowOf(_extraRow, Layer, _language);

    /// <summary>Width of a key of <paramref name="kind"/> in layout units.</summary>
    public static double WidthOf(OskKeyKind kind) => kind switch
    {
        OskKeyKind.Delete or OskKeyKind.Layer => ActionKeyWidth,
        OskKeyKind.Space => SpaceKeyWidth,
        OskKeyKind.Done => DoneKeyWidth,
        _ => KeyWidth,
    };

    /// <summary>
    /// The letters layer with the focus on the first letter (<c>q</c>) and no variants row, the state of every show of the keyboard. With the row of a name,
    /// <paramref name="length"/> is the length of the text of the field at the show and <paramref name="limit"/> the most the field takes; <c>Aa</c> is on in an
    /// empty field. <paramref name="language"/> picks the endings of the address row.
    /// </summary>
    public void Reset(OskExtraRow extraRow = OskExtraRow.None, int length = 0, int limit = int.MaxValue, SettingsLanguage language = SettingsLanguage.Pl)
    {
        _extraRow = extraRow;
        _language = language;
        _length = extraRow == OskExtraRow.Name ? length : null;
        _limit = limit;
        _caps = _length == 0;
        _okSeries = false;
        Layer = OskLayer.Letters;
        _variants = [];
        _source = null;
        Focus = LettersLayer[0][0];
        _anchorX = Focus.CenterX;
    }

    /// <summary>
    /// Applies one Action of the <c>osk</c> mode: arrows (<c>press</c>, <c>repeat</c>) move the focus, OK <c>press</c> types, deletes, switches the layer or closes
    /// on "Gotowe", or types a variant and closes the row; OK <c>long</c> on a letter with variants opens the row (the letter is not typed), and on "Usuń" deletes
    /// one character and starts a series, which each OK <c>repeat</c> goes on with until the focus changes (AD-8, ticket 8.16); Back <c>press</c>
    /// closes the row, or without one asks to close the keyboard. Everything else does nothing.
    /// </summary>
    public OskStep Apply(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return Track(Decide(action));
    }

    private OskStep Decide(Action action)
    {
        switch (action.Kind)
        {
            case ActionKind.Left or ActionKind.Right or ActionKind.Up or ActionKind.Down
                when action.Phase is ActionPhase.Press or ActionPhase.Repeat:
                return Move(action.Kind);
            case ActionKind.Ok when action.Phase == ActionPhase.Press:
                return Press();
            case ActionKind.Ok when action.Phase == ActionPhase.Long:
                return LongOk();
            case ActionKind.Ok when action.Phase == ActionPhase.Repeat:
                return _okSeries && Focus.Kind == OskKeyKind.Delete ? new OskStep(false, null, null, Delete: true) : OskStep.Nothing;
            case ActionKind.Back when action.Phase == ActionPhase.Press:
                _okSeries = false;
                return _source is not null ? CloseVariants(null) : new OskStep(false, null, OskCloseKey.Back);
            default:
                return OskStep.Nothing;
        }
    }

    /// <summary>
    /// A long click of the cursor on <paramref name="key"/> (the button held past the threshold, AD-8, ticket 8.16): the focus goes to the key, then the key takes
    /// the step of a long OK: a letter with variants opens its row, "Usuń" deletes one character, any other key does nothing. The series of the mouse on "Usuń"
    /// is the controller's, so no OK series starts here. Over a key the cursor cannot act on (<see cref="CanPoint"/>) nothing happens.
    /// </summary>
    public OskStep LongClick(OskKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (!CanPoint(key))
        {
            return OskStep.Nothing;
        }

        var moved = PointAt(key);
        if (key.Kind == OskKeyKind.Delete)
        {
            return Track(new OskStep(moved.FocusChanged, null, null, Delete: true));
        }

        var step = OpenVariants();
        return new OskStep(moved.FocusChanged || step.FocusChanged, null, null);
    }

    private OskStep LongOk()
    {
        if (Focus.Kind == OskKeyKind.Delete)
        {
            _okSeries = true;
            return new OskStep(false, null, null, Delete: true);
        }

        return OpenVariants();
    }

    /// <summary>
    /// Whether the cursor can act on <paramref name="key"/> now (AD-9, "Wskaźnik"): with the variants row open only its keys, otherwise the keys of the layer
    /// that is drawn. A key of the hidden layer or of a row that is closed is not under the cursor, whatever the window reports.
    /// </summary>
    public bool CanPoint(OskKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (_source is not null)
        {
            return _variants.Contains(key);
        }

        if (key.Row == ExtraRowIndex)
        {
            return CurrentExtraRow().Contains(key);
        }

        var rows = RowsOf(Layer);
        return key.Layer == Layer && key.Row >= 0 && key.Row < rows.Count && key.Column >= 0 && key.Column < rows[key.Row].Count && rows[key.Row][key.Column] == key;
    }

    /// <summary>
    /// The cursor moved over <paramref name="key"/>: the focus goes there (the one <c>focus-pill</c>). Over a key it cannot act on (<see cref="CanPoint"/>) or the
    /// key that already has the focus nothing changes. The Action focus moves keep working, so the cursor and the D-pad share the one focus.
    /// </summary>
    public OskStep PointAt(OskKey key)
    {
        if (!CanPoint(key) || key == Focus)
        {
            return OskStep.Nothing;
        }

        _okSeries = false;
        Focus = key;
        _anchorX = key.CenterX;
        return new OskStep(true, null, null);
    }

    /// <summary>
    /// A click on <paramref name="key"/> (the button was released on the key it was pressed on): the focus goes to the key and it acts like OK <c>press</c>.
    /// With the variants row open a click on a variant types it and closes the row, and a click on any other key closes the row without typing (AD-9).
    /// </summary>
    public OskStep Click(OskKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (_source is not null && !CanPoint(key))
        {
            return CloseVariants(null);
        }

        if (!CanPoint(key))
        {
            return OskStep.Nothing;
        }

        var moved = PointAt(key);
        var pressed = Track(Press());
        return new OskStep(moved.FocusChanged || pressed.FocusChanged, pressed.Text, pressed.Close, pressed.Delete);
    }

    /// <summary>
    /// A physical keyboard typed into the field (AD-27, "Klawiatura fizyczna"): the focus goes to "Gotowe", so Enter finishes, and the variants row closes. The
    /// panel does not know the length of the text from now on, so only a space turns <c>Aa</c> on.
    /// </summary>
    public OskStep FocusDone()
    {
        _okSeries = false;
        _source = null;
        _variants = [];
        _length = null;
        _caps = false;
        Focus = RowsOf(Layer)[^1][^1];
        _anchorX = Focus.CenterX;
        return new OskStep(true, null, null);
    }

    /// <summary>
    /// What a step does to the capital and to the length of the field (AD-27, "Dodatkowy rząd"): a capital goes to the next letter or variant and then turns
    /// off; a space turns it on, and so does a deletion that empties the field; a sign and a digit leave it. Without the row of a name the step is as it is.
    /// </summary>
    private OskStep Track(OskStep step)
    {
        if (_extraRow != OskExtraRow.Name)
        {
            return step;
        }

        var caps = _caps;
        var text = step.Text;
        if (text is not null)
        {
            if (char.IsLetter(text, 0))
            {
                text = caps ? text.ToUpperInvariant() : text;
                _caps = false;
            }
            else if (text == " ")
            {
                _caps = true;
            }

            // The field takes no character past its limit, so the count stops there too.
            _length = _length is { } typed ? Math.Min(typed + 1, _limit) : null;
        }

        if (step.Delete && _length is { } length)
        {
            _length = Math.Max(length - 1, 0);
            _caps |= _length == 0;
        }

        return step with { Text = text, FocusChanged = step.FocusChanged || _caps != caps };
    }

    private OskStep Press()
    {
        switch (Focus.Kind)
        {
            case OskKeyKind.Done:
                return new OskStep(false, null, OskCloseKey.Done);
            case OskKeyKind.Delete:
                return new OskStep(false, null, null, Delete: true);
            case OskKeyKind.Space:
                return new OskStep(false, " ", null);
            case OskKeyKind.Layer:
                _okSeries = false;
                Layer = Layer == OskLayer.Letters ? OskLayer.Symbols : OskLayer.Letters;
                Focus = RowsOf(Layer)[^1][0];
                _anchorX = Focus.CenterX;
                return new OskStep(true, null, null);
            case OskKeyKind.Variant:
                return CloseVariants(Focus.Text);
            case OskKeyKind.Case:
                _okSeries = false;
                _caps = !_caps;
                return new OskStep(true, null, null);
            default:
                return new OskStep(false, Focus.Text, null);
        }
    }

    private OskStep OpenVariants()
    {
        if (_source is not null || !Focus.HasVariants)
        {
            return OskStep.Nothing;
        }

        // Every variant stands in the column of the key it came from, the next ones one key step to the right (the mockup).
        _okSeries = false;
        _source = Focus;
        _variants = OskVariants.For(Focus.Text!)
            .Select((variant, index) => new OskKey(OskKeyKind.Variant, variant, VariantsRow, index, Focus.CenterX + (index * (KeyWidth + KeyGap)), Layer))
            .ToList();
        Focus = _variants[0];
        return new OskStep(true, null, null);
    }

    /// <summary>Closes the variants row; the focus goes back to the key it was opened on. <paramref name="text"/> is the variant that was chosen, or <c>null</c> for Back.</summary>
    private OskStep CloseVariants(string? text)
    {
        _okSeries = false;
        Focus = _source!;
        _anchorX = Focus.CenterX;
        _source = null;
        _variants = [];
        return new OskStep(true, text, null);
    }

    private OskStep Move(ActionKind direction)
    {
        if (_source is not null)
        {
            return MoveInVariants(direction);
        }

        // The rows as drawn, top to bottom: the extra row, when there is one, is above the rows of the layer.
        var extra = CurrentExtraRow();
        var offset = extra.Count > 0 ? 1 : 0;
        IReadOnlyList<IReadOnlyList<OskKey>> rows = offset == 0 ? RowsOf(Layer) : [extra, .. RowsOf(Layer)];
        var at = Focus.Row == ExtraRowIndex ? 0 : Focus.Row + offset;
        var row = rows[at];
        OskKey target;
        switch (direction)
        {
            case ActionKind.Left or ActionKind.Right:
                var column = Focus.Column + (direction == ActionKind.Left ? -1 : 1);
                if (column < 0 || column >= row.Count)
                {
                    return OskStep.Nothing;
                }

                target = row[column];
                _anchorX = target.CenterX;
                break;
            default:
                var next = at + (direction == ActionKind.Up ? -1 : 1);
                if (next < 0 || next >= rows.Count)
                {
                    return OskStep.Nothing;
                }

                target = rows[next].MinBy(key => Math.Abs(key.CenterX - _anchorX))!;
                break;
        }

        _okSeries = false;
        Focus = target;
        return new OskStep(true, null, null);
    }

    /// <summary>In the variants row only left and right move; the focus stays at the ends and up and down do nothing.</summary>
    private OskStep MoveInVariants(ActionKind direction)
    {
        if (direction is not (ActionKind.Left or ActionKind.Right))
        {
            return OskStep.Nothing;
        }

        var column = Focus.Column + (direction == ActionKind.Left ? -1 : 1);
        if (column < 0 || column >= _variants.Count)
        {
            return OskStep.Nothing;
        }

        _okSeries = false;
        Focus = _variants[column];
        return new OskStep(true, null, null);
    }

    private static List<IReadOnlyList<OskKey>> BuildLayer(OskLayer layer)
    {
        var letters = layer == OskLayer.Letters;
        var rows = new List<IReadOnlyList<OskKey>>();
        var characters = letters ? LetterRows : SymbolRows;
        for (var r = 0; r < characters.Length; r++)
        {
            var kinds = characters[r].Select(c => (Kind: letters ? OskKeyKind.Letter : OskKeyKind.Symbol, Text: (string?)c.ToString())).ToList();
            if (letters && r == characters.Length - 1)
            {
                kinds.Add((OskKeyKind.Delete, null));
            }

            rows.Add(Place(layer, r, kinds));
        }

        // "Usuń" of the digits layer stands alone below the symbols, so both layers have four rows and the same window height.
        if (!letters)
        {
            rows.Add(Place(layer, rows.Count, [(OskKeyKind.Delete, null)]));
        }

        rows.Add(Place(layer, rows.Count, [(OskKeyKind.Layer, null), (OskKeyKind.Space, null), (OskKeyKind.Done, null)]));
        return rows;
    }

    private static List<OskKey> BuildNameRow(OskLayer layer) =>
        Place(layer, ExtraRowIndex, [(OskKeyKind.Case, null), (OskKeyKind.Symbol, "-"), (OskKeyKind.Symbol, "."), (OskKeyKind.Symbol, "'")]);

    private static List<OskKey> BuildAddressRow(OskLayer layer, string firstEnding, string secondEnding) =>
        Place(layer, ExtraRowIndex, [.. AddressSigns.Append(firstEnding).Append(secondEnding).Select(static text => (OskKeyKind.Symbol, (string?)text))]);

    /// <summary>Puts the keys in one centered row: each key has the width of its kind and the keys are <see cref="KeyGap"/> apart.</summary>
    private static List<OskKey> Place(OskLayer layer, int row, IReadOnlyList<(OskKeyKind Kind, string? Text)> keys)
    {
        var rowWidth = keys.Sum(key => WidthOf(key.Kind)) + ((keys.Count - 1) * KeyGap);
        var placed = new List<OskKey>();
        var left = -rowWidth / 2;
        for (var c = 0; c < keys.Count; c++)
        {
            var width = WidthOf(keys[c].Kind);
            placed.Add(new OskKey(keys[c].Kind, keys[c].Text, row, c, left + (width / 2), layer));
            left += width + KeyGap;
        }

        return placed;
    }
}
