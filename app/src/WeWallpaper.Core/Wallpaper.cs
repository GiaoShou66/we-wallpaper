// One wallpaper: a project of Wallpaper Engine, a video or a picture. Library.cs finds them.
using System;
using System.Security.Cryptography;
using System.Text;

namespace WeWallpaper.Core;

// Type is "scene", "video", "web" or "picture". Preview is a small picture of it, or "".
public sealed record Wallpaper(string File, string Title, string Type, string Preview)
{
    public bool IsPicture => Type == "picture";

    // Another name when the preview changes, so an old thumbnail is never shown.
    public string ThumbnailName()
    {
        if (Preview == "") return "";
        string key = Preview + "|" + System.IO.File.GetLastWriteTimeUtc(Preview).Ticks;
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return Convert.ToHexString(hash, 0, 16) + ".png";
    }
}
