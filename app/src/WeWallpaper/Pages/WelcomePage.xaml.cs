// The first page, until the user has picked a wallpaper.
using System;
using System.Windows;
using System.Windows.Controls;
using WeWallpaper.Core;

namespace WeWallpaper.Pages;

public partial class WelcomePage : UserControl, IPage
{
    private readonly Action openLibrary;

    internal WelcomePage(Action openLibrary)
    {
        this.openLibrary = openLibrary;
        InitializeComponent();
        Step2.ItemsSource = new[] { new StatusLine(false, Texts.Get("step2"), Texts.Get("step2Text"), "2") };
        Step3.ItemsSource = new[] { new StatusLine(false, Texts.Get("step3"), Texts.Get("step3Text"), "3") };
    }

    public void Refresh()
    {
        bool isRunning = WallpaperEngine.FindRunning() != "";
        string title;
        if (isRunning) title = Texts.Get("step1");
        else if (Steam.FindWallpaperEngine() != "") title = Texts.Get("step1Stopped");
        else title = Texts.Get("step1Missing");
        Step1.ItemsSource = new[] { new StatusLine(isRunning, title, Texts.Get("step1Text"), "1") };
    }

    private void OpenLibrary(object sender, RoutedEventArgs click)
    {
        openLibrary();
    }
}
