// Shows a picture in a window of the app itself. Backdrop.cs treats it like a window of Wallpaper Engine.
using System;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using WeWallpaper.Core;

namespace WeWallpaper;

internal static class PictureWindow
{
    private const int LongestSide = 8192; // the graphics card cannot draw every size
    private static readonly List<HwndSource> open = new(); // kept here, so they are not collected while they are open

    // Visible, but outside of all screens. It has no frame and no taskbar button and never takes the focus.
    public static HWND Open(BitmapSource picture)
    {
        HwndSourceParameters window = new("WeWallpaper picture",
            Math.Min(picture.PixelWidth, LongestSide), Math.Min(picture.PixelHeight, LongestSide));
        window.SetPosition(Config.Outside, Config.Outside);
        window.WindowStyle = unchecked((int)(WINDOW_STYLE.WS_POPUP | WINDOW_STYLE.WS_VISIBLE | WINDOW_STYLE.WS_DISABLED));
        window.ExtendedWindowStyle = (int)(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE);
        window.UsesPerPixelOpacity = true; // without it, WPF draws nothing outside of the screens

        HwndSource source = new(window);
        source.RootVisual = new Border { Background = new ImageBrush(picture) { Stretch = Stretch.UniformToFill } };
        source.Disposed += (sender, end) => open.Remove(source);
        open.Add(source);
        return (HWND)source.Handle;
    }
}
