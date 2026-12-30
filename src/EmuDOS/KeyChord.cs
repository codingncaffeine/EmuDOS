using System.Windows.Input;

namespace EmuDOS;

/// <summary>A hotkey with modifiers, written the way settings store it: "Alt+Enter".</summary>
public readonly record struct KeyChord(Key Key, ModifierKeys Modifiers)
{
    public static KeyChord? Parse(string? text)
    {
        var parts = (text ?? "").Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || !Enum.TryParse<Key>(parts[^1], ignoreCase: true, out var key) || key == Key.None)
            return null;

        var modifiers = ModifierKeys.None;
        foreach (var part in parts[..^1])
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control": modifiers |= ModifierKeys.Control; break;
                case "alt": modifiers |= ModifierKeys.Alt; break;
                case "shift": modifiers |= ModifierKeys.Shift; break;
                case "win" or "windows": modifiers |= ModifierKeys.Windows; break;
                default: return null;
            }
        }
        return new KeyChord(key, modifiers);
    }

    /// <summary>True for a key that only modifies others, so a chord isn't complete yet.</summary>
    public static bool IsModifier(Key key) =>
        key is Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(Key == Key.Enter ? "Enter" : Key.ToString()); // the enum calls Enter "Return"
        return string.Join('+', parts);
    }
}
