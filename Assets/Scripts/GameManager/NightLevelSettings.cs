using System;
using UnityEngine;

// summary
// ONE asset that holds the level of every animatronic, in every room, for every night.
// Create it with: Project window > right click > Create > Game > Night Level Settings.
// Then drag it into the GameManager prefab (AnimatronicLevelManager > Night Settings).
//
// Example:
//   Night 1: (empty)                                  -> nobody attacks
//   Night 2: StoreRoom / Bearly / 5
//   Night 3: StoreRoom / Bearly / 8,  FreezerRoom / Sheepy / 6,  Kitchen / Bearly / 6
//
// An animatronic that is NOT in the list for that night and room gets level 0 (off and hidden).
// Nights after the last one in the list use the last night's levels.
// A night with "Use Default Levels" ticked ignores its list and keeps every animatronic's default level.
[CreateAssetMenu(fileName = "NightLevelSettings", menuName = "Game/Night Level Settings")]
public class NightLevelSettings : ScriptableObject
{
    [Serializable]
    private class AnimatronicLevel
    {
        public GameRoom room;
        public AnimatronicId animatronic;
        [Range(0, 21)] public int level = 5;
    }

    [Serializable]
    private class NightLevels
    {
        [HideInInspector] public string name;   // "Night 1", "Night 2"... (only for the Inspector)

        [Tooltip("Ticked = ignore the list below; every animatronic uses its Default Level / the level on its dice.")]
        public bool useDefaultLevels;

        public AnimatronicLevel[] levels;
    }

    private const int DefaultNightCount = 5;

    [Tooltip("Element 0 = Night 1, Element 1 = Night 2...")]
    [SerializeField] private NightLevels[] nights = new NightLevels[DefaultNightCount];

    public int NightCount
    {
        get { return nights != null ? nights.Length : 0; }
    }

    // Level of one animatronic in one room on one night (night starts at 1).
    // Returns false only if this asset has no nights at all.
    public bool TryGetLevel(int night, GameRoom room, AnimatronicId animatronic, out int level)
    {
        level = 0;
        if (NightCount == 0) return false;

        NightLevels data = nights[Mathf.Clamp(night - 1, 0, NightCount - 1)];
        if (data != null && data.useDefaultLevels) return false;   // fall back to the default levels
        if (data == null || data.levels == null) return true;   // empty night = everybody off

        foreach (AnimatronicLevel entry in data.levels)
        {
            if (entry != null && entry.room == room && entry.animatronic == animatronic)
            {
                level = entry.level;
                return true;
            }
        }
        return true;    // not in the list = off
    }

    // Keep the "Night 1", "Night 2"... labels in the Inspector up to date
    private void OnValidate()
    {
        if (nights == null) return;
        for (int i = 0; i < nights.Length; i++)
        {
            if (nights[i] == null) nights[i] = new NightLevels();
            nights[i].name = "Night " + (i + 1);
        }
    }
}
