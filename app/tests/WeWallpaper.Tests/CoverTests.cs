// Tests of the part of a picture that fills a window.
using System.Drawing;
using WeWallpaper.Core;
using Xunit;

namespace WeWallpaper.Tests;

public sealed class CoverTests
{
    private static readonly Size picture = new(1920, 1080);

    [Fact]
    public void ShowsTheWholePictureInTheSameShape()
    {
        Assert.Equal(new Rectangle(0, 0, 1920, 1080), Cover.Find(picture, new Size(960, 540)));
    }

    [Fact]
    public void CutsTheSidesForANarrowWindow()
    {
        Assert.Equal(new Rectangle(690, 0, 540, 1080), Cover.Find(picture, new Size(500, 1000)));
    }

    [Fact]
    public void CutsTheTopAndBottomForAWideWindow()
    {
        Assert.Equal(new Rectangle(0, 300, 1920, 480), Cover.Find(picture, new Size(1000, 250)));
    }
}
