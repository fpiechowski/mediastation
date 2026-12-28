/// <summary>
/// The startup hook of the runtime (ticket 5.6): it runs before the entry point of the process and only when <c>DOTNET_STARTUP_HOOKS</c> names this assembly.
/// Without <c>MEDIASTATION_TEST_SUPERVISOR_STANDIN</c>, <c>MEDIASTATION_TEST_TLS_CLIENT</c> and <c>MEDIASTATION_TEST_REGISTER_STANDIN</c> it does nothing.
/// See <see cref="MediaStation.App.Tests.SupervisorStandIn"/>, <see cref="MediaStation.App.Tests.TlsClientStandIn"/> and
/// <see cref="MediaStation.App.Tests.RegisterStandIn"/>.
/// </summary>
internal static class StartupHook
{
    public static void Initialize()
    {
        MediaStation.App.Tests.SupervisorStandIn.Start();
        MediaStation.App.Tests.TlsClientStandIn.Start();
        MediaStation.App.Tests.RegisterStandIn.Start();
    }
}
