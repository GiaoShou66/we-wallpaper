// The window that shows the wallpaper: directly behind Claude, or in front of it while the user drags it.
// Windows draws the live picture of the wallpaper window in it, in any size and at once.
// Wallpaper Engine itself needs 0.1 seconds for every new size.
using System.Drawing;
using System.Windows.Forms;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;
using WeWallpaper.Core;

namespace WeWallpaper;

internal sealed class Mirror : NativeWindow
{
    private HWND wallpaper;
    private nint picture; // what Windows draws

    // Not visible yet. It has no frame and no taskbar button, lets clicks through to Claude and never takes the focus.
    public Mirror()
    {
        CreateHandle(new CreateParams
        {
            Caption = "WeWallpaper mirror",
            Style = unchecked((int)(WINDOW_STYLE.WS_POPUP | WINDOW_STYLE.WS_DISABLED)),
            // With the last one it stays see-through where there is no picture.
            ExStyle = (int)(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE
                | WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT
                | WINDOW_EX_STYLE.WS_EX_NOREDIRECTIONBITMAP)
        });
        PInvoke.SetLayeredWindowAttributes(Window, default, 255, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);
        Native.RemoveBorder(Window);
    }

    public HWND Window => (HWND)Handle;

    // In percent. In front of Claude it is always less than 100, so Claude never disappears.
    public int Opacity { get; set; } = 100;

    public bool IsInFront => Opacity < 100;

    // The picture before it goes away when this one is there.
    public void Show(HWND window)
    {
        nint before = 0;
        if (window != wallpaper)
        {
            before = picture;
            wallpaper = window;
            PInvoke.DwmRegisterThumbnail(Window, window, out picture);
        }
        PInvoke.GetWindowRect(Window, out RECT place);
        Fit(place.Size);
        if (before != 0) PInvoke.DwmUnregisterThumbnail(before);
    }

    // Directly behind Claude or in front of it. With "isNext" it is there already, and only its place is wrong.
    public void Place(HWND claude, RECT place, bool isNext)
    {
        SET_WINDOW_POS_FLAGS flags = SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW;
        if (isNext) flags |= SET_WINDOW_POS_FLAGS.SWP_NOZORDER;
        PInvoke.GetWindowRect(Window, out RECT now);
        // Before the window, so its new edge is never empty, and so it is see-through when it comes in front.
        bool isFirst = IsInFront || place.Width > now.Width || place.Height > now.Height;
        if (isFirst) Fit(place.Size);
        HWND above = claude;
        if (IsInFront && !isNext)
        {
            // When the user lets go of Claude, Windows puts it in front of all normal windows. So this one is always on top then.
            PInvoke.SetWindowPos(Window, HWND.HWND_TOPMOST, 0, 0, 0, 0, SET_WINDOW_POS_FLAGS.SWP_NOSIZE
                | SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
            above = Native.LastOnTop(claude); // but the taskbar stays above it
        }
        PInvoke.SetWindowPos(Window, above, place.X, place.Y, place.Width, place.Height, flags);
        if (!isFirst) Fit(place.Size);
    }

    public void Hide()
    {
        PInvoke.ShowWindow(Window, SHOW_WINDOW_CMD.SW_HIDE);
    }

    public void Close()
    {
        PInvoke.DwmUnregisterThumbnail(picture);
        DestroyHandle();
    }

    // Only the app itself closes this window.
    protected override void WndProc(ref Message message)
    {
        if (message.Msg != PInvoke.WM_CLOSE) base.WndProc(ref message);
    }

    private void Fit(Size size)
    {
        if (size.IsEmpty || PInvoke.DwmQueryThumbnailSourceSize(picture, out SIZE full).Failed) return;
        DWM_THUMBNAIL_PROPERTIES wanted = new()
        {
            dwFlags = PInvoke.DWM_TNP_RECTSOURCE | PInvoke.DWM_TNP_RECTDESTINATION | PInvoke.DWM_TNP_VISIBLE
                | PInvoke.DWM_TNP_OPACITY,
            rcSource = Cover.Find(full, size),
            rcDestination = new Rectangle(Point.Empty, size),
            fVisible = true,
            opacity = (byte)(Opacity * 255 / 100)
        };
        PInvoke.DwmUpdateThumbnailProperties(picture, wanted);
    }
}
