using System.Text.Json;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 1.4 (E01-REQ-05): the built-in values of the technical files.</summary>
public class BuiltInConfigTests
{
    [Fact]
    public void The_built_in_records_written_as_the_three_files_pass_the_strict_validation()
    {
        var files = new Dictionary<string, ConfigFileState>
        {
            [ConfigPreflight.AppsFile] = Present(BuiltInConfig.Apps),
            [ConfigPreflight.InputFile] = Present(BuiltInConfig.Input),
            [ConfigPreflight.SettingsFile] = Present(BuiltInConfig.Settings),
        };

        var result = ConfigValidation.Validate(files);

        Assert.Empty(result.Errors);
        Assert.Empty(result.Defaulted);
        var config = result.Config!;
        Assert.Equal(Json(BuiltInConfig.Apps), Json(config.Apps));
        Assert.Equal(Json(BuiltInConfig.Input), Json(config.Input));
        Assert.Equal(Json(BuiltInConfig.Settings), Json(config.Settings));
    }

    [Fact]
    public void No_file_gives_the_built_in_values_and_names_each_of_the_three()
    {
        var result = ConfigValidation.Validate(new Dictionary<string, ConfigFileState>(), builtInForMissing: true);

        Assert.Empty(result.Errors);
        Assert.Equal(ConfigPreflight.RequiredFiles, result.Defaulted);
        Assert.Same(BuiltInConfig.Apps, result.Config!.Apps);
        Assert.Same(BuiltInConfig.Input, result.Config.Input);
        Assert.Same(BuiltInConfig.Settings, result.Config.Settings);
    }

    [Fact]
    public void The_registry_is_the_netflix_tile_and_the_tile_of_the_whole_moonlight_application()
    {
        Assert.Collection(
            BuiltInConfig.Apps.Apps,
            app =>
            {
                var netflix = Assert.IsType<WebApp>(app);
                Assert.Equal(("netflix", AppCategory.Video, "Netflix", "netflix"), (netflix.Id, netflix.Category, netflix.Title, netflix.Service));
                Assert.Equal((BrowserKind.Edge, 9224), (netflix.Browser, netflix.CdpPort));
            },
            app =>
            {
                var moonlight = Assert.IsType<MoonlightApp>(app);
                Assert.Equal(("moonlight-app", AppCategory.Game, "Moonlight"), (moonlight.Id, moonlight.Category, moonlight.Title));
                Assert.True(moonlight.IsAppMode);
            });
    }

    [Fact]
    public void The_config_of_the_error_screen_has_no_app_and_no_write()
    {
        Assert.Empty(BuiltInConfig.ErrorScreen.Apps.Apps);
        Assert.Same(BuiltInConfig.Input, BuiltInConfig.ErrorScreen.Input);
        Assert.Same(BuiltInConfig.Settings, BuiltInConfig.ErrorScreen.Settings);
        Assert.Null(BuiltInConfig.ErrorScreen.InitialPreferences);
    }

    private static ConfigFileState Present<T>(T value) => new ConfigFileState.Present(Json(value));

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, ConfigJson.Options);
}
