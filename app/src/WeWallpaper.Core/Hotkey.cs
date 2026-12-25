// A hotkey as text, such as "Ctrl+Alt+B", and as the numbers that Windows uses.
using System.Globalization;

namespace WeWallpaper.Core;

public static class Hotkey
{
    private const uint Alt = 1;
    private const uint Ctrl = 2;
    private const uint Shift = 4;
    private const uint F1 = 0x70;

    // False when the text is not a hotkey with Ctrl or Alt and a letter, a digit, or F1 to F12.
    public static bool TryRead(string text, out uint modifiers, out uint key)
    {
        string[] parts = text.Split('+');
        modifiers = 0;
        key = ReadKey(parts[^1]);
        foreach (string part in parts[..^1])
        {
            if (part == "Ctrl") modifiers |= Ctrl;
            else if (part == "Alt") modifiers |= Alt;
            else if (part == "Shift") modifiers |= Shift;
            else return false;
        }
        return IsGood(modifiers, key);
    }

    // "" when these keys cannot be a hotkey.
    public static string Write(uint modifiers, uint key)
    {
        if (!IsGood(modifiers, key)) return "";
        string text = "";
        if ((modifiers & Ctrl) != 0) text += "Ctrl+";
        if ((modifiers & Alt) != 0) text += "Alt+";
        if ((modifiers & Shift) != 0) text += "Shift+";
        if (key >= F1) return text + "F" + (key - F1 + 1);
        return text + (char)key;
    }

    // Without Ctrl or Alt it would take a normal key away from every program.
    private static bool IsGood(uint modifiers, uint key)
    {
        bool known = (key >= 'A' && key <= 'Z') || (key >= '0' && key <= '9') || (key >= F1 && key < F1 + 12);
        return known && (modifiers & (Ctrl | Alt)) != 0 && modifiers <= (Ctrl | Alt | Shift);
    }

    // For letters and digits Windows uses the number of the character.
    private static uint ReadKey(string name)
    {
        if (name.Length == 1) return name[0];
        if (name.StartsWith('F') && uint.TryParse(name[1..], NumberStyles.None, CultureInfo.InvariantCulture, out uint number) && number < 13)
        {
            return F1 + number - 1;
        }
        return 0;
    }
}
