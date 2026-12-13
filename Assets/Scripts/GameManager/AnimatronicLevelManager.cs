using System;
using System.Collections.Generic;
using UnityEngine;

// Sets the level of every animatronic in THIS scene when the scene starts.
// It is on the GameManager prefab, so every room (StoreRoom, FreezerRoom, Kitchen) has one.
//
// Where the level comes from (first one that has a value wins):
// 1. Custom night menu (CustomNightSettings)
// 2. Night Settings asset (NightLevelSettings): the level for this night + this room + this animatronic
// 3. Default Level in the list below (or the level already on the animatronic's dice)
//
// The animatronics in the scene are found automatically, the list below is optional.
// Level 0 = animatronic is off (and hidden if Hide When Level Zero is ticked).
public class AnimatronicLevelManager : MonoBehaviour
{
    [Serializable]
    private class Entry
    {
        public AnimatronicId id;                // which animatronic this entry is for
        public AnimatronicDice dice;            // empty = found automatically in the scene
        [Range(0, 21)] public int defaultLevel = 10;    // used when there is no Night Settings asset
    }

    [Header("Night Settings")]
    [Tooltip("The asset with every night's levels (Create > Game > Night Level Settings).")]
    [SerializeField] private NightLevelSettings nightSettings;

    [Tooltip("Ticked = the room is the scene name (StoreRoom / FreezerRoom / Kitchen).")]
    [SerializeField] private bool detectRoomFromScene = true;
    [SerializeField] private GameRoom room;

    [Tooltip("Editor only: play this night when pressing Play in this scene. 0 = use the saved night.")]
    [Min(0)]
    [SerializeField] private int testNight = 0;

    [Header("Optional")]
    [SerializeField] private Entry[] animatronics;

    // Level 0 = animatronic is off, so hide it completely
    [SerializeField] private bool hideWhenLevelZero = true;

    [SerializeField] private bool showDebugLog = true;

    public GameRoom Room
    {
        get { return room; }
    }

    private void Awake()
    {
        if (testNight > 0 && Application.isEditor) GameProgress.SetNight(testNight, false);

        if (detectRoomFromScene)
        {
            GameRoom found;
            if (Enum.TryParse(gameObject.scene.name, out found)) room = found;
            else Debug.LogWarning(name + ": scene '" + gameObject.scene.name + "' is not a GameRoom name, using " + room
                + ". Untick Detect Room From Scene and choose the room by hand.", this);
        }
    }

    private void Start()
    {
        ApplyLevels();
    }

    // Give every animatronic in this scene its level
    public void ApplyLevels()
    {
        int night = GameProgress.CurrentNight;
        Log("Night " + night + ", room " + room);

        foreach (KeyValuePair<AnimatronicDice, Entry> pair in FindTargets())
        {
            AnimatronicDice dice = pair.Key;
            Entry entry = pair.Value;

            int level;
            string source;
            if (CustomNightSettings.TryGetLevel(entry.id, out level)) source = "custom night";
            else if (nightSettings != null && nightSettings.TryGetLevel(night, room, entry.id, out level)) source = "night settings";
            else { level = entry.defaultLevel; source = "default"; }

            dice.SetLevel(level);

            // an animatronic that is not part of this night step yet (e.g. Bearly before 6 AM) stays off
            AnimatronicBase body = dice.GetComponent<AnimatronicBase>();
            bool hiddenByStage = body != null && body.HiddenAtCurrentStage;
            if (hideWhenLevelZero || hiddenByStage) dice.gameObject.SetActive(level > 0 && !hiddenByStage);

            Log(entry.id + " (" + dice.name + ") level " + level + " from " + source
                + (level == 0 ? " -> OFF" : "") + (hiddenByStage ? " -> hidden until a later step" : ""));
        }
    }

    // Change one animatronic's level while the game is running
    public void SetLevel(AnimatronicId id, int level)
    {
        CustomNightSettings.SetLevel(id, level);
        ApplyLevels();
    }

    // The animatronics in the list + every other animatronic found in this scene
    private Dictionary<AnimatronicDice, Entry> FindTargets()
    {
        var targets = new Dictionary<AnimatronicDice, Entry>();

        if (animatronics != null)
        {
            foreach (Entry entry in animatronics)
            {
                if (entry != null && entry.dice != null) targets[entry.dice] = entry;
            }
        }

        AnimatronicBase[] bodies = FindObjectsByType<AnimatronicBase>(FindObjectsInactive.Include);
        foreach (AnimatronicBase body in bodies)
        {
            if (body.gameObject.scene != gameObject.scene) continue;
            if (!body.HasProfile) continue;     // AnimatronicBase already logged the missing profile

            AnimatronicDice dice = body.GetComponent<AnimatronicDice>();
            if (dice == null || targets.ContainsKey(dice)) continue;

            Entry fromList = FindEntry(body.Id);
            targets[dice] = new Entry
            {
                id = body.Id,
                dice = dice,
                defaultLevel = fromList != null ? fromList.defaultLevel : dice.Level,
            };
        }

        return targets;
    }

    private Entry FindEntry(AnimatronicId id)
    {
        if (animatronics == null) return null;
        foreach (Entry entry in animatronics)
        {
            if (entry != null && entry.id == id) return entry;
        }
        return null;
    }

    private void Log(string message)
    {
        if (showDebugLog) Debug.Log("[Levels] " + message);
    }
}
