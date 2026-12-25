// The Settings page. Every change works at once, so there is no Save button.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WeWallpaper.Core;

namespace WeWallpaper.Pages;

public partial class SettingsPage : UserControl, IPage
{
    private readonly Controller controller;
    private bool isRefreshing = true; // the controls change now, but not because of the user
    private bool isReadingKeys; // the next keys are the new hotkey

    internal SettingsPage(Controller controller)
    {
        this.controller = controller;
        InitializeComponent();
        OpacitySlider.Minimum = Config.LowestOpacity;
        WindowCount.ItemsSource = Enumerable.Range(1, Config.MostClaudeWindows);
    }

    public void Refresh()
    {
        isRefreshing = true;
        Settings settings = controller.Settings;
        OnBox.IsChecked = settings.On;
        OpacitySlider.Value = settings.OpacityInUse;
        OpacityText.Text = settings.OpacityInUse + "%";
        SoundBox.IsChecked = settings.Sound;
        FollowBox.IsChecked = settings.FollowDesktop;
        ReadableBox.IsChecked = settings.ReadableTheme;
        WindowCount.SelectedItem = settings.ClaudeWindows;
        StartupBox.IsChecked = Startup.IsOn;
        if (!isReadingKeys) HotkeyText.Text = Texts.Get("onOffText", settings.Hotkey);
        isRefreshing = false;
    }

    private void ChangeSettings(object sender, RoutedEventArgs change)
    {
        if (isRefreshing) return;
        controller.Change(controller.Settings with
        {
            On = OnBox.IsChecked == true,
            Sound = SoundBox.IsChecked == true,
            FollowDesktop = FollowBox.IsChecked == true,
            ReadableTheme = ReadableBox.IsChecked == true,
            ClaudeWindows = (int)WindowCount.SelectedItem,
        });
    }

    // Not with the others: until the user moves the slider, the opacity depends on the readable theme.
    private void ChangeOpacity(object sender, RoutedEventArgs change)
    {
        if (isRefreshing) return;
        controller.Change(controller.Settings with { Opacity = (int)Math.Round(OpacitySlider.Value) });
    }

    // Chat and Duet have only Claude's own colors, and only the user can change those.
    private void OpenClaudeSettings(object sender, RoutedEventArgs click)
    {
        AboutPage.OpenLink(Config.ClaudeSettingsPage);
    }

    private void ChangeStartup(object sender, RoutedEventArgs change)
    {
        if (isRefreshing) return;
        Startup.Set(StartupBox.IsChecked == true);
        Refresh(); // shows what Windows really has now
    }

    private void StartReadingKeys(object sender, RoutedEventArgs click)
    {
        isReadingKeys = true;
        controller.PauseHotkey(); // else the old hotkey would still turn the wallpaper on and off
        HotkeyText.Text = Texts.Get("pressKeys");
    }

    private void ReadKey(object sender, KeyEventArgs pressed)
    {
        if (!isReadingKeys) return;
        pressed.Handled = true;
        Key key = pressed.Key;
        if (key == Key.System) key = pressed.SystemKey; // Alt is down
        if (key == Key.ImeProcessed) key = pressed.ImeProcessedKey;
        string hotkey = Hotkey.Write((uint)Keyboard.Modifiers, (uint)KeyInterop.VirtualKeyFromKey(key));
        if (key == Key.Escape) FinishReadingKeys(controller.Settings.Hotkey);
        else if (hotkey != "") FinishReadingKeys(hotkey);
    }

    // The user clicked somewhere else.
    private void StopReadingKeys(object sender, KeyboardFocusChangedEventArgs change)
    {
        if (isReadingKeys) FinishReadingKeys(controller.Settings.Hotkey);
    }

    private void FinishReadingKeys(string hotkey)
    {
        isReadingKeys = false;
        bool isFree = controller.ChangeHotkey(hotkey);
        Refresh();
        if (!isFree) HotkeyText.Text = Texts.Get("problemHotkey", hotkey);
    }
}
