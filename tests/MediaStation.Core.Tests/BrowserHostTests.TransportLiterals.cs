using System.Text.Json;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 4.1 (AD-7, AD-19): every envelope kind the host delivers is <c>DeliverPrefix + Serialize(envelope text) + DeliverSuffix</c>.
/// The L3 harness reads the same two constants from <c>web/contracts/host/host-literals.json</c>, so a host that sent anything else
/// would make the harness inject a different expression than the host does.
/// </summary>
public partial class BrowserHostTests
{
    /// <summary>A copy of the prefix, as a test (or a harness) could hold it. The source test below keeps <c>src</c> free of such copies.</summary>
    private const string PrefixCopy = "(()=>{const d={json:";

    /// <summary>
    /// True when <paramref name="expression"/> is <paramref name="prefix"/>, then a JSON string literal that the host serializer writes
    /// for its own value, then <paramref name="suffix"/>. <paramref name="envelope"/> is the text of the envelope in that literal.
    /// </summary>
    private static bool IsHostTransport(string expression, string prefix, string suffix, out string envelope)
    {
        envelope = string.Empty;
        if (!expression.StartsWith(prefix, StringComparison.Ordinal)
            || !expression.EndsWith(suffix, StringComparison.Ordinal)
            || expression.Length < prefix.Length + suffix.Length)
        {
            return false;
        }

        var literal = expression[prefix.Length..^suffix.Length];
        try
        {
            // A literal `null` is a valid JSON text but not a string literal of an envelope.
            envelope = JsonSerializer.Deserialize<string>(literal) ?? string.Empty;
        }
        catch (JsonException)
        {
            return false;
        }

        return literal != "null" && JsonSerializer.Serialize(envelope) == literal;
    }

    private static async Task<JsonElement> DeliveredEvaluate(string kind)
    {
        using var h = new Harness();
        await Started(h);

        switch (kind)
        {
            case PageProtocol.ActionType:
                h.Host.SendAction(SendUp());
                await h.WaitLog("pageActionDelivered");
                break;
            case PageProtocol.BackType:
                h.Host.SendBack(SendBackCommand());
                await h.WaitLog("pageBackDelivered");
                break;
            case PageProtocol.PauseType:
                h.Host.SendPause(SendPauseCommand());
                await h.WaitLog("pagePauseDelivered");
                break;
            case PageProtocol.PrepareCloseType:
                h.Host.SendPrepareClose(SendPrepareCloseCommand());
                await h.WaitLog("pagePrepareCloseDelivered");
                break;
            case PageProtocol.OskType:
                h.Host.SendOsk(SendOskCommand());
                await h.WaitLog("pageOskDelivered");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }

        return Assert.Single(Evaluates(h.Transport)).Clone();
    }

    [Theory]
    [InlineData(PageProtocol.ActionType)]
    [InlineData(PageProtocol.BackType)]
    [InlineData(PageProtocol.PauseType)]
    [InlineData(PageProtocol.PrepareCloseType)]
    [InlineData(PageProtocol.OskType)]
    public async Task Every_envelope_kind_is_sent_as_prefix_then_serialized_envelope_then_suffix(string kind)
    {
        var evaluate = await DeliveredEvaluate(kind);

        var expression = evaluate.GetProperty("params").GetProperty("expression").GetString()!;
        Assert.True(
            IsHostTransport(expression, BrowserHost.DeliverPrefix, BrowserHost.DeliverSuffix, out var envelopeText),
            "The expression is not DeliverPrefix + Serialize(envelope) + DeliverSuffix.");

        using var envelope = JsonDocument.Parse(envelopeText);
        Assert.Equal(kind, envelope.RootElement.GetProperty("type").GetString());
        Assert.Equal(expression, BrowserHost.DeliverExpression(envelopeText));
    }

    [Fact]
    public async Task A_changed_copy_of_the_prefix_or_the_suffix_rejects_the_real_host_expression()
    {
        // The copy as it is: the same text as the constant, so the check accepts the host expression.
        Assert.Equal(BrowserHost.DeliverPrefix, PrefixCopy);

        var expression = (await DeliveredEvaluate(PageProtocol.ActionType)).GetProperty("params").GetProperty("expression").GetString()!;
        Assert.True(IsHostTransport(expression, PrefixCopy, BrowserHost.DeliverSuffix, out _));

        // One changed character in the prefix copy.
        var changedPrefix = PrefixCopy.Replace("json:", "json :", StringComparison.Ordinal);
        Assert.NotEqual(BrowserHost.DeliverPrefix, changedPrefix);
        Assert.False(IsHostTransport(expression, changedPrefix, BrowserHost.DeliverSuffix, out _));

        // The suffix with another event name.
        var changedSuffix = BrowserHost.DeliverSuffix.Replace(PageProtocol.DeliverEventName, PageProtocol.DeliverEventName + "X", StringComparison.Ordinal);
        Assert.NotEqual(BrowserHost.DeliverSuffix, changedSuffix);
        Assert.False(IsHostTransport(expression, BrowserHost.DeliverPrefix, changedSuffix, out _));

        // A middle that is not the host serialization of a string (the envelope as an object, or `null`) is not accepted either.
        Assert.False(IsHostTransport(BrowserHost.DeliverPrefix + "null" + BrowserHost.DeliverSuffix, BrowserHost.DeliverPrefix, BrowserHost.DeliverSuffix, out _));
        Assert.False(IsHostTransport(BrowserHost.DeliverPrefix + "{\"v\":1}" + BrowserHost.DeliverSuffix, BrowserHost.DeliverPrefix, BrowserHost.DeliverSuffix, out _));
    }

    [Fact]
    public void The_deliver_prefix_literal_has_one_copy_in_src_and_it_is_in_the_transport_file()
    {
        const string literal = "const d={json:";
        var src = Path.Combine(RepoRoot(), "src");
        var hits = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(f => File.ReadAllLines(f).Where(l => l.Contains(literal, StringComparison.Ordinal)).Select(_ => Path.GetFileName(f)))
            .ToArray();

        Assert.Equal(["BrowserHost.Transport.cs"], hits);
    }
}
