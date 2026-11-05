using System;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Smoke;

/// <summary>
/// Prawdziwy WindowManager trybu <c>--smoke</c> (AD-13, AD-15): jedyny kod, który wynosi okno przeglądarki na wierzch, bo zasłonięte okno ma
/// <c>visibilityState=hidden</c>, a Netflix wtedy nie startuje odtwarzania (AD-1). Bez uchwytu shella, bo smoke nie ma shella. Osobny plik,
/// niełączony do testów, bo strażnik kolejności startu (<c>CompositionRootStartupOrderTests</c>) czyta w <c>CompositionRoot.cs</c> konstrukcję
/// WindowManagera trybu głównego.
/// </summary>
internal static class SmokeWindowManager
{
    /// <summary>Tworzy i startuje wątek WindowManagera, który posyła fakty do <paramref name="post"/>; wołający zwalnia go po raporcie.</summary>
    public static IWindowManagerPort Create(ILog log, Action<IOrchestratorMessage> post)
    {
        var port = new Win32WindowManagerPort(log, post);
        try
        {
            port.Start();
            return port;
        }
        catch
        {
            port.Dispose();
            throw;
        }
    }
}
