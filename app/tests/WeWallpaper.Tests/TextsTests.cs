// Both languages must have the same texts, because a missing one stops the app.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace WeWallpaper.Tests;

public sealed class TextsTests
{
    [Fact]
    public void BothLanguagesHaveTheSameTexts()
    {
        Dictionary<string, string> english = Read("Texts.en.xaml");
        Dictionary<string, string> chinese = Read("Texts.zh.xaml");
        Assert.Equal(english.Keys, chinese.Keys);
        Assert.DoesNotContain("", english.Values);
        Assert.DoesNotContain("", chinese.Values);
        foreach (string name in english.Keys) Assert.Equal(PlacesIn(english[name]), PlacesIn(chinese[name]));
    }

    private static Dictionary<string, string> Read(string file)
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XDocument texts = XDocument.Load(Path.Combine(AppContext.BaseDirectory, file));
        return texts.Root!.Elements().ToDictionary(text => text.Attribute(x + "Key")!.Value, text => text.Value.Trim());
    }

    // The places for values, such as {0}.
    private static List<string> PlacesIn(string text)
    {
        return Regex.Matches(text, @"\{\d\}").Select(place => place.Value).Order().ToList();
    }
}
