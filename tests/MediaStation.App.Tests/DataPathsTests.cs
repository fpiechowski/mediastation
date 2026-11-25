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
}
