using System.Text.Json.Serialization;

namespace MediaStation.Core.Config;

/// <summary>Language the user chose (AD-24); <see cref="Auto"/> follows Windows.</summary>
public enum UiLanguage
{
    Auto,
    Pl,
    En,
}

/// <summary>Where the first-run wizard stands (AD-24).</summary>
public enum WizardState
{
    Pending,
    Done,
}

/// <summary>
/// The <c>wizard</c> field of <c>preferences.json</c>. <see cref="Step"/> is <c>welcome</c>, <c>1</c> to <c>4</c> or <c>end</c> while
/// <see cref="State"/> is <see cref="WizardState.Pending"/>, and <c>null</c> when it is done.
/// </summary>
public sealed record WizardPreference(WizardState State, string? Step)
{
    public const string FirstStep = "welcome";

    public static WizardPreference Done { get; } = new(WizardState.Done, null);

    public static WizardPreference Start { get; } = new(WizardState.Pending, FirstStep);
}

/// <summary>The choices of the user from <c>config\preferences.json</c> (AD-24). An empty <see cref="UserName"/> means no name.</summary>
public sealed record Preferences(UiLanguage Language, string UserName, WizardPreference Wizard)
{
    public const string FileName = "preferences.json";

    public const int SchemaVersion = 1;

    /// <summary>The limit of the name in text elements.</summary>
    public const int MaxUserNameElements = 20;

    /// <summary>The choices of an empty <c>config\</c>.</summary>
    public static Preferences NewInstall { get; } = new(UiLanguage.Auto, string.Empty, WizardPreference.Start);
}

/// <summary>One change of <c>preferences.json</c> (AD-24). Each later settings ticket adds its own record.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(InitializePreferences), "initialize")]
public abstract record PreferenceChange;

/// <summary>Writes the start values of the startup table into the fields that the file does not have yet.</summary>
public sealed record InitializePreferences(Preferences Preferences) : PreferenceChange;
