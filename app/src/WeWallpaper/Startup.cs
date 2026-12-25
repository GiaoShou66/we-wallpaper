// Starts the app with Windows. The entry in the registry is the only place where this setting is kept.
// It works only outside Claude's package: programs that run inside see their own copy of the registry.
using System;
using System.IO;
using System.Security;
using Microsoft.Win32;
using WeWallpaper.Core;

namespace WeWallpaper;

internal static class Startup
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "WeWallpaper";

    public static bool IsOn
    {
        get
        {
            using RegistryKey? run = Registry.CurrentUser.OpenSubKey(Key);
            return run?.GetValue(Name) != null;
        }
    }

    public static void Set(bool on)
    {
        try
        {
            using RegistryKey run = Registry.CurrentUser.CreateSubKey(Key);
            if (on) run.SetValue(Name, "\"" + Environment.ProcessPath + "\" --tray");
            else run.DeleteValue(Name, false);
        }
        catch (Exception error) when (error is UnauthorizedAccessException || error is SecurityException || error is IOException)
        {
            Log.Write("Cannot change the start with Windows: " + error.Message);
        }
    }
}
