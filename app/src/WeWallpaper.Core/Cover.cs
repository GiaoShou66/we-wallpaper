// Which part of a picture fills a window without changing its shape. What does not fit is cut off on both sides.
using System;
using System.Drawing;

namespace WeWallpaper.Core;

public static class Cover
{
    public static Rectangle Find(Size picture, Size window)
    {
        double scale = Math.Min((double)picture.Width / window.Width, (double)picture.Height / window.Height);
        int width = (int)Math.Round(window.Width * scale);
        int height = (int)Math.Round(window.Height * scale);
        return new Rectangle((picture.Width - width) / 2, (picture.Height - height) / 2, width, height);
    }
}
