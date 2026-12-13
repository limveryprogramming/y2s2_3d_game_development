using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Shared MonoBehaviour base handling child AudioSource creation, one-shot cue playback,
/// positional cue spawning, and smooth volume-faded looping AudioSources.
/// </summary>
public abstract class KitchenAudioDriverBase : MonoBehaviour
{
    protected AudioSource OneShotSource { get; private set; }

    protected AudioSource CreateChildSource(string childName, bool loop)
    {
        GameObject child = new GameObject(childName);
        child.transform.SetParent(transform, false);
        AudioSource src = child.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        return src;
    }

    protected void EnsureOneShotSource(string childName)
    {
        if (OneShotSource == null)
        {
            OneShotSource = CreateChildSource(childName, loop: false);
        }
    }

    protected void PlayOneShotCue(SoundCue cue, AudioMixerGroup mixerGroup, float volumeScale = 1f)
    {
        if (cue == null || OneShotSource == null) return;
        cue.PlayOneShot(OneShotSource, volumeScale, mixerGroup);
    }

    protected void PlayCueAtPoint(SoundCue cue, Vector3 worldPos, AudioMixerGroup mixerGroup, float volumeScale = 1f)
    {
        if (cue == null) return;
        cue.PlayAtPoint(worldPos, volumeScale, mixerGroup);
    }

    protected void UpdateFadedLoop(
        AudioSource src,
        SoundCue cue,
        bool shouldPlay,
        float volumeScale,
        float fadeSpeed,
        AudioMixerGroup mixerGroup)
    {
        if (src == null) return;

        float targetVol = shouldPlay && cue != null && cue.HasClips
            ? Mathf.Clamp01(cue.volume * volumeScale * AudioManager.EffectiveSfxVolume)
            : 0f;

        if (targetVol > 0.001f)
        {
            if (!src.isPlaying)
            {
                AudioClip clip = cue.PickClip();
                if (clip != null)
                {
                    cue.ConfigureSource(src, mixerGroup);
                    src.clip = clip;
                    src.loop = true;
                    src.pitch = cue.PickPitch();
                    src.volume = 0f;
                    src.Play();
                }
            }
            else
            {
                cue.ConfigureSource(src, mixerGroup);
            }
        }

        if (src.isPlaying)
        {
            src.volume = Mathf.MoveTowards(src.volume, targetVol, Mathf.Max(0.1f, fadeSpeed) * Time.deltaTime);
            if (targetVol <= 0.001f && src.volume <= 0.001f)
            {
                src.Stop();
                src.volume = 0f;
            }
        }
    }

    protected void StopLoop(AudioSource src)
    {
        if (src != null && src.isPlaying)
        {
            src.Stop();
            src.volume = 0f;
        }
    }
}

/// <summary>
/// Generic OOP audio driver connecting a target kitchen Component to the unified GameAudioLibrary.
/// </summary>
public abstract class KitchenAudioDriver<TTarget> : KitchenAudioDriverBase
    where TTarget : Component
{
    [Header("Audio Library Override (empty = uses Resources/GameAudioLibrary)")]
    [SerializeField] private GameAudioLibrary libraryOverride;

    public GameAudioLibrary Library => libraryOverride != null ? libraryOverride : GameSfx.Lib;

    protected AudioMixerGroup MixerGroup
    {
        get
        {
            GameAudioLibrary lib = Library;
            return lib != null ? lib.ResolveSfxMixerGroup() : AudioManager.EffectiveSfxGroup;
        }
    }

    protected abstract TTarget Target { get; set; }

    protected virtual string OneShotSourceName => GetType().Name + "_OneShot";

    protected virtual void Awake()
    {
        if (Target == null)
        {
            Target = FindTarget();
        }

        EnsureOneShotSource(OneShotSourceName);
        InitializeExtraSources();
    }

    protected virtual void OnEnable()
    {
        OnBeforeSubscribe();
        TTarget target = Target;
        if (target != null)
        {
            Subscribe(target);
        }
        SubscribeGlobalEvents();
    }

    protected virtual void OnDisable()
    {
        TTarget target = Target;
        if (target != null)
        {
            Unsubscribe(target);
        }
        UnsubscribeGlobalEvents();
        StopAllLoops();
    }

    protected virtual TTarget FindTarget()
    {
        return GetComponentInParent<TTarget>();
    }

    protected virtual void InitializeExtraSources() { }
    protected virtual void OnBeforeSubscribe() { }
    protected abstract void Subscribe(TTarget target);
    protected abstract void Unsubscribe(TTarget target);
    protected virtual void SubscribeGlobalEvents() { }
    protected virtual void UnsubscribeGlobalEvents() { }
    protected virtual void StopAllLoops() { }

    protected void PlayCue(SoundCue cue, float volumeScale = 1f)
    {
        if (cue == null) return;
        PlayOneShotCue(cue, MixerGroup, volumeScale);
    }

    protected void PlayCueAt(SoundCue cue, Vector3 worldPos, float volumeScale = 1f)
    {
        if (cue == null) return;
        PlayCueAtPoint(cue, worldPos, MixerGroup, volumeScale);
    }

    protected void DriveLoop(AudioSource src, SoundCue cue, bool shouldPlay, float volumeScale, float fadeSpeed)
    {
        UpdateFadedLoop(src, cue, shouldPlay, volumeScale, fadeSpeed, MixerGroup);
    }

    public void PlayCustomCue(string cueId, float volumeScale = 1f)
    {
        GameAudioLibrary lib = Library;
        if (lib != null && lib.TryGetCustomCue(cueId, out SoundCue cue))
        {
            PlayCue(cue, volumeScale);
        }
    }
}
