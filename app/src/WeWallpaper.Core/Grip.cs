// Finds the point of a window that the mouse holds while the user drags it.
// The mouse is some milliseconds ahead of the window, so a look during a fast move can be wrong by 20 pixels.
// Many looks vote, and the slower the window moves, the more a look counts.
using System;
using System.Collections.Generic;
using System.Drawing;

namespace WeWallpaper.Core;

public sealed class Grip
{
    private readonly Dictionary<Point, double> votes = new();
    private Rectangle last;
    private Point best; // from the left top corner of the window

    // Where this point of the window is on the screen now.
    public Point Find(Rectangle window, Point mouse)
    {
        if (window.Size != last.Size) votes.Clear(); // a maximized window got smaller, and the mouse holds another point
        if (window != last)
        {
            double step = Math.Abs(window.X - last.X) + Math.Abs(window.Y - last.Y);
            Point look = new(mouse.X - window.X, mouse.Y - window.Y);
            votes[look] = votes.GetValueOrDefault(look) + 1 / (1 + step * step);
            if (votes[look] >= votes.GetValueOrDefault(best)) best = look;
            last = window;
        }
        return new Point(window.X + best.X, window.Y + best.Y);
    }
}
