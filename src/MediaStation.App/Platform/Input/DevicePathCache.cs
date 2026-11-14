using MediaStation.Core.Input;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// The cache of Raw Input device paths of <see cref="RawInputReader"/>, by device handle, without Win32 types (the read is a delegate, so the file links
/// into MediaStation.Core.Tests, DW-224). A zero handle is injected input (e.g. the app's own <c>SendInput</c>) and is not a failure: <c>null</c>, no
/// report. A hit is served without another read. A device whose path cannot be read is reported as <c>inputHubError {operation: rawInput}</c> and not
/// cached, because the <c>source</c> correlation would otherwise fall back to <c>keyboard</c> without a trace. Only the Input thread uses it.
/// </summary>
internal sealed class DevicePathCache
{
    private readonly global::System.Func<nint, (string? Path, int? Error)> _read;
    private readonly global::System.Action<string, int?> _report;
    private readonly Dictionary<nint, string> _paths = [];

    /// <param name="read">One read of the device path: the path, or no path and the Win32 error code (<c>null</c> when there is none).</param>
    /// <param name="report">The hub's failure report (operation, Win32 error code).</param>
    internal DevicePathCache(
        global::System.Func<nint, (string? Path, int? Error)> read,
        global::System.Action<string, int?> report)
    {
        _read = read;
        _report = report;
    }

    /// <summary>The path of the device, or <c>null</c> for a zero handle and for a read that failed (reported).</summary>
    internal string? Get(nint device)
    {
        if (device == 0)
        {
            return null;
        }

        if (_paths.TryGetValue(device, out var cached))
        {
            return cached;
        }

        var (path, error) = _read(device);
        if (string.IsNullOrEmpty(path))
        {
            _report(InputHubOperations.RawInput, error);
            return null;
        }

        _paths[device] = path;
        return path;
    }
}
