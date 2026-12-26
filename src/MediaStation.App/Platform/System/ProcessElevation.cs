using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;

namespace MediaStation.App.Platform.System;

/// <summary>
/// Whether a process runs as administrator (AD-26, UX-22): <c>TokenElevation</c> of its token, through limited-rights handles. A refused open of the
/// process or of its token means <c>true</c>, because MediaStation runs on the same account without administrator rights. Every other failure gives
/// <c>null</c>, such as a process that is gone.
/// </summary>
internal static class ProcessElevation
{
    public static unsafe bool? Read(int pid)
    {
        if (pid <= 0)
        {
            return null;
        }

        using var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
        if (process.IsInvalid)
        {
            return FromOpenError(global::System.Runtime.InteropServices.Marshal.GetLastPInvokeError());
        }

        if (!PInvoke.OpenProcessToken(process, TOKEN_ACCESS_MASK.TOKEN_QUERY, out var token))
        {
            return FromOpenError(global::System.Runtime.InteropServices.Marshal.GetLastPInvokeError());
        }

        using (token)
        {
            TOKEN_ELEVATION elevation = default;
            var read = PInvoke.GetTokenInformation(
                token,
                TOKEN_INFORMATION_CLASS.TokenElevation,
                &elevation,
                (uint)sizeof(TOKEN_ELEVATION),
                out _);
            return read ? elevation.TokenIsElevated != 0 : null;
        }
    }

    /// <summary>The value of a failed open of the process or of its token.</summary>
    internal static bool? FromOpenError(int error) => error == (int)WIN32_ERROR.ERROR_ACCESS_DENIED ? true : null;
}
