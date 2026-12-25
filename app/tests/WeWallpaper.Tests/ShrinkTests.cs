// Tests of the place where Windows draws Claude small. The numbers come from a recording of the screen.
using System;
using System.Drawing;
using WeWallpaper.Core;
using Xunit;

namespace WeWallpaper.Tests;

public sealed class ShrinkTests
{
    private const double Small = 250 / 1300.0;
    private static readonly Rectangle window = new(534, 45, 1286, 493); // of 1300 x 500, without the invisible border
    private static readonly Point mouse = new(960, 60);

    [Fact]
    public void KeepsTheFullSize()
    {
        Assert.Equal(window, Shrink.Place(window, mouse, 1));
    }

    [Fact]
    public void IsSmallAroundTheMouse()
    {
        Assert.Equal(new Rectangle(878, 57, 247, 95), Shrink.Place(window, mouse, Small));
    }

    // How large Windows draws Claude, some milliseconds after the start. The wallpaper must never be larger.
    [Theory]
    [InlineData(13, 0.69, 0.478)]
    [InlineData(41, 0.447, 0.741)]
    [InlineData(71, 0.319, 0.873)]
    [InlineData(100, 0.245, 0.946)]
    [InlineData(131, 0.207, 0.986)]
    [InlineData(5000, 0.193, 1)]
    public void IsAlmostAsLargeAsClaude(int milliseconds, double shrinking, double growing)
    {
        TimeSpan since = TimeSpan.FromMilliseconds(milliseconds);
        Assert.InRange(Shrink.Scale(1, Small, since), shrinking - 0.2, shrinking);
        Assert.InRange(Shrink.Scale(Small, 1, since), growing - 0.3, growing);
    }

    [Fact]
    public void StartsAndEndsAtTheRightSize()
    {
        Assert.Equal(Small, Shrink.Scale(Small, 1, TimeSpan.Zero));
        Assert.Equal(1, Shrink.Scale(Small, 1, TimeSpan.FromMilliseconds(200)));
        Assert.Equal(Small, Shrink.Scale(1, Small, TimeSpan.FromMilliseconds(200)));
    }
}
