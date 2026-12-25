using System.Text.Json.Serialization;

namespace MediaStation.Core.Contracts;

/// <summary>
/// One message of a text field, Core → Shell (AD-26, AD-27). The envelope <c>type</c> is the camelCase name of the record; the names are reserved in
/// <see cref="Envelope"/>, like <c>settings</c>. The Shell takes them in order and once; a message before <c>ready</c> is dropped.
/// </summary>
public abstract record TextFieldMessage(long ShowId);

/// <summary>The keyboard of <see cref="TextFieldMessage.ShowId"/> opened over the field: the Shell keeps the id for the messages that follow.</summary>
public sealed record TextOpen(long ShowId, OskTextField Field) : TextFieldMessage(ShowId);

/// <summary>One typed character at the caret of the field. It goes from the thread of the keyboard window, outside the Orchestrator queue.</summary>
public sealed record TextInsert(long ShowId, string Text) : TextFieldMessage(ShowId)
{
    // The typed text is in no ToString() (E01-REQ-12).
    public override string ToString() => $"TextInsert {{ ShowId = {ShowId}, Length = {Text.Length} }}";
}

/// <summary>"Usuń": delete the character before the caret.</summary>
public sealed record TextDelete(long ShowId) : TextFieldMessage(ShowId);

/// <summary>"Gotowe": the Shell answers with <see cref="CommitText"/>.</summary>
public sealed record TextFinish(long ShowId) : TextFieldMessage(ShowId);

/// <summary>
/// The result of a <see cref="CommitText"/> while the keyboard of <see cref="TextFieldMessage.ShowId"/> is open; then no <see cref="SettingResult"/> follows.
/// The last three values are for an accepted <see cref="OskTextField.SiteAddress"/> only: <see cref="Url"/> with its scheme,
/// <see cref="SuggestedTitle"/> from it, and <see cref="KnownService"/>, the <c>appId</c> of the built-in tile of this service.
/// </summary>
public sealed record TextResult(long ShowId, bool Ok, SettingErrorCode? ErrorCode, string? Url = null, string? SuggestedTitle = null, string? KnownService = null)
    : TextFieldMessage(ShowId)
{
    // The address and the name from it are in no ToString() (E02-REQ-10).
    public override string ToString() =>
        $"TextResult {{ ShowId = {ShowId}, Ok = {Ok}, ErrorCode = {ErrorCode}, UrlLength = {Url?.Length ?? 0}, SuggestedTitleLength = {SuggestedTitle?.Length ?? 0}, KnownService = {KnownService} }}";
}

/// <summary>Why the keyboard of a field closed: <see cref="Accepted"/> only after a successful write, or a value that is already there.</summary>
public enum TextCloseReason
{
    Accepted,
    Cancelled,
}

/// <summary>Each close of a keyboard with a field sends one of these. On <see cref="TextCloseReason.Cancelled"/> the Shell restores the previous text.</summary>
public sealed record TextClose(long ShowId, TextCloseReason Reason) : TextFieldMessage(ShowId);

/// <summary>
/// OK on a text row (AD-27, step 1): the Shell turned the row into a field and gave it the DOM focus. <see cref="AppId"/> names the tile of
/// <see cref="OskTextField.TileTitle"/> or <see cref="OskTextField.SiteAddress"/>; a field of the form of a new tile has none, and then
/// <see cref="Length"/> gives the number of text elements that the field already holds.
/// </summary>
public sealed record OpenTextField(
    OskTextField Field,
    string? AppId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Length = null) : Intent;

/// <summary>
/// The answer to <see cref="TextFinish"/>: the whole value of the field, once. <see cref="ChangeId"/> comes from the same counter as in
/// <see cref="ChangeSetting"/>, so a <see cref="SettingResult"/> finds its field.
/// </summary>
public sealed record CommitText(long ShowId, string ChangeId, OskTextField Field, string Value, string? AppId = null) : Intent
{
    // The value is in no ToString() (E01-REQ-12).
    public override string ToString() => $"CommitText {{ ShowId = {ShowId}, ChangeId = {ChangeId}, Field = {Field}, AppId = {AppId}, Length = {Value.Length} }}";
}

/// <summary>The Shell does not edit the field of <see cref="TextOpen"/> any more: the keyboard closes as on Back.</summary>
public sealed record CancelText(long ShowId) : Intent;

/// <summary>The first character from a physical keyboard reached the field, without its content; sent once per <see cref="ShowId"/>.</summary>
public sealed record TextTyped(long ShowId) : Intent;
