/// <summary>
/// The startup hook of the runtime (ticket 5.6): it runs before the entry point of the process and only when <c>DOTNET_STARTUP_HOOKS</c> names this assembly.
/// Without <c>MEDIASTATION_TEST_SUPERVISOR_STANDIN</c> and <c>MEDIASTATION_TEST_TLS_CLIENT</c> it does nothing.
/// See <see cref="MediaStation.App.Tests.SupervisorStandIn"/> and <see cref="MediaStation.App.Tests.TlsClientStandIn"/>.
/// </summary>
internal static class StartupHook
{
    public static void Initialize()
    {
        MediaStation.App.Tests.SupervisorStandIn.Start();
        MediaStation.App.Tests.TlsClientStandIn.Start();
    }
}
