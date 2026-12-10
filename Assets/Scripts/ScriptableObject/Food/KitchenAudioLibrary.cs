using System;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Reusable Inspector slot representing a single sound effect (or random pool of variations).
/// Drag one or more clips in, adjust volume/pitch/3D settings, and leave empty safely when unused.
/// </summary>
[Serializable]
public class SoundCue
{
    [Tooltip("Add 1 or more clips; a random non-repeating clip is picked each time.")]
    public AudioClip[] clips;

    [Range(0f, 1.5f)]
    public float volume = 1f;

    [Tooltip("Min/max random pitch multiplier (0,0 = fixed 1.0).")]
    public Vector2 pitchRange = new Vector2(0.95f, 1.05f);

    [Tooltip("0 = 2D (head/UI), 1 = 3D positional sound in the kitchen.")]
    [Range(0f, 1f)]
    public float spatialBlend = 1f;

    [Min(0.1f)]
    public float minDistance = 1.5f;

    [Min(0.5f)]
    public float maxDistance = 12f;

    [NonSerialized] private int lastClipIndex = -1;

    public static SoundCue Create3D(float defaultVolume = 1f)
    {
        return new SoundCue
        {
            volume = defaultVolume,
            spatialBlend = 1f,
            minDistance = 1.5f,
            maxDistance = 12f,
        };
    }

    public static SoundCue Create2D(float defaultVolume = 1f)
    {
        return new SoundCue
        {
            volume = defaultVolume,
            spatialBlend = 0f,
            minDistance = 1.5f,
            maxDistance = 12f,
        };
    }

    public bool HasClips
    {
        get
        {
            if (clips == null) return false;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null) return true;
            }
            return false;
        }
    }

    public AudioClip PickClip()
    {
        if (clips == null || clips.Length == 0) return null;

        int validCount = 0;
        AudioClip single = null;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null)
            {
                validCount++;
                single = clips[i];
            }
        }

        if (validCount == 0) return null;
        if (validCount == 1) return single;

        // Pick from valid clips without repeating the previous index back-to-back
        for (int attempt = 0; attempt < 6; attempt++)
        {
            int idx = UnityEngine.Random.Range(0, clips.Length);
            if (clips[idx] != null && idx != lastClipIndex)
            {
                lastClipIndex = idx;
                return clips[idx];
            }
        }

        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null)
            {
                lastClipIndex = i;
                return clips[i];
            }
        }
        return null;
    }

    public float PickPitch()
    {
        if (pitchRange.x <= 0f && pitchRange.y <= 0f) return 1f;
        float min = Mathf.Min(pitchRange.x, pitchRange.y);
        float max = Mathf.Max(pitchRange.x, pitchRange.y);
        return Mathf.Clamp(UnityEngine.Random.Range(min, max), 0.1f, 3f);
    }

    public void ConfigureSource(AudioSource source, AudioMixerGroup mixerGroup)
    {
        if (source == null) return;
        source.outputAudioMixerGroup = mixerGroup;
        source.spatialBlend = spatialBlend;
        source.minDistance = Mathf.Max(0.1f, minDistance);
        source.maxDistance = Mathf.Max(source.minDistance + 0.1f, maxDistance);
        source.rolloffMode = AudioRolloffMode.Logarithmic;
    }

    public void PlayOneShot(AudioSource source, float volumeScale = 1f, AudioMixerGroup mixerGroup = null)
    {
        if (source == null || !HasClips) return;
        AudioClip clip = PickClip();
        if (clip == null) return;

        ConfigureSource(source, mixerGroup);
        source.volume = 1f;
        source.pitch = PickPitch();
        float finalVol = Mathf.Max(0f, volume * volumeScale * AudioManager.EffectiveSfxVolume);
        source.PlayOneShot(clip, finalVol);
    }

    public void PlayAtPoint(Vector3 worldPos, float volumeScale = 1f, AudioMixerGroup mixerGroup = null)
    {
        if (!HasClips) return;
        AudioClip clip = PickClip();
        if (clip == null) return;

        GameObject go = new GameObject("SFX_" + clip.name);
        go.transform.position = worldPos;

        AudioSource source = go.AddComponent<AudioSource>();
        ConfigureSource(source, mixerGroup);
        source.playOnAwake = false;
        source.loop = false;
        source.clip = clip;
        source.pitch = PickPitch();
        source.volume = Mathf.Clamp01(volume * volumeScale * AudioManager.EffectiveSfxVolume);
        source.Play();

        float lifetime = clip.length / Mathf.Max(0.1f, source.pitch) + 0.15f;
        UnityEngine.Object.Destroy(go, lifetime);
    }
}

[Serializable]
public struct FoodSoundEntry
{
    public FoodData food;
    public SoundCue cue;
}

[Serializable]
public struct NamedSoundEntry
{
    public string id;
    public SoundCue cue;
}

/// <summary>
/// Central modular sound bank for kitchen stations, battering, frying ambient loops, and item interactions.
/// Assign AudioClips on Assets/Resources/KitchenAudioLibrary.asset — no scene wiring required.
/// </summary>
[CreateAssetMenu(fileName = "KitchenAudioLibrary", menuName = "Game/Food/Kitchen Audio Library")]
public class KitchenAudioLibrary : ScriptableObject
{
    public const string ResourcePath = "KitchenAudioLibrary";

    private static KitchenAudioLibrary cachedDefault;
    private static bool loadAttempted;

    public static KitchenAudioLibrary Default
    {
        get
        {
            if (!loadAttempted)
            {
                loadAttempted = true;
                cachedDefault = Resources.Load<KitchenAudioLibrary>(ResourcePath);
            }
            return cachedDefault;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        cachedDefault = null;
        loadAttempted = false;
    }

    [Header("Mixer (optional — falls back to AudioManager SFX group)")]
    public AudioMixerGroup sfxMixerGroup;

    [Header("Fryer — One-Shots")]
    [Tooltip("Played when pouring oil from the oil bottle into the fryer.")]
    public SoundCue pourOil = SoundCue.Create3D(1f);

    [Tooltip("Played at the oil surface when food drops into the fryer (volume scales with drop speed).")]
    public SoundCue oilSplash = SoundCue.Create3D(1f);

    [Tooltip("Played when freshly fried food is lifted/taken out of the oil.")]
    public SoundCue takeFoodOutOfOil = SoundCue.Create3D(0.9f);

    [Tooltip("Played when toggling the fryer fire switch on or off.")]
    public SoundCue fryerPowerToggle = SoundCue.Create3D(0.85f);

    [Tooltip("Played when a food item finishes frying.")]
    public SoundCue fryFinished = SoundCue.Create3D(0.85f);

    [Tooltip("Played when food burns / overcooks.")]
    public SoundCue foodBurnt = SoundCue.Create3D(0.9f);

    [Tooltip("Played when turning the fryer fire on without oil.")]
    public SoundCue fryerDryFire = SoundCue.Create3D(1f);

    [Tooltip("Played when invalid / unbattered food is dropped into a strict fryer or station.")]
    public SoundCue fryerReject = SoundCue.Create3D(0.9f);

    [Header("Fryer — Ambient Oil & Frying Loops")]
    [Tooltip("Continuously loops while the fryer has oil and fire is ON.")]
    public SoundCue ambientHotOilLoop = SoundCue.Create3D(0.75f);

    [Tooltip("Volume multiplier for ambientHotOilLoop when oil is hot but empty.")]
    [Range(0f, 1.5f)]
    public float idleOilVolumeScale = 0.45f;

    [Tooltip("Volume multiplier for ambientHotOilLoop while food is actively frying inside.")]
    [Range(0f, 1.5f)]
    public float activeFryingVolumeScale = 1f;

    [Min(0.1f)]
    public float ambientFadeSpeed = 3.5f;

    [Tooltip("Optional extra sizzle loop layered only while food is actively frying inside the oil.")]
    public SoundCue activeFryingLoop = SoundCue.Create3D(0.85f);

    [Header("Bowl & Battering")]
    [Tooltip("Played when adding Flour to the bowl.")]
    public SoundCue addFlour = SoundCue.Create3D(0.9f);

    [Tooltip("Played when adding Seasoning (or fallback when no per-seasoning override matches).")]
    public SoundCue addSeasoning = SoundCue.Create3D(0.9f);

    [Tooltip("Loops while a timed batter recipe (cookTime > 0) is running in the bowl.")]
    public SoundCue batteringLoop = SoundCue.Create3D(0.85f);

    [Tooltip("Played when battering completes (fires for instant cookTime = 0 recipes too).")]
    public SoundCue batterComplete = SoundCue.Create3D(0.95f);

    [Tooltip("Played when food lands or is placed into a bowl.")]
    public SoundCue placeInBowl = SoundCue.Create3D(0.8f);

    [Tooltip("Played when dumping / clearing seasonings from the bowl.")]
    public SoundCue clearBowl = SoundCue.Create3D(0.85f);

    [Tooltip("Optional per-seasoning overrides (assign specific FoodData for unique clips).")]
    public FoodSoundEntry[] customSeasoningSounds;

    [Header("Player Pickup, Drop & Tools")]
    public SoundCue pickupFood = SoundCue.Create2D(0.85f);
    public SoundCue pickupTool = SoundCue.Create2D(0.85f);
    public SoundCue dropItem = SoundCue.Create2D(0.8f);
    public SoundCue knifeCut = SoundCue.Create2D(0.95f);
    public SoundCue bagStore = SoundCue.Create2D(0.85f);
    public SoundCue bagTakeOut = SoundCue.Create2D(0.85f);
    public SoundCue foodDroppedOnFloor = SoundCue.Create2D(0.9f);

    [Tooltip("Optional per-item overrides when picking up specific FoodData assets.")]
    public FoodSoundEntry[] customPickupSounds;

    [Header("Custom Named Cues (Extensible)")]
    [Tooltip("Add any custom named sound cues here and trigger via Library.PlayCustom(\"id\", pos).")]
    public NamedSoundEntry[] customCues;

    public AudioMixerGroup ResolveMixerGroup()
    {
        return sfxMixerGroup != null ? sfxMixerGroup : AudioManager.EffectiveSfxGroup;
    }

    public SoundCue GetSeasoningCue(FoodData seasoning)
    {
        if (seasoning != null && customSeasoningSounds != null)
        {
            for (int i = 0; i < customSeasoningSounds.Length; i++)
            {
                if (customSeasoningSounds[i].food == seasoning &&
                    customSeasoningSounds[i].cue != null &&
                    customSeasoningSounds[i].cue.HasClips)
                {
                    return customSeasoningSounds[i].cue;
                }
            }
        }

        if (seasoning != null && !string.IsNullOrEmpty(seasoning.foodName) &&
            seasoning.foodName.IndexOf("flour", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            if (addFlour != null && addFlour.HasClips) return addFlour;
        }

        return addSeasoning;
    }

    public SoundCue GetPickupCue(GameObject item)
    {
        if (item != null && item.TryGetComponent(out FoodScript foodScript) && foodScript.foodData != null)
        {
            if (customPickupSounds != null)
            {
                for (int i = 0; i < customPickupSounds.Length; i++)
                {
                    if (customPickupSounds[i].food == foodScript.foodData &&
                        customPickupSounds[i].cue != null &&
                        customPickupSounds[i].cue.HasClips)
                    {
                        return customPickupSounds[i].cue;
                    }
                }
            }

            if (pickupFood != null && pickupFood.HasClips) return pickupFood;
            return pickupTool;
        }

        if (pickupTool != null && pickupTool.HasClips) return pickupTool;
        return pickupFood;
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
            cue.PlayAtPoint(worldPos, volumeScale, ResolveMixerGroup());
        }
    }
}
