using System;
using UnityEngine;

// summary
// Every game sound that is NOT a kitchen / cooking sound (those are in KitchenAudioLibrary) in one asset:
// doors, footsteps, the power switch, ambience, animatronic sounds, KeyKey's recorded lines and the
// Boss / player lines of every night.
//
// The asset lives at Resources/GameAudioLibrary, so scripts find it on their own (GameAudioLibrary.Default):
// nothing has to be dragged into the scenes. Swap a clip here to change it everywhere.
// An empty slot just means "no sound" (KeyKey falls back to his babble voice).
[CreateAssetMenu(fileName = "GameAudioLibrary", menuName = "Game/Audio/Game Audio Library")]
public class GameAudioLibrary : ScriptableObject
{
    private const string ResourcePath = "GameAudioLibrary";

    private static GameAudioLibrary cached;
    private static bool searched;

    // Resources/GameAudioLibrary, or null when the asset is missing (every sound is then skipped)
    public static GameAudioLibrary Default
    {
        get
        {
            if (!searched)
            {
                searched = true;
                cached = Resources.Load<GameAudioLibrary>(ResourcePath);
                if (cached == null) Debug.LogWarning("[Audio] Resources/" + ResourcePath + " not found, game sounds are off.");
            }
            return cached;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        cached = null;
        searched = false;
    }

    // ---------- doors ----------

    [Header("Doors")]
    [Tooltip("SceneDoor: the player walks through a door to another room.")]
    public AudioClip doorOpen;
    [Tooltip("SceneDoor: the player tries a locked door.")]
    public AudioClip doorLocked;
    [Tooltip("AnimatronicDoor: the door starts swinging open by itself.")]
    public AudioClip doorCreak;
    [Tooltip("AnimatronicDoor: an animatronic starts pushing the door (Bearly knocking).")]
    public AudioClip doorKnock;
    [Tooltip("Main menu: the player starts a night.")]
    public AudioClip menuEnterDoor;
    [Range(0f, 1.5f)] public float doorVolume = 0.9f;

    // ---------- player ----------

    [Header("Player")]
    public AudioClip footstep;
    [Tooltip("Seconds between two steps at the player's base speed (faster = shorter).")]
    [Min(0.1f)] public float footstepInterval = 0.5f;
    [Range(0f, 1.5f)] public float footstepVolume = 0.45f;

    // ---------- animatronics ----------

    [Header("Animatronics")]
    [Tooltip("Played where an animatronic starts moving (Sheepy starts running, Bearly leaves his spot).")]
    public AudioClip animatronicMove;
    [Tooltip("Sheepy: the player looked at it and it backs away.")]
    public AudioClip sheepyRetreatLaugh;
    public AudioClip sheepyJumpscare;
    public AudioClip bearlyJumpscare;
    [Range(0f, 1.5f)] public float animatronicVolume = 1f;
    [Range(0f, 1.5f)] public float jumpscareVolume = 1f;

    // ---------- power switch / lights ----------

    [Header("Power Switch (Store Room)")]
    [Tooltip("The player starts pulling the lever.")]
    public AudioClip leverPull;
    [Tooltip("Loops while the lever is being pulled (charging / turning off).")]
    public AudioClip electricHum;
    [Tooltip("Fully charged: the power is back on.")]
    public AudioClip powerOn;
    [Tooltip("Turn Off mode reached 0%.")]
    public AudioClip powerOff;
    [Tooltip("One is picked at random for every spark burst.")]
    public AudioClip[] sparks;
    [Range(0f, 1.5f)] public float electricVolume = 0.8f;

    [Header("Lights (RoomBlackout)")]
    public AudioClip lightsOff;
    public AudioClip lightsOn;
    [Tooltip("Scary sting on top of the lights going off.")]
    public AudioClip blackoutSting;
    [Range(0f, 1.5f)] public float lightsVolume = 0.9f;

    // ---------- ambience / music ----------

    [Header("Ambience")]
    [Tooltip("Rain loop for RainController when it has no Rain Loop source of its own.")]
    public AudioClip rain;
    [Tooltip("Background music in the rooms below (replaces the menu music there, uses the Music slider).")]
    public AudioClip roomMusic;
    public string[] roomMusicScenes = { "Hallway", "Kitchen", "StoreRoom", "FreezerRoom" };
    [Tooltip("Extra looping ambience per scene (e.g. the freezer's air conditioner).")]
    public SceneLoop[] sceneLoops = Array.Empty<SceneLoop>();
    [Tooltip("Played when 6 AM is clocked out (Hallway clock-out card).")]
    public AudioClip clockOutBell;

    [Serializable]
    public class SceneLoop
    {
        public string scene;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.5f;
    }

    // ---------- KeyKey ----------

    [Header("KeyKey recorded lines (empty = babble voice)")]
    [Tooltip("Order / complete line for every dish. Used when tonight's order is only that dish.")]
    public DishLines[] keyKeyDishes = Array.Empty<DishLines>();
    [Tooltip("\"Good. Next!\" after a step.")]
    public AudioClip keyKeyGoodNext;
    [Tooltip("Multi-dish order: a dish is done and the next one is the SAME dish.")]
    public AudioClip keyKeyDishServedSame;
    [Tooltip("Multi-dish order: a dish is done and the next one is a DIFFERENT dish.")]
    public AudioClip keyKeyDishServedNext;
    [Tooltip("Anger full, KeyKey starts chasing.")]
    public AudioClip keyKeyChased;

    [Serializable]
    public class DishLines
    {
        public FoodData dish;
        public AudioClip order;
        public AudioClip complete;
    }

    public DishLines FindDish(FoodData food)
    {
        if (food == null || keyKeyDishes == null) return null;
        foreach (DishLines d in keyKeyDishes)
        {
            if (d != null && d.dish == food) return d;
        }
        return null;
    }

    // ---------- night dialogue ----------

    [Header("Night dialogue (Boss / player)")]
    [Tooltip("Tutorial lot: starts with the car intro and keeps playing after it ends (Night and Trigger are not used here).")]
    public NightLine carIntroLine = new NightLine();
    [Tooltip("ShiftStart lines: the Hallway stays black (NIGHT X card) until the line has finished, then fades in.")]
    public NightLine[] nightLines = Array.Empty<NightLine>();
    [Range(0f, 1.5f)] public float dialogueVolume = 1f;

    public enum NightTrigger
    {
        ShiftStart,     // the "NIGHT X" card in the Hallway faded out
        SheepySeen,     // the player looked at Sheepy while it was running at them
        BearlyAtDoor,   // Bearly started pushing a door
    }

    [Serializable]
    public class NightLine
    {
        [Min(1)] public int night = 1;
        public NightTrigger trigger;
        [Tooltip("Only in this scene (empty = any scene).")]
        public string scene;
        public string speaker = "Boss";
        public Color speakerColor = new Color(0.6f, 0.85f, 1f);
        [Tooltip("Shown as a subtitle while the clip plays. Empty = voice only.")]
        [TextArea] public string subtitle;
        public AudioClip clip;
    }
}
