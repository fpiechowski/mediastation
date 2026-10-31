using System;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

/// <summary>Co zrobić z Back w danej chwili: nic, wysłać do strony, zostać na stronie albo wyjść na ekran główny.</summary>
public enum BackDecision
{
    Ignore,
    SendToPage,
    Stay,
    ExitToHome,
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
/// <c>waiting</c> to <c>cmdId</c> czekającego Back albo <c>null</c>. Gałęzie innych typów aplikacji dochodzą tutaj (epic-moonlight-native).
/// </summary>
public static class BackPolicy
{
    /// <summary>Termin odpowiedzi strony. Typowa odpowiedź to kilka ms, więc czeka on na nawigację i zajęty wątek strony.</summary>
    public static readonly TimeSpan PageAnswerTimeout = TimeSpan.FromMilliseconds(500);

    /// <summary>Back wysyła tylko aplikacja <c>web</c>, a Back w trakcie czekania nie wysyła drugiego i nie przedłuża terminu.</summary>
    public static BackDecision OnPress(AppType type, long? waiting) =>
        type == AppType.Web && waiting is null ? BackDecision.SendToPage : BackDecision.Ignore;

    /// <summary>Tylko odpowiedź na czekające Back coś znaczy, a <c>handled:false</c> wychodzi.</summary>
    public static BackDecision OnAnswer(long? waiting, long answer, bool handled) =>
        waiting != answer ? BackDecision.Ignore : handled ? BackDecision.Stay : BackDecision.ExitToHome;

    /// <summary>Żywy termin wychodzi; spóźniony nic nie znaczy.</summary>
    public static BackDecision OnDeadline(bool live) => live ? BackDecision.ExitToHome : BackDecision.Ignore;
}
