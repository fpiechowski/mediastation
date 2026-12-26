namespace MediaStation.App.Tests;

/// <summary>The folder names under the data root (AD-17): a rename would silently abandon the saved profiles, the shell's WebView2 data and the config.</summary>
public class DataPathsTests
{
    [Fact]
    public void The_folders_sit_under_the_data_root_with_their_documented_names()
    {
        var paths = new DataPaths(@"C:\r");

        Assert.Equal(@"C:\r", paths.Root);
        Assert.Equal(@"C:\r\config", paths.Config);
        Assert.Equal(@"C:\r\config\icons", paths.Icons);
        Assert.Equal(@"C:\r\data\images", paths.Images);
        Assert.Equal(@"C:\r\logs", paths.Logs);
        Assert.Equal(@"C:\r\profiles", paths.Profiles);
        Assert.Equal(@"C:\r\webview2", paths.WebView2);
    }

    /// <summary>The journal of the muted sessions (AD-5, AD-13) sits in the data root itself, not under <c>config\</c>: the user does not edit it, and a check reads it by this name.</summary>
    [Fact]
    public void The_audio_mute_journal_is_audio_muted_json_in_the_data_root()
    {
        var paths = new DataPaths(@"C:\r");

        Assert.Equal(@"C:\r\audio-muted.json", paths.AudioMuteJournal);
    }

    /// <summary>The list of rejected versions (AD-17, ticket 11.12) sits in the data root itself: outside the version folders (the cleanup deletes those) and outside <c>config\</c>, <c>data\</c>, <c>profiles\</c> and <c>logs\</c>. The Updater reads it by this name.</summary>
    [Fact]
    public void The_list_of_rejected_versions_is_rejected_versions_json_in_the_data_root()
    {
        var paths = new DataPaths(@"C:\r");

        Assert.Equal(@"C:\r\rejected-versions.json", paths.RejectedVersions);
    }

    /// <summary>The probation file (AD-17, ticket 14.3, DW-328) sits in the data root itself, for the same reasons as the list of rejected versions.</summary>
    [Fact]
    public void The_probation_file_is_probation_json_in_the_data_root()
    {
        var paths = new DataPaths(@"C:\r");

        Assert.Equal(@"C:\r\probation.json", paths.Probation);
    }
}
