// Tests of the point that the mouse holds while the user drags Claude.
using System.Drawing;
using WeWallpaper.Core;
using Xunit;

namespace WeWallpaper.Tests;

public sealed class GripTests
{
    [Fact]
    public void FindsThePointAlthoughTheMouseIsAhead()
    {
        Grip grip = new();
        Point found = default;
        int left = 500;
        foreach (int step in new[] { 30, 12, 3, 1, 1, 20, 45, 45, 45, 45 })
        {
            left += step;
            Point mouse = new(left + 700 + step / 3, 120); // the faster, the further ahead
            found = grip.Find(new Rectangle(left, 100, 1500, 800), mouse);
        }
        Assert.Equal(new Point(left + 700, 120), found);
    }

    [Fact]
    public void StartsAgainWhenTheWindowGetsAnotherSize()
    {
        Grip grip = new();
        for (int i = 0; i < 5; i++) grip.Find(new Rectangle(i, 0, 1920, 1032), new Point(1400 + i, 10));
        grip.Find(new Rectangle(500, 4, 1500, 800), new Point(1410, 20));
        Assert.Equal(new Point(1411, 22), grip.Find(new Rectangle(501, 6, 1500, 800), new Point(1411, 22)));
    }

    [Fact]
    public void KeepsThePointWhenTheUserLetsGo()
    {
        Grip grip = new();
        for (int i = 0; i < 5; i++) grip.Find(new Rectangle(600 + i, 30, 1300, 700), new Point(1000 + i, 45));
        Assert.Equal(new Point(400, 15), grip.Find(new Rectangle(0, 0, 960, 1032), new Point(1004, 45)));
    }
}
