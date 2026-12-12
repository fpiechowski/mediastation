/// <summary>
/// The startup hook of the runtime (ticket 5.6): it runs before the entry point of the process and only when <c>DOTNET_STARTUP_HOOKS</c> names this assembly.
/// Without <c>MEDIASTATION_TEST_SUPERVISOR_STANDIN</c> it does nothing. See <see cref="MediaStation.App.Tests.SupervisorStandIn"/>.
/// </summary>
internal static class StartupHook
{
    public static void Initialize() => MediaStation.App.Tests.SupervisorStandIn.Start();
}
