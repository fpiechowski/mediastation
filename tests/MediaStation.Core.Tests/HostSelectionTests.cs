using MediaStation.App.Hosts;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>Wybór hosta na <see cref="AppType"/>: <c>web</c> zawsze BrowserHost, <c>native</c> zawsze NativeAppHost, harness tylko dla <c>moonlight</c> i tylko przy <c>1</c>.</summary>
public class HostSelectionTests
{
    [Theory]
    [InlineData("1", true)]
    [InlineData(" 1 ", true)]
    [InlineData("0", false)]
    [InlineData("true", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Harness_is_enabled_only_by_one(string? value, bool expected) =>
        Assert.Equal(expected, HostSelection.IsEnabled(value));

    [Theory]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData(null)]
    public void Web_always_gets_the_browser_host(string? value) =>
        Assert.Equal(HostChoice.Browser, HostSelection.For(AppType.Web, value));

    [Fact]
    public void Moonlight_gets_the_harness_with_the_variable() =>
        Assert.Equal(HostChoice.DevHarness, HostSelection.For(AppType.Moonlight, "1"));

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("true")]
    public void Moonlight_without_the_variable_has_no_host(string? value) =>
        Assert.Equal(HostChoice.Missing, HostSelection.For(AppType.Moonlight, value));

    [Theory]
    [InlineData("1")]
    [InlineData(null)]
    public void Native_always_gets_the_native_host(string? value) =>
        Assert.Equal(HostChoice.Native, HostSelection.For(AppType.Native, value));

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("1")]
    public void Hosted_types_are_the_types_with_a_host_by_the_same_function(string? value)
    {
        var expected = Enum.GetValues<AppType>().Where(type => HostSelection.For(type, value) != HostChoice.Missing).Order();

        Assert.Equal(expected, HostSelection.HostedTypes(value).Order());
    }

    [Fact]
    public void Hosted_types_without_the_variable_are_web_and_native() =>
        Assert.Equal([AppType.Web, AppType.Native], HostSelection.HostedTypes(null).Order());

    [Fact]
    public void Hosted_types_with_the_variable_add_moonlight() =>
        Assert.Equal([AppType.Web, AppType.Moonlight, AppType.Native], HostSelection.HostedTypes("1").Order());

    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    public void Hosted_types_match_the_types_the_host_map_gives_a_real_host(string? value)
    {
        var map = new FactoryCalls().Build(value);

        Assert.Equal(
            map.Where(pair => pair.Value != "missing").Select(pair => pair.Key).Order(),
            HostSelection.HostedTypes(value).Order());
    }

    [Fact]
    public void Build_with_the_variable_maps_every_type_to_its_factory()
    {
        var calls = new FactoryCalls();

        var hosts = calls.Build("1");

        Assert.Equal(Enum.GetValues<AppType>().Order(), hosts.Keys.Order());
        Assert.Equal("browser", hosts[AppType.Web]);
        Assert.Equal("harness", hosts[AppType.Moonlight]);
        Assert.Equal("native", hosts[AppType.Native]);
        Assert.Equal((1, 1, 1, 0), (calls.Browser, calls.Harness, calls.Native, calls.Missing));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("true")]
    public void Build_without_the_variable_never_calls_the_harness_factory(string? value)
    {
        var calls = new FactoryCalls();

        var hosts = calls.Build(value);

        Assert.Equal(Enum.GetValues<AppType>().Order(), hosts.Keys.Order());
        Assert.Equal("browser", hosts[AppType.Web]);
        Assert.Equal("missing", hosts[AppType.Moonlight]);
        Assert.Equal("native", hosts[AppType.Native]);
        Assert.Equal((1, 0, 1, 1), (calls.Browser, calls.Harness, calls.Native, calls.Missing));
    }

    private sealed class FactoryCalls
    {
        public int Browser { get; private set; }

        public int Harness { get; private set; }

        public int Native { get; private set; }

        public int Missing { get; private set; }

        public IReadOnlyDictionary<AppType, string> Build(string? harnessValue) =>
            HostSelection.BuildHosts(
                harnessValue,
                () =>
                {
                    Browser++;
                    return "browser";
                },
                () =>
                {
                    Harness++;
                    return "harness";
                },
                () =>
                {
                    Native++;
                    return "native";
                },
                () =>
                {
                    Missing++;
                    return "missing";
                });
    }
}
