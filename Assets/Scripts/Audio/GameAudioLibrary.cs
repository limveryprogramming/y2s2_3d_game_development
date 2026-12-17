using System;
using UnityEngine;
using UnityEngine.Audio;

// summary
// Single unified audio library for the entire game at Resources/GameAudioLibrary:
// doors, footsteps, the power switch, ambience, animatronic sounds, KeyKey's recorded lines,
// Boss / player night dialogue, and modular OOP kitchen audio sections (Fryer, Bowl, Player Food & Tools).
//
// Scripts find it automatically via GameAudioLibrary.Default (or GameSfx.Lib). Swap a clip here to change
// it everywhere; an empty slot means no sound (KeyKey falls back to its babble voice).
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
    [Tooltip("KeyKey's jumpscare scream (currently the same clip as Bearly's).")]
    public AudioClip keyKeyJumpscare;
    [Range(0f, 1.5f)] public float animatronicVolume = 1f;
    [Range(0f, 1.5f)] public float jumpscareVolume = 1f;
    [Tooltip("Extra volume for Sheepy's jumpscare only (times Jumpscare Volume).")]
    [Range(0f, 1.5f)] public float sheepyJumpscareVolume = 0.3f;
    [Tooltip("Extra volume for Sheepy's running and retreat laugh (times Animatronic Volume).")]
    [Range(0f, 1.5f)] public float sheepyVolume = 0.5f;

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
    [Tooltip("Main menu music (uses the Music slider). Empty = AudioManager's Default Bgm.")]
    public AudioClip menuMusic;
    [Tooltip("Background music in the rooms below (replaces the menu music there, uses the Music slider). " +
             "Empty = no music loop in those rooms (the menu music stops there).")]
    public AudioClip roomMusic;
    public string[] roomMusicScenes = { "Hallway", "Kitchen", "StoreRoom", "FreezerRoom" };
    [Tooltip("Background sound played once every now and then in the Room Music Scenes (uses the Sound Effects slider).")]
    public AudioClip roomOccasional;
    [Tooltip("Random wait between two plays of Room Occasional (seconds, min / max).")]
    public Vector2 roomOccasionalGap = new Vector2(40f, 80f);
    [Range(0f, 1.5f)] public float roomOccasionalVolume = 0.7f;
    [Tooltip("Extra looping ambience per scene (e.g. the freezer's air conditioner).")]
    public SceneLoop[] sceneLoops = Array.Empty<SceneLoop>();
    [Tooltip("Played when 6 AM is clocked out (Hallway clock-out card).")]
    public AudioClip clockOutBell;
    [Tooltip("Victory music for the ending (after the final night is clocked out): starts with the cheque picture " +
             "and keeps playing (Music slider) until the main menu music takes over.")]
    public AudioClip endingMusic;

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
        [Tooltip("Optional: subtitle split into timed parts that follow the voice. When set, these are shown instead of Subtitle.")]
        public SubtitleCue[] cues = Array.Empty<SubtitleCue>();
    }

    [Serializable]
    public class SubtitleCue
    {
        [Tooltip("Seconds into the clip when this part starts.")]
        [Min(0f)] public float time;
        [TextArea] public string text;
    }

    // ---------- mixer & modular kitchen audio ----------

    [Header("Mixer (optional - falls back to AudioManager SFX group)")]
    public AudioMixerGroup sfxMixerGroup;

    [Header("Kitchen - Fryer")]
    public FryerAudioModule fryer = new FryerAudioModule();

    [Header("Kitchen - Bowl & Battering")]
    public BowlAudioModule bowl = new BowlAudioModule();

    [Header("Kitchen - Player Food & Tools")]
    public PlayerKitchenAudioModule kitchenPlayer = new PlayerKitchenAudioModule();

    [Header("Custom Named Cues (Extensible)")]
    [Tooltip("Add custom named cues here and trigger via GameSfx.PlayCustom(\"id\", pos) or driver.PlayCustomCue(\"id\").")]
    public NamedSoundEntry[] customCues;

    public AudioMixerGroup ResolveSfxMixerGroup()
    {
        return sfxMixerGroup != null ? sfxMixerGroup : AudioManager.EffectiveSfxGroup;
    }

    public bool TryGetCustomCue(string id, out SoundCue cue)
    {
        if (!string.IsNullOrEmpty(id) && customCues != null)
        {
            for (int i = 0; i < customCues.Length; i++)
            {
                if (string.Equals(customCues[i].id, id, StringComparison.OrdinalIgnoreCase) &&
                    customCues[i].cue != null)
                {
                    cue = customCues[i].cue;
                    return true;
                }
            }
        }

        cue = null;
        return false;
    }

    public void PlayCustom(string id, Vector3 worldPos, float volumeScale = 1f)
    {
        if (TryGetCustomCue(id, out SoundCue cue))
        {
            cue.PlayAtPoint(worldPos, volumeScale, ResolveSfxMixerGroup());
        }
    }
}
