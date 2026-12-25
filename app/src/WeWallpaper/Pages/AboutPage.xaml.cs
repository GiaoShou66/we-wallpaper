// The About page: version, links and licenses. The app itself never goes online, only the browser does.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using WeWallpaper.Core;

namespace WeWallpaper.Pages;

public partial class AboutPage : UserControl
{
    public AboutPage()
    {
        InitializeComponent();
        // The file holds the icon in several sizes, and an Image alone shows the smallest one.
        Uri icon = new("pack://application:,,,/WeWallpaper;component/WeWallpaper.ico");
        Logo.Source = BitmapDecoder.Create(icon, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.MaxBy(one => one.Width);
        VersionText.Text = Texts.Get("version", StatusFile.Version);
    }

    private void OpenReleases(object sender, RoutedEventArgs click)
    {
        OpenLink(Config.ReleasesPage);
    }

    private void OpenGitHub(object sender, RoutedEventArgs click)
    {
        OpenLink(Config.GitHubPage);
    }

    internal static void OpenLink(string address)
    {
        try
        {
            Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception error) // no program on this PC opens it
        {
            Log.Write("Cannot open " + address + ": " + error.Message);
        }
    }

    private void SwitchLicenses(object sender, RoutedEventArgs click)
    {
        if (LicensesBox.Visibility == Visibility.Visible)
        {
            LicensesBox.Visibility = Visibility.Collapsed;
            LicensesButton.Content = Texts.Get("show");
            return;
        }
        Uri file = new("/WeWallpaper;component/Licenses.txt", UriKind.Relative);
        using StreamReader reader = new(Application.GetResourceStream(file).Stream);
        LicensesBox.Text = reader.ReadToEnd();
        LicensesBox.Visibility = Visibility.Visible;
        LicensesButton.Content = Texts.Get("hide");
        // The button goes to the top of the page with the text below it, so it can still be seen.
        LicensesRow.BringIntoView(new Rect(0, 0, 0, ActualHeight));
    }
}
