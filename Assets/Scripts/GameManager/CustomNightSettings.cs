using System.Collections.Generic;
using UnityEngine;

// Keeps the custom night levels while the game is running.
// The custom night menu writes the levels here, and the game scene reads them.
// Because it is static, the values survive scene changes (MainMenu -> game scene).
public static class CustomNightSettings
{
    private static readonly Dictionary<AnimatronicId, int> levels = new Dictionary<AnimatronicId, int>();

    // Called by the custom night menu, for example SetLevel(AnimatronicId.Sheepy, 15)
    public static void SetLevel(AnimatronicId id, int level)
    {
        levels[id] = level;
    }

    // Returns false if the menu never set a level for this animatronic
    public static bool TryGetLevel(AnimatronicId id, out int level)
    {
        return levels.TryGetValue(id, out level);
    }

    // Forget all custom levels (for example when starting a normal night)
    public static void Clear()
    {
        levels.Clear();
    }

    // Makes sure old values do not stay around when entering Play mode in the editor
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        levels.Clear();
    }
}
