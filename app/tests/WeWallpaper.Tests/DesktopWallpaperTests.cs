// Tests with made-up settings and a temporary folder.
using System;
using System.IO;
using System.Text.Json;
using WeWallpaper.Core;
using Xunit;

namespace WeWallpaper.Tests;

public sealed class DesktopWallpaperTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("we wallpaper 星空 ").FullName;

    public void Dispose()
    {
        Directory.Delete(folder, true);
    }

    [Fact]
    public void FindsTheProjectBesideTheWallpaperFile()
    {
        string project = MakeFile("project.json");
        Assert.Equal(project, DesktopWallpaper.Find(WithFile(Path.Combine(folder, "scene.pkg")), "user"));
    }

    [Fact]
    public void UsesTheFileItselfWithoutAProject()
    {
        string video = MakeFile("星空.mp4");
        Assert.Equal(video, DesktopWallpaper.Find(WithFile(video), "user"));
    }

    [Fact]
    public void FindsNothingWhenTheFileIsGone()
    {
        Assert.Equal("", DesktopWallpaper.Find(WithFile(Path.Combine(folder, "gone.mp4")), "user"));
    }

    [Fact]
    public void FindsNothingForAnotherUser()
    {
        MakeFile("project.json");
        Assert.Equal("", DesktopWallpaper.Find(WithFile(Path.Combine(folder, "scene.pkg")), "somebody else"));
    }

    [Theory]
    [InlineData("5")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{ "Monitor0": "text" }""")]
    [InlineData("""{ "Monitor0": { "file": 7 } }""")]
    [InlineData("""{ "Monitor0": { "file": "" } }""")]
    [InlineData("""{ "Monitor0": { "file": "scene.pkg" } }""")]
    [InlineData("""{ "Monitor0": { "file": "C:/\u0000/scene.pkg" } }""")]
    [InlineData("""{ "Monitor0": { "file": "\ud800" } }""")]
    [InlineData("""{ "Monitor0": { "file": "//server/share/scene.pkg" } }""")]
    public void FindsNothingInStrangeSettings(string monitors)
    {
        Assert.Equal("", DesktopWallpaper.Find(monitors, "user"));
        Assert.Equal("", DesktopWallpaper.Find(WithMonitors(monitors), "user"));
    }

    private string MakeFile(string name)
    {
        string path = Path.Combine(folder, name);
        File.WriteAllText(path, "{}");
        return path;
    }

    // Wallpaper Engine writes paths with forward slashes.
    private static string WithFile(string file)
    {
        return WithMonitors("{ \"Monitor0\": { \"file\": " + JsonSerializer.Serialize(file.Replace('\\', '/')) + " } }");
    }

    private static string WithMonitors(string monitors)
    {
        return "{ \"user\": { \"general\": { \"wallpaperconfig\": { \"selectedwallpapers\": " + monitors + " } } } }";
    }
}
