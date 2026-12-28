using System;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace MediaStation.App.Hosts.Native;

/// <summary>The calls to Windows for a program of the Store (AD-31): its activation, and whether Windows knows its AUMID.</summary>
internal static class StoreApps
{
    private const string Folder = @"shell:AppsFolder\";

    // HRESULT_FROM_WIN32(ERROR_FILE_NOT_FOUND): the answer of the shell for an AUMID that no installed app has.
    private const int NotFound = unchecked((int)0x80070002);

    /// <summary>Whether this HRESULT of the shell says that no app has the AUMID.</summary>
    internal static bool IsNotFound(int hresult) => hresult == NotFound;

    /// <summary>Starts the app without arguments and without a dialog of Windows on a failure.</summary>
    public static unsafe StoreActivation Activate(string aumid)
    {
        // The call is there since Windows 8; the guard tells the platform analyzer so.
        if (!OperatingSystem.IsWindowsVersionAtLeast(10))
        {
            return new StoreActivation(unchecked((int)0x80004001), 0);
        }

        try
        {
            var manager = (IApplicationActivationManager)new ApplicationActivationManager();
            try
            {
                uint pid;
                fixed (char* id = aumid)
                {
                    manager.ActivateApplication(id, null, ACTIVATEOPTIONS.AO_NOERRORUI, out pid);
                }

                return new StoreActivation(0, (int)pid);
            }
            finally
            {
                Marshal.ReleaseComObject(manager);
            }
        }
        catch (Exception ex)
        {
            // Also an OutOfMemoryException: .NET gives it for E_OUTOFMEMORY of the shell. Each failure is a failed start with its HRESULT.
            return new StoreActivation(ex.HResult < 0 ? ex.HResult : unchecked((int)0x80004005), 0);
        }
    }

    /// <summary>
    /// <c>true</c> only when the shell says that no app has this AUMID. Any other failure counts as present, like a file that Windows cannot read (AD-31).
    /// It starts nothing.
    /// </summary>
    public static unsafe bool IsMissing(string aumid)
    {
        try
        {
            var riid = typeof(IShellItem).GUID;
            fixed (char* path = Folder + aumid)
            {
                var result = PInvoke.SHCreateItemFromParsingName(path, null, &riid, out var item);
                if (item is not null)
                {
                    Marshal.ReleaseComObject(item);
                }

                return IsNotFound(result.Value);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }
}
