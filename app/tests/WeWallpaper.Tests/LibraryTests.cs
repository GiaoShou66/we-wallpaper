// Tests with a made-up Steam library in a temporary folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WeWallpaper.Core;
using Xunit;

namespace WeWallpaper.Tests;

public sealed class LibraryTests : IDisposable
{
    private readonly string steam = Directory.CreateTempSubdirectory("we wallpaper 星空 ").FullName;

    public void Dispose()
    {
        Directory.Delete(steam, true);
    }

    [Fact]
    public void FindsProjectsAndPicturesSortedByTitle()
    {
        MakeProject("1", """{ "title": "c 海辺の夕日", "type": "Scene", "file": "scene.json", "preview": "preview.gif" }""");
        MakeProject("2", """{ "title": "b “Quiet” forest", "type": "video", "Time": 1, "time": 2, }""");
        MakeProject("3", """{ "title": "  ", "type": "web" } // a title is missing""");
        MakeProject("4", """{ "title": "a program", "type": "application", "file": "program.exe" }""");
        MakeProject("5", """{ "title": "no type" }""");
        MakeProject("6", "{ broken");
        MakeProject("7", "[]");
        Directory.CreateDirectory(Path.Combine(Workshop, "8 without a project"));
        string own = MakeFile("steamapps", "common", "wallpaper_engine", "projects", "myprojects", "mine", "project.json");
        File.WriteAllText(own, """{ "title": "my own", "type": "scene" }""");
        string preview = MakeFile("steamapps", "workshop", "content", "431960", "1", "preview.gif");
        string picture = MakeFile("z holiday.JPG");

        List<Wallpaper> found = Library.Find(new[] { steam }, new[] { picture, Path.Combine(steam, "gone.png") });

        Assert.Equal(new[] { "3", "b “Quiet” forest", "c 海辺の夕日", "my own", "z holiday.JPG" }, found.Select(one => one.Title));
        Assert.Equal(new[] { "web", "video", "scene", "scene", "picture" }, found.Select(one => one.Type));
        Assert.Equal(preview, found[2].Preview);
        Assert.Equal(picture, found[4].Preview);
    }

    [Theory]
    [InlineData(@"..\\2\\preview.jpg")]
    [InlineData(@"C:\\Windows\\win.ini")]
    [InlineData(@"\\\\server\\share\\preview.jpg")]
    [InlineData(@"a\u0000.jpg")]
    [InlineData(@"\ud800.jpg")]
    public void UsesOnlyAPreviewInTheSameFolder(string preview)
    {
        string project = MakeProject("1", "{ \"type\": \"scene\", \"preview\": \"" + preview + "\" }");
        Assert.Equal("", Library.Read(project)?.Preview);
    }

    [Theory]
    [InlineData("")]
    [InlineData("project.json")]
    [InlineData(@"\\server\share\project.json")]
    [InlineData(@"\\?\C:\Windows\win.ini")]
    [InlineData(@"C:\Windows\win.ini")]
    [InlineData("C:\\a\0.png")]
    public void DoesNotShowOtherFiles(string file)
    {
        Assert.Null(Library.Read(file));
    }

    [Fact]
    public void FindsEverySteamLibraryOnce()
    {
        string folders = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t\t\"label\"\t\t\"\"\n\t}\n"
            + "\t\"1\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\Steam 遊戲\"\n\t}\n\t\"2\"\n\t{\n\t\t\"path\"\t\t\"\\\\\\\\server\\\\share\"\n\t}\n}";
        List<string> libraries = Steam.ReadLibraries("c:/program files (x86)/steam", folders);
        Assert.Equal(2, libraries.Count);
        Assert.Equal(@"D:\Steam 遊戲", libraries[1]);
    }

    [Fact]
    public void AnotherPreviewGetsAnotherThumbnail()
    {
        string picture = MakeFile("a.png");
        Wallpaper wallpaper = Library.Read(picture)!;
        string before = wallpaper.ThumbnailName();
        Assert.Equal(before, wallpaper.ThumbnailName());
        File.SetLastWriteTimeUtc(picture, new DateTime(2020, 1, 1));
        Assert.NotEqual(before, wallpaper.ThumbnailName());
    }

    private string Workshop
    {
        get { return Path.Combine(steam, "steamapps", "workshop", "content", "431960"); }
    }

    private string MakeProject(string id, string text)
    {
        string path = MakeFile("steamapps", "workshop", "content", "431960", id, "project.json");
        File.WriteAllText(path, text);
        return path;
    }

    private string MakeFile(params string[] parts)
    {
        string path = Path.Combine(steam, Path.Combine(parts));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");
        return path;
    }
}
