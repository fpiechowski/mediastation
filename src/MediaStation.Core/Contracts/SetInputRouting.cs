namespace MediaStation.Core.Contracts;

/// <summary>Tryb wejścia, którego właścicielem jest Orchestrator (AD-3, AD-8).</summary>
public enum InputMode
{
    Shell,
    App,
    Osk,

    /// <summary>A step of the learning of the remote (AD-28): no Actions, each button comes as <see cref="RawButtonObserved"/>.</summary>
    Learning,
}

/// <summary>Typ aplikacji z <c>apps.json</c> (AD-11); wyznacza wiersz tabeli routingu (AD-8).</summary>
public enum AppType
{
    Web,
    Moonlight,
    Native,
    Website,
}

/// <summary>
/// Podpowiedź widoczności kursora w bieżącym trybie (AD-8): <see cref="Blocked"/> to kursor ukryty w bezruchu,
/// <see cref="Allowed"/> to kursor widoczny. Nie połyka żadnych zdarzeń wskaźnika.
/// </summary>
public enum PointerPolicy
{
    Blocked,
    Allowed,
}

/// <summary>
/// Komenda Orchestratora do InputHub: nowa lokalna kopia trybu routingu (AD-8).
/// Hook decyduje według ostatniej kopii, bez czekania na Orchestrator.
/// </summary>
/// <param name="AppType">Typ aktywnej aplikacji albo <c>null</c>, gdy żadna nie jest aktywna.</param>
/// <param name="Epoch">Monotoniczny numer decyzji routingu.</param>
/// <param name="ClipHwnd">
/// Uchwyt okna klawiatury ekranowej, do którego InputHub więzi kursor (<c>ClipCursor</c>) w trybie <c>osk</c>;
/// <c>null</c> albo <c>0</c> znaczy brak ograniczenia. Opcjonalny na końcu, żeby kod epiki 2 kompilował się
/// bez zmian; wysyła go dopiero epic-osk.
/// </param>
/// <param name="LearnId">The learning of the step, only in the <see cref="InputMode.Learning"/> mode; the Events carry it back.</param>
public sealed record SetInputRouting(
    long CmdId,
    InputMode Mode,
    AppType? AppType,
    PointerPolicy Pointer,
    long Epoch,
    long? ClipHwnd = null,
    long? LearnId = null)
    : Command(CmdId);
