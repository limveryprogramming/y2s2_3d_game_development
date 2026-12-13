using System;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Reusable OOP audio cue supporting multiple clip variations, random pitch range,
/// 2D/3D spatial blend, distance rolloff, and AudioMixer routing.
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

    [Tooltip("0 = 2D (head/UI), 1 = 3D positional sound in the room.")]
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

        // Avoid repeating the same clip twice in a row when variations exist.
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

/// <summary>
/// Maps a specific FoodData asset to a custom SoundCue override.
/// </summary>
[Serializable]
public struct FoodSoundEntry
{
    public FoodData food;
    public SoundCue cue;
}

/// <summary>
/// Maps a string cue ID to a custom SoundCue inside GameAudioLibrary.
/// </summary>
[Serializable]
public struct NamedSoundEntry
{
    public string id;
    public SoundCue cue;
}
