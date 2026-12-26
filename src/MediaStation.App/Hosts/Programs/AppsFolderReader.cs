using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.Shell.PropertiesSystem;

namespace MediaStation.App.Hosts.Programs;

/// <summary>
/// The read of <c>shell:AppsFolder</c>, the list of the Start menu (AD-31): the name, the link target and the link arguments of each item, and its icon of
/// 256 px as a PNG. It only reads. Call it from an STA thread.
/// </summary>
internal static class AppsFolderReader
{
    private const string Folder = "shell:AppsFolder";
    private const int IconSize = 256;

    public static IReadOnlyList<RawProgram> Read()
    {
        var folder = Item(Folder);
        try
        {
            var items = Items(folder);
            try
            {
                return Programs(items);
            }
            finally
            {
                Marshal.ReleaseComObject(items);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(folder);
        }
    }

    /// <summary>The items of <paramref name="items"/>, in order. An item that Windows cannot describe is left out, and the others stay.</summary>
    internal static unsafe IReadOnlyList<RawProgram> Programs(IEnumShellItems items)
    {
        var programs = new List<RawProgram>();
        var next = new IShellItem[1];
        while (true)
        {
            uint fetched = 0;
            items.Next(1, next, &fetched);
            if (fetched == 0)
            {
                break;
            }

            // The icon is read later, from the same object: Windows cannot open every item again from its name. The object goes with the list.
            var item = next[0];
            try
            {
                var properties = (IShellItem2)item;
                programs.Add(new RawProgram(
                    Name(item),
                    Text(properties, PInvoke.PKEY_Link_TargetParsingPath),
                    SplitArguments(Text(properties, PInvoke.PKEY_Link_Arguments)),
                    () => Icon(item)));
            }
            catch (Exception)
            {
                // One item that Windows cannot describe does not empty the list. .NET also gives E_OUTOFMEMORY of the shell as an OutOfMemoryException.
            }
        }

        return programs;
    }

    /// <summary>The arguments of a link as Windows gives them to the program: one text, split by <c>CommandLineToArgvW</c>.</summary>
    internal static unsafe IReadOnlyList<string> SplitArguments(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments))
        {
            return [];
        }

        // The first token has rules of its own (it is the program), so a fixed program stands before the arguments.
        var parts = PInvoke.CommandLineToArgv("x " + arguments, out var count);
        if (parts is null)
        {
            return [];
        }

        try
        {
            var split = new string[count - 1];
            for (var i = 1; i < count; i++)
            {
                split[i - 1] = parts[i].ToString();
            }

            return split;
        }
        finally
        {
            PInvoke.LocalFree((HLOCAL)(IntPtr)parts);
        }
    }

    internal static unsafe IShellItem Item(string parsingName)
    {
        var riid = typeof(IShellItem).GUID;
        fixed (char* path = parsingName)
        {
            PInvoke.SHCreateItemFromParsingName(path, null, &riid, out var item).ThrowOnFailure();
            return (IShellItem)item;
        }
    }

    private static unsafe IEnumShellItems Items(IShellItem folder)
    {
        var handler = PInvoke.BHID_EnumItems;
        var riid = typeof(IEnumShellItems).GUID;
        folder.BindToHandler(null, &handler, &riid, out var bound);
        try
        {
            return (IEnumShellItems)Marshal.GetObjectForIUnknown((IntPtr)bound);
        }
        finally
        {
            Marshal.Release((IntPtr)bound);
        }
    }

    private static unsafe string? Name(IShellItem item)
    {
        PWSTR name = default;
        try
        {
            item.GetDisplayName(SIGDN.SIGDN_NORMALDISPLAY, &name);
            return name.Value is null ? null : name.ToString();
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or IOException)
        {
            return null;
        }
        finally
        {
            Marshal.FreeCoTaskMem((IntPtr)name.Value);
        }
    }

    // An item without the property is not an error: a Store app has no link target.
    private static unsafe string? Text(IShellItem2 item, PROPERTYKEY key)
    {
        PWSTR value = default;
        try
        {
            item.GetString(&key, &value);
            return value.Value is null ? null : value.ToString();
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or IOException)
        {
            return null;
        }
        finally
        {
            Marshal.FreeCoTaskMem((IntPtr)value.Value);
        }
    }

    private static unsafe byte[]? Icon(IShellItem item)
    {
        var size = new SIZE(IconSize, IconSize);
        HBITMAP bitmap = default;
        ((IShellItemImageFactory)item).GetImage(size, SIIGBF.SIIGBF_ICONONLY, &bitmap);
        if (bitmap.IsNull)
        {
            return null;
        }

        try
        {
            return Png(bitmap);
        }
        finally
        {
            PInvoke.DeleteObject((HGDIOBJ)bitmap.Value);
        }
    }

    // The bitmap of the shell has 32 bits per pixel with premultiplied alpha. A negative height asks GetDIBits for the rows from the top.
    private static unsafe byte[]? Png(HBITMAP bitmap)
    {
        BITMAP header = default;
        if (PInvoke.GetObject((HGDIOBJ)bitmap.Value, sizeof(BITMAP), &header) == 0 || header.bmWidth <= 0 || header.bmHeight == 0)
        {
            return null;
        }

        var width = header.bmWidth;
        var height = Math.Abs(header.bmHeight);
        var pixels = new byte[width * height * 4];
        var info = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = width,
                biHeight = -height,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0, // BI_RGB
            },
        };

        var screen = PInvoke.CreateCompatibleDC(default(HDC));
        try
        {
            fixed (byte* bytes = pixels)
            {
                if (PInvoke.GetDIBits(screen, bitmap, 0, (uint)height, bytes, &info, DIB_USAGE.DIB_RGB_COLORS) == 0)
                {
                    return null;
                }
            }
        }
        finally
        {
            PInvoke.DeleteDC(screen);
        }

        // An old icon can have no alpha channel at all: then it is opaque.
        var format = HasAlpha(pixels) ? PixelFormats.Pbgra32 : PixelFormats.Bgr32;
        var source = BitmapSource.Create(width, height, 96, 96, format, null, pixels, width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static bool HasAlpha(byte[] pixels)
    {
        for (var i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] != 0)
            {
                return true;
            }
        }

        return false;
    }
}
