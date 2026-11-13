using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Shell;

/// <summary>What a key of the panel does when it is pressed.</summary>
public enum OskKeyKind
{
    /// <summary>A letter: OK types it.</summary>
    Letter,

    /// <summary>"Gotowe": OK closes the keyboard.</summary>
    Done,
}

/// <summary>
/// One key of the panel layout. <see cref="Text"/> is the typed character for a <see cref="OskKeyKind.Letter"/> and <c>null</c> for the others;
/// <see cref="Row"/> and <see cref="Column"/> place it in <see cref="OskPanelModel.Rows"/>. <see cref="CenterX"/> is the distance of its center from the
/// center of the panel in layout units (the geometry of the mockup: a row is centered), which is what vertical focus moves compare.
/// </summary>
public sealed record OskKey(OskKeyKind Kind, string? Text, int Row, int Column, double CenterX);

/// <summary>What one Action did to the panel: <see cref="Text"/> to type, a close request, or only a move of the key focus.</summary>
public readonly record struct OskStep(bool FocusChanged, string? Text, OskCloseKey? Close)
{
    public static OskStep Nothing => default;
}

/// <summary>
/// The key layout and the focus of the on-screen keyboard panel (AD-9, DESIGN <c>osk-key</c>), without any WPF type, so tests link it. Ticket 8.4 has
/// the QWERTY letters and "Gotowe"; "Usuń", "Spacja", "123" and the variants row come with ticket 8.5. The focus is one key (the <c>focus-pill</c>); a move
/// at an edge stays, and a vertical move picks the key whose center is closest to where the focus came from horizontally.
/// </summary>
public sealed class OskPanelModel
{
    /// <summary>Width of a letter key in layout units (mockup <c>--key-w</c>).</summary>
    public const double KeyWidth = 128;

    /// <summary>Width of the "Gotowe" key in layout units (mockup <c>.key.done</c>).</summary>
    public const double DoneKeyWidth = 260;

    /// <summary>Gap between keys in layout units (mockup <c>--key-gap</c>).</summary>
    public const double KeyGap = 12;

    private static readonly string[] LetterRows = ["qwertyuiop", "asdfghjkl", "zxcvbnm"];

    private double _anchorX;

    /// <summary>The rows of the panel, top to bottom; the last holds "Gotowe" only.</summary>
    public static IReadOnlyList<IReadOnlyList<OskKey>> Rows { get; } = BuildRows();

    /// <summary>The key with the focus.</summary>
    public OskKey Focus { get; private set; } = Rows[0][0];

    public OskPanelModel() => Reset();

    /// <summary>The focus goes to the first letter (<c>q</c>), the state of every show of the keyboard.</summary>
    public void Reset()
    {
        Focus = Rows[0][0];
        _anchorX = Focus.CenterX;
    }

    /// <summary>
    /// Applies one Action of the <c>osk</c> mode: arrows (<c>press</c>, <c>repeat</c>) move the focus, OK <c>press</c> types the letter or closes on "Gotowe",
    /// Back <c>press</c> asks to close. OK <c>long</c> does nothing here (the variants row is ticket 8.5), and so does everything else.
    /// </summary>
    public OskStep Apply(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        switch (action.Kind)
        {
            case ActionKind.Left or ActionKind.Right or ActionKind.Up or ActionKind.Down
                when action.Phase is ActionPhase.Press or ActionPhase.Repeat:
                return Move(action.Kind);
            case ActionKind.Ok when action.Phase == ActionPhase.Press:
                return Focus.Kind == OskKeyKind.Done
                    ? new OskStep(false, null, OskCloseKey.Done)
                    : new OskStep(false, Focus.Text, null);
            case ActionKind.Back when action.Phase == ActionPhase.Press:
                return new OskStep(false, null, OskCloseKey.Back);
            default:
                return OskStep.Nothing;
        }
    }

    private OskStep Move(ActionKind direction)
    {
        var row = Rows[Focus.Row];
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
                var next = Focus.Row + (direction == ActionKind.Up ? -1 : 1);
                if (next < 0 || next >= Rows.Count)
                {
                    return OskStep.Nothing;
                }

                target = Rows[next].MinBy(key => Math.Abs(key.CenterX - _anchorX))!;
                break;
        }

        Focus = target;
        return new OskStep(true, null, null);
    }

    private static List<IReadOnlyList<OskKey>> BuildRows()
    {
        var rows = new List<IReadOnlyList<OskKey>>();
        for (var r = 0; r < LetterRows.Length; r++)
        {
            var letters = LetterRows[r];
            var rowWidth = (letters.Length * KeyWidth) + ((letters.Length - 1) * KeyGap);
            var keys = new List<OskKey>();
            for (var c = 0; c < letters.Length; c++)
            {
                var center = (c * (KeyWidth + KeyGap)) + (KeyWidth / 2) - (rowWidth / 2);
                keys.Add(new OskKey(OskKeyKind.Letter, letters[c].ToString(), r, c, center));
            }

            rows.Add(keys);
        }

        rows.Add([new OskKey(OskKeyKind.Done, null, LetterRows.Length, 0, 0)]);
        return rows;
    }
}
