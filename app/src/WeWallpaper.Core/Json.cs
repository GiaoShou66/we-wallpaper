// Careful reading of JSON that other programs wrote.
using System;
using System.Text.Json;

namespace WeWallpaper.Core;

internal static class Json
{
    // The text with this name, or "" when it is missing or not a text.
    public static string Text(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object) return "";
        try
        {
            if (parent.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString() ?? "";
            }
        }
        catch (InvalidOperationException) // half a character, such as "\ud800"
        {
        }
        return "";
    }
}
