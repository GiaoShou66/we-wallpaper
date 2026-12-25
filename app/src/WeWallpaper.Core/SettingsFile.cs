// Reads and writes settings.json. Other programs write it too, so every value is checked,
// and fields that this version does not know stay in the file.
using System;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WeWallpaper.Core;

public static class SettingsFile
{
    public const string Name = "settings.json";
    private const string DamagedName = "settings.damaged.json";

    private static readonly JsonDocumentOptions strict = new() { AllowDuplicateProperties = false };
    private static readonly JsonSerializerOptions readable = new()
    {
        WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // The defaults when there is no file. Throws JsonException when the file is damaged.
    public static Settings Load()
    {
        return Read(DataFile.Read(Name));
    }

    public static void Save(Settings settings)
    {
        string old = DataFile.Read(Name);
        string text;
        try
        {
            text = Write(old, settings);
        }
        catch (JsonException)
        {
            DataFile.Write(DamagedName, old); // somebody may have typed it by hand
            text = Write("", settings);
        }
        DataFile.Write(Name, text);
    }

    public static Settings Read(string text)
    {
        try
        {
            return ReadFields(Parse(text));
        }
        catch (InvalidOperationException error) // half a character, such as "\ud800"
        {
            throw new JsonException(error.Message, error);
        }
    }

    // The new text of the file: these settings, and whatever else the old text holds.
    public static string Write(string oldText, Settings settings)
    {
        JsonObject file = Parse(oldText);
        if (file["schemaVersion"] is not JsonValue) file["schemaVersion"] = 1; // a newer number stays
        file["on"] = settings.On;
        file["wallpaper"] = settings.Wallpaper;
        file["followDesktop"] = settings.FollowDesktop;
        if (settings.Opacity == null) file.Remove("opacity");
        else file["opacity"] = settings.Opacity;
        file["sound"] = settings.Sound;
        file["readableTheme"] = settings.ReadableTheme;
        file["claudeWindows"] = settings.ClaudeWindows;
        file["hotkey"] = settings.Hotkey;

        JsonArray pictures = new();
        foreach (string picture in settings.Pictures) pictures.Add(picture);
        file["pictures"] = pictures;
        try
        {
            return file.ToJsonString(readable);
        }
        catch (InvalidOperationException error)
        {
            throw new JsonException(error.Message, error);
        }
    }

    private static JsonObject Parse(string text)
    {
        if (text == "") return new JsonObject();
        if (JsonNode.Parse(text, null, strict) is JsonObject file) return file;
        throw new JsonException("The settings are not a JSON object.");
    }

    private static Settings ReadFields(JsonObject file)
    {
        Settings normal = new();
        return new Settings
        {
            On = ReadFlag(file, "on", normal.On),
            Wallpaper = ReadPath(file["wallpaper"]),
            FollowDesktop = ReadFlag(file, "followDesktop", normal.FollowDesktop),
            Opacity = ReadNumber(file, "opacity", Config.LowestOpacity, 100),
            Sound = ReadFlag(file, "sound", normal.Sound),
            ReadableTheme = ReadFlag(file, "readableTheme", normal.ReadableTheme),
            ClaudeWindows = ReadNumber(file, "claudeWindows", 1, Config.MostClaudeWindows) ?? normal.ClaudeWindows,
            Hotkey = ReadHotkey(file["hotkey"]),
            Pictures = ReadPictures(file["pictures"]),
        };
    }

    private static bool ReadFlag(JsonObject file, string name, bool normal)
    {
        if (file[name] is JsonValue value && value.TryGetValue(out bool flag)) return flag;
        return normal;
    }

    // Moved into the range when it is outside. Null when it is missing or not a whole number.
    private static int? ReadNumber(JsonObject file, string name, int lowest, int highest)
    {
        if (file[name] is JsonValue value && value.TryGetValue(out int number)) return Math.Clamp(number, lowest, highest);
        return null;
    }

    private static string ReadPath(JsonNode? field)
    {
        if (field is JsonValue value && value.TryGetValue(out string? path) && Library.IsLocal(path)) return path;
        return "";
    }

    private static string ReadHotkey(JsonNode? field)
    {
        if (field is JsonValue value && value.TryGetValue(out string? text) && Hotkey.TryRead(text, out _, out _)) return text;
        return Config.DefaultHotkey;
    }

    private static List<string> ReadPictures(JsonNode? field)
    {
        List<string> pictures = new();
        if (field is not JsonArray list) return pictures;
        foreach (JsonNode? entry in list)
        {
            string path = ReadPath(entry);
            if (path != "") pictures.Add(path);
        }
        return pictures;
    }
}
