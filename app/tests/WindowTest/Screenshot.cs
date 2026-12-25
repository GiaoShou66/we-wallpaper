// Pictures of windows and of the screen, to see if a wallpaper moves and shines through.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Win32.Foundation;

namespace WeWallpaper;

internal static class Screenshot
{
    private const uint WithContent = 2; // else a window that draws with the graphics card stays black

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(nint window, nint target, uint flags);

    // The window's own picture, also when other windows cover it.
    public static byte[] OfWindow(HWND window)
    {
        using Bitmap picture = MakeBitmap(window);
        using (Graphics graphics = Graphics.FromImage(picture))
        {
            nint target = graphics.GetHdc();
            PrintWindow(window, target, WithContent);
            graphics.ReleaseHdc(target);
        }
        return ReadBytes(picture);
    }

    // What the screen shows inside the frame of the window.
    public static byte[] OfScreen(HWND window)
    {
        RECT place = Native.FrameBounds(window);
        using Bitmap picture = MakeBitmap(window);
        using (Graphics graphics = Graphics.FromImage(picture))
        {
            graphics.CopyFromScreen(place.X + 20, place.Y + 60, 0, 0, picture.Size);
        }
        return ReadBytes(picture);
    }

    public static byte[] OfPlace(Rectangle place)
    {
        using Bitmap picture = new(place.Width, place.Height, PixelFormat.Format32bppRgb);
        using (Graphics graphics = Graphics.FromImage(picture)) graphics.CopyFromScreen(place.Location, Point.Empty, place.Size);
        return ReadBytes(picture);
    }

    // The average of all colors, from 0 to 255.
    public static double Difference(byte[] one, byte[] two)
    {
        long sum = 0;
        for (int i = 0; i < one.Length; i++)
        {
            if (i % 4 != 3) sum += Math.Abs(one[i] - two[i]); // the fourth byte is unused
        }
        return sum / (one.Length * 0.75);
    }

    // Without the title bar and the frame.
    private static Bitmap MakeBitmap(HWND window)
    {
        RECT place = Native.FrameBounds(window);
        return new Bitmap(place.Width - 40, place.Height - 80, PixelFormat.Format32bppRgb);
    }

    private static byte[] ReadBytes(Bitmap picture)
    {
        Rectangle all = new(Point.Empty, picture.Size);
        BitmapData data = picture.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        byte[] bytes = new byte[data.Stride * data.Height];
        Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
        picture.UnlockBits(data);
        return bytes;
    }
}
