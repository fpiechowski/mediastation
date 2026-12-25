using System;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

/// <summary>Co zrobić z Back w danej chwili: nic, wysłać do strony, zostać na stronie albo wyjść na ekran główny.</summary>
public enum BackDecision
{
    Ignore,
    SendToPage,
    Stay,
    ExitToHome,

    /// <summary>Send one virtual key to the foreground app (<c>back: key:&lt;name&gt;</c> of a <c>moonlight</c> or <c>native</c> entry, AD-8).</summary>
    SendKey,
}

/// <summary>Jak skończyło się czekanie na odpowiedź strony: <c>outcome</c> we wpisie <c>backResolved</c> albo <c>backTimeout</c> w logu.</summary>
public enum BackOutcome
{
    Handled,
    NotHandled,
    Timeout,
    StaleAnswer,
}

/// <summary>
/// Reguła Back (AD-7), bez czasu, stanu i I/O: decyzja o wyjściu wynika tylko z <c>backResult</c> albo z terminu.
/// <c>waiting</c> to <c>cmdId</c> czekającego Back albo <c>null</c>. <c>moonlight</c> and <c>native</c> wait for nothing:
/// the <c>back</c> field of their entry (AD-8, AD-11) decides at once, <c>home</c> leaves, <c>key:&lt;name&gt;</c> sends a key.
/// </summary>
public static class BackPolicy
{
    /// <summary>Termin odpowiedzi strony. Typowa odpowiedź to kilka ms, więc czeka on na nawigację i zajęty wątek strony.</summary>
    public static readonly TimeSpan PageAnswerTimeout = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// <c>web</c> and <c>website</c>: Back goes to the page (<c>website</c>: to the history of its browser, AD-31), and a Back
    /// while one is waiting sends no second one and does not extend the deadline.
    /// <c>moonlight</c>/<c>native</c>: by <paramref name="policy"/> (<c>home</c> leaves, <c>key</c> sends the key); without a policy, nothing.
    /// </summary>
    public static BackDecision OnPress(AppType type, BackAction? policy, long? waiting) => type switch
    {
        AppType.Web or AppType.Website => waiting is null ? BackDecision.SendToPage : BackDecision.Ignore,
        AppType.Moonlight or AppType.Native when policy is not null => policy.IsHome ? BackDecision.ExitToHome : BackDecision.SendKey,
        _ => BackDecision.Ignore,
    };

    /// <summary>Tylko odpowiedź na czekające Back coś znaczy, a <c>handled:false</c> wychodzi.</summary>
    public static BackDecision OnAnswer(long? waiting, long answer, bool handled) =>
        waiting != answer ? BackDecision.Ignore : handled ? BackDecision.Stay : BackDecision.ExitToHome;

    /// <summary>Żywy termin wychodzi; spóźniony nic nie znaczy.</summary>
    public static BackDecision OnDeadline(bool live) => live ? BackDecision.ExitToHome : BackDecision.Ignore;
}
