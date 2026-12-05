using System;
using System.Collections.Generic;
using UnityEngine;

// summary
// The level of every animatronic, in every room, for every night.
// The levels are written in ONE JSON file (Levels Json, Assets/Settings/Game/NightLevels.json):
//
//   {
//     "maxLevel": 7,
//     "nights": [
//       { "night": 1, "levels": [ { "room": "Kitchen", "animatronic": "KeyKey", "level": 3 } ] },
//       { "night": 2, "levels": [ ... ] }
//     ]
//   }
//
//   room        = StoreRoom / FreezerRoom / Kitchen      (same names as the GameRoom enum)
//   animatronic = Sheepy / Bearly / KeyKey               (same names as the AnimatronicId enum)
//   level       = 0 .. maxLevel (bigger numbers are cut down to maxLevel)
//   "useDefaultLevels": true on a night = ignore its list, every animatronic keeps its default level.
//
// An animatronic that is NOT in the list for that night and room gets level 0 (off and hidden).
// Nights after the last one in the file use the last night's levels.
// Edit the JSON with any text editor; the change is used the next time a scene starts.
//
// No JSON assigned -> the Nights list below (Inspector) is used instead.
// The asset is dragged into the GameManager prefab (AnimatronicLevelManager > Night Settings).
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

    // ---------- JSON layout (names match the file) ----------

    [Serializable]
    private class JsonFile
    {
        public int maxLevel = 21;
        public JsonNight[] nights;
    }

    [Serializable]
    private class JsonNight
    {
        public int night;
        public bool useDefaultLevels;
        public JsonLevel[] levels;
    }

    [Serializable]
    private class JsonLevel
    {
        public string room;
        public string animatronic;
        public int level;
    }

    private const int DefaultNightCount = 5;
    private const int DiceMax = 21;

    [Header("JSON (used when assigned)")]
    [Tooltip("The JSON file with every night's levels (Assets/Settings/Game/NightLevels.json). Empty = use the Nights list below.")]
    [SerializeField] private TextAsset levelsJson;

    [Header("Fallback (only when no JSON is assigned)")]
    [Tooltip("Element 0 = Night 1, Element 1 = Night 2...")]
    [SerializeField] private NightLevels[] nights = new NightLevels[DefaultNightCount];

    // the JSON turned into the same shape as the Inspector list (rebuilt when the file text changes)
    private NightLevels[] jsonNights;
    private string parsedText;

    public int NightCount
    {
        get { return Nights != null ? Nights.Length : 0; }
    }

    private NightLevels[] Nights
    {
        get
        {
            if (levelsJson == null) return nights;
            if (jsonNights == null || parsedText != levelsJson.text) ParseJson();
            return jsonNights ?? nights;
        }
    }

    // Level of one animatronic in one room on one night (night starts at 1).
    // Returns false only if there are no nights at all, or the night uses the default levels.
    public bool TryGetLevel(int night, GameRoom room, AnimatronicId animatronic, out int level)
    {
        level = 0;
        NightLevels[] all = Nights;
        if (all == null || all.Length == 0) return false;

        NightLevels data = all[Mathf.Clamp(night - 1, 0, all.Length - 1)];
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

    // ---------- JSON ----------

    private void ParseJson()
    {
        parsedText = levelsJson.text;
        jsonNights = null;

        JsonFile file;
        try
        {
            file = JsonUtility.FromJson<JsonFile>(levelsJson.text);
        }
        catch (Exception e)
        {
            Debug.LogError("[Levels] " + levelsJson.name + ".json could not be read, using the Inspector list instead. " + e.Message, this);
            return;
        }

        if (file == null || file.nights == null || file.nights.Length == 0)
        {
            Debug.LogError("[Levels] " + levelsJson.name + ".json has no \"nights\", using the Inspector list instead.", this);
            return;
        }

        int maxLevel = Mathf.Clamp(file.maxLevel, 0, DiceMax);

        // "night": 1 goes to slot 0 and so on; a missing night number counts from its position in the file
        int highest = 0;
        for (int i = 0; i < file.nights.Length; i++)
        {
            JsonNight n = file.nights[i];
            if (n != null) highest = Mathf.Max(highest, n.night > 0 ? n.night : i + 1);
        }

        var result = new NightLevels[highest];
        for (int i = 0; i < file.nights.Length; i++)
        {
            JsonNight n = file.nights[i];
            if (n == null) continue;

            int number = n.night > 0 ? n.night : i + 1;
            var list = new List<AnimatronicLevel>();

            if (n.levels != null)
            {
                foreach (JsonLevel l in n.levels)
                {
                    if (l == null) continue;

                    GameRoom room;
                    AnimatronicId id;
                    if (!Enum.TryParse(l.room, true, out room))
                    {
                        Debug.LogError("[Levels] night " + number + ": unknown room \"" + l.room + "\" (use StoreRoom / FreezerRoom / Kitchen).", this);
                        continue;
                    }
                    if (!Enum.TryParse(l.animatronic, true, out id))
                    {
                        Debug.LogError("[Levels] night " + number + ": unknown animatronic \"" + l.animatronic + "\" (use Sheepy / Bearly / KeyKey).", this);
                        continue;
                    }

                    int level = l.level;
                    if (level > maxLevel)
                    {
                        Debug.LogWarning("[Levels] night " + number + ": " + id + " in " + room + " level " + level
                            + " is above maxLevel " + maxLevel + ", using " + maxLevel + ".", this);
                        level = maxLevel;
                    }

                    list.Add(new AnimatronicLevel { room = room, animatronic = id, level = Mathf.Max(0, level) });
                }
            }

            result[number - 1] = new NightLevels
            {
                name = "Night " + number,
                useDefaultLevels = n.useDefaultLevels,
                levels = list.ToArray(),
            };
        }

        jsonNights = result;
    }

    // Keep the "Night 1", "Night 2"... labels in the Inspector up to date, and re-read the JSON after a change
    private void OnValidate()
    {
        jsonNights = null;
        if (nights == null) return;
        for (int i = 0; i < nights.Length; i++)
        {
            if (nights[i] == null) nights[i] = new NightLevels();
            nights[i].name = "Night " + (i + 1);
        }
    }

    private void OnEnable()
    {
        jsonNights = null;
    }
}
