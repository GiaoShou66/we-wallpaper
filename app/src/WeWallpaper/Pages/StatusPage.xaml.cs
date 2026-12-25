// The Status page: Wallpaper Engine, the Claude windows, the last error and the repair button.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using WeWallpaper.Core;

namespace WeWallpaper.Pages;

public partial class StatusPage : UserControl, IPage
{
    private readonly Controller controller;
    // Claude and Wallpaper Engine can open and close windows while the user looks at this page.
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };

    internal StatusPage(Controller controller)
    {
        this.controller = controller;
        InitializeComponent();
        timer.Tick += (sender, tick) => RefreshWhileVisible();
        IsVisibleChanged += (sender, change) => timer.Start();
    }

    public void Refresh()
    {
        EngineLines.ItemsSource = new[] { DescribeEngine() };
        List<StatusLine> claude = controller.DescribeClaude();
        if (claude.Count == 0) claude.Add(new StatusLine(false, Texts.Get("noClaude"), ""));
        ClaudeLines.ItemsSource = claude;
        if (controller.LastError == "") ErrorText.Text = Texts.Get("none");
        else ErrorText.Text = controller.LastError;
    }

    private void RefreshWhileVisible()
    {
        if (IsVisible) Refresh();
        else timer.Stop();
    }

    private static StatusLine DescribeEngine()
    {
        string program = WallpaperEngine.FindRunning();
        if (program != "") return new StatusLine(true, Texts.Get("engineReady"), Path.GetDirectoryName(program) ?? "");
        program = Steam.FindWallpaperEngine();
        if (program != "") return new StatusLine(false, Texts.Get("engineStopped"), Path.GetDirectoryName(program) ?? "");
        return new StatusLine(false, Texts.Get("engineMissing"), "");
    }

    private void Reset(object sender, RoutedEventArgs click)
    {
        controller.Reset();
    }
}
