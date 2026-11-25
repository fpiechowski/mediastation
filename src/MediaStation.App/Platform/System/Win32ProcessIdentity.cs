using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;
using MediaStation.App.Platform.Audio;

namespace MediaStation.App.Platform.System;

/// <summary>
/// The identity of a process by its pid: creation time (<c>GetProcessTimes</c>) and full image path (<c>QueryFullProcessImageName</c>) through
/// a limited-rights handle (AD-15). Cheap enough for the AudioRouter thread, unlike the WMI listing of <see cref="ProcessImagePaths"/>.
/// A process that is gone or cannot be opened (no access) gives <c>null</c>.
/// </summary>
internal sealed class Win32ProcessIdentity : IProcessIdentitySource
{
    private const int MaxPath = 32768;

    public ProcessIdentity? TryGet(int pid)
    {
        if (pid <= 0)
        {
            return null;
        }

        try
        {
            using var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (process.IsInvalid)
            {
                return null;
            }

            if (!PInvoke.GetProcessTimes(process, out var creation, out _, out _, out _))
            {
                return null;
            }

            var buffer = new char[MaxPath];
            var length = (uint)buffer.Length;
            if (!PInvoke.QueryFullProcessImageName(process, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, buffer, ref length) || length == 0)
            {
                return null;
            }

            var fileTime = (long)(((ulong)(uint)creation.dwHighDateTime << 32) | (uint)creation.dwLowDateTime);
            return new ProcessIdentity(
                new global::System.DateTimeOffset(global::System.DateTime.FromFileTimeUtc(fileTime), global::System.TimeSpan.Zero),
                new string(buffer, 0, (int)length));
        }
        catch (global::System.Exception ex) when (ex is not global::System.OutOfMemoryException)
        {
            return null;
        }
    }
}
