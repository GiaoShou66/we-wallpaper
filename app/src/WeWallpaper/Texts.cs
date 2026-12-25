// Every text that the user sees. They are in Texts.en.xaml and Texts.zh.xaml.
using System;
using System.Globalization;
using System.Windows;

namespace WeWallpaper;

internal static class Texts
{
    // Follows the language of Windows: Chinese when it is Chinese, English for all others.
    public static void Load()
    {
        string file = "Texts.en.xaml";
        if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh") file = "Texts.zh.xaml";
        Application.Current.Resources.MergedDictionaries.Add(
            new ResourceDictionary { Source = new Uri("/WeWallpaper;component/" + file, UriKind.Relative) });
    }

    // The values take the places {0}, {1} and so on.
    public static string Get(string name, params object[] values)
    {
        string text = (string)Application.Current.FindResource(name);
        if (values.Length == 0) return text;
        return string.Format(CultureInfo.CurrentCulture, text, values);
    }
}
