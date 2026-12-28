using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using MediaStation.App.Platform.Window;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.System.Com.StructuredStorage;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Shell.PropertiesSystem;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 2.7 (E02-REQ-17): <see cref="Win32WindowApi.AppUserModelId"/> and <see cref="Win32WindowApi.IsCloaked"/> on a real window that nobody shows. The
/// window takes no focus, so the class needs no interactive session (<c>DesktopTraitGuardTests</c>).
/// </summary>
public sealed class StoreAppWindowTests
{
    private const string Aumid = "MediaStation.Test_0123456789abc!App";

    [Fact]
    public void The_window_id_that_was_set_is_read_back_and_only_a_cloaked_window_is_cloaked()
    {
        OnStaThread(() =>
        {
            using var window = new HwndSource(new HwndSourceParameters("MediaStationStoreAppTest") { WindowStyle = 0, Width = 0, Height = 0 });
            var api = new Win32WindowApi();
            var handle = window.Handle;

            Assert.Null(api.AppUserModelId(handle));
            SetAumid(handle, Aumid);

            Assert.Equal(Aumid, api.AppUserModelId(handle));
            Assert.False(api.IsCloaked(handle));
            Assert.False(api.IsVisible(handle));

            // DWM reports the cloak also for a window that nobody showed.
            Cloak(handle);
            Assert.True(api.IsCloaked(handle));
        });
    }

    private static unsafe void Cloak(nint hwnd)
    {
        var on = (BOOL)true;
        Assert.True(PInvoke.DwmSetWindowAttribute((HWND)hwnd, DWMWINDOWATTRIBUTE.DWMWA_CLOAK, &on, (uint)sizeof(BOOL)).Succeeded);
    }

    private static unsafe void SetAumid(nint hwnd, string aumid)
    {
        var iid = typeof(IPropertyStore).GUID;
        Assert.True(PInvoke.SHGetPropertyStoreForWindow((HWND)hwnd, &iid, out var raw).Succeeded);
        var store = (IPropertyStore)raw;
        var value = default(PROPVARIANT);
        value.Anonymous.Anonymous.vt = VARENUM.VT_LPWSTR;
        value.Anonymous.Anonymous.Anonymous.pwszVal = (char*)Marshal.StringToCoTaskMemUni(aumid);
        try
        {
            var key = PInvoke.PKEY_AppUserModel_ID;
            store.SetValue(&key, value);
            store.Commit();
        }
        finally
        {
            PInvoke.PropVariantClear(ref value);
            Marshal.ReleaseComObject(store);
        }
    }

    private static void OnStaThread(System.Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                test();
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "the window test ends");
        failure?.Throw();
    }
}
