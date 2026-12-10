using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Modular audio driver for FryerScript: handles oil pour, speed-scaled oil splash,
/// fire toggle, dry-fire / reject alerts, cook / burn stingers, and continuous hot-oil / active-frying loops.
/// Auto-attached by FryerScript at runtime or pre-attached on Fryer Prefab.
/// </summary>
public class FryerAudio : MonoBehaviour
{
    [Header("References (empty = auto-found)")]
    [SerializeField] private FryerScript fryer;
    [Tooltip("Leave empty to use Resources/KitchenAudioLibrary automatically.")]
    [SerializeField] private KitchenAudioLibrary libraryOverride;

    [Header("Oil Splash Impact Scaling")]
    [SerializeField] private float speedForMaxSplash = 4f;
    [SerializeField] private float minSplashVolumeScale = 0.65f;
    [SerializeField] private float maxSplashVolumeScale = 1.15f;

    private AudioSource oneShotSource;
    private AudioSource ambientOilSource;
    private AudioSource activeFrySource;

    private KitchenAudioLibrary Library => libraryOverride != null ? libraryOverride : KitchenAudioLibrary.Default;

    private void Awake()
    {
        if (fryer == null)
        {
            fryer = GetComponent<FryerScript>();
            if (fryer == null && transform.parent != null)
                fryer = transform.parent.GetComponentInChildren<FryerScript>(true);
            if (fryer == null)
                fryer = GetComponentInChildren<FryerScript>(true);
        }

        oneShotSource = CreateLoopCapableSource("FryerAudio_OneShot", loop: false);
        ambientOilSource = CreateLoopCapableSource("FryerAudio_AmbientOilLoop", loop: true);
        activeFrySource = CreateLoopCapableSource("FryerAudio_ActiveFryLoop", loop: true);
    }

    private void OnEnable()
    {
        if (fryer == null) return;
        fryer.OilPoured += HandleOilPoured;
        fryer.OilSplashed += HandleOilSplashed;
        fryer.FriedFoodRemoved += HandleFriedFoodRemoved;
        fryer.PowerChanged += HandlePowerChanged;
        fryer.Cooked += HandleCooked;
        fryer.Burnt += HandleBurnt;
        fryer.DryFired += HandleDryFired;
        fryer.Rejected += HandleRejected;
    }

    private void OnDisable()
    {
        if (fryer != null)
        {
            fryer.OilPoured -= HandleOilPoured;
            fryer.OilSplashed -= HandleOilSplashed;
            fryer.FriedFoodRemoved -= HandleFriedFoodRemoved;
            fryer.PowerChanged -= HandlePowerChanged;
            fryer.Cooked -= HandleCooked;
            fryer.Burnt -= HandleBurnt;
            fryer.DryFired -= HandleDryFired;
            fryer.Rejected -= HandleRejected;
        }

        StopLoop(ambientOilSource);
        StopLoop(activeFrySource);
    }

    private void Update()
    {
        KitchenAudioLibrary lib = Library;
        if (fryer == null || lib == null)
        {
            StopLoop(ambientOilSource);
            StopLoop(activeFrySource);
            return;
        }

        AudioMixerGroup mixerGroup = lib.ResolveMixerGroup();
        bool oilHot = fryer.HasOil && fryer.IsOn;
        float ambientScale = fryer.HasCookingFood ? lib.activeFryingVolumeScale : lib.idleOilVolumeScale;

        UpdateLoop(ambientOilSource, lib.ambientHotOilLoop, oilHot, ambientScale, lib.ambientFadeSpeed, mixerGroup);
        UpdateLoop(activeFrySource, lib.activeFryingLoop, oilHot && fryer.HasCookingFood, 1f, lib.ambientFadeSpeed, mixerGroup);
    }

    private void HandleOilPoured() => PlayCue(Library != null ? Library.pourOil : null);
    private void HandleFriedFoodRemoved(GameObject _) => PlayCue(Library != null ? Library.takeFoodOutOfOil : null);
    private void HandlePowerChanged(bool _) => PlayCue(Library != null ? Library.fryerPowerToggle : null);
    private void HandleCooked(RecipeData _) => PlayCue(Library != null ? Library.fryFinished : null);
    private void HandleBurnt(RecipeData _) => PlayCue(Library != null ? Library.foodBurnt : null);
    private void HandleDryFired() => PlayCue(Library != null ? Library.fryerDryFire : null);
    private void HandleRejected(FoodData _) => PlayCue(Library != null ? Library.fryerReject : null);

    private void HandleOilSplashed(Vector3 worldPos, float impactSpeed)
    {
        KitchenAudioLibrary lib = Library;
        if (lib == null || lib.oilSplash == null) return;

        float t = speedForMaxSplash > 0.01f ? Mathf.Clamp01(impactSpeed / speedForMaxSplash) : 0.5f;
        float volumeScale = Mathf.Lerp(minSplashVolumeScale, maxSplashVolumeScale, t);
        lib.oilSplash.PlayAtPoint(worldPos, volumeScale, lib.ResolveMixerGroup());
    }

    private void PlayCue(SoundCue cue, float volumeScale = 1f)
    {
        KitchenAudioLibrary lib = Library;
        if (lib == null || cue == null) return;
        cue.PlayOneShot(oneShotSource, volumeScale, lib.ResolveMixerGroup());
    }

    private AudioSource CreateLoopCapableSource(string childName, bool loop)
    {
        GameObject child = new GameObject(childName);
        child.transform.SetParent(transform, false);
        AudioSource src = child.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        return src;
    }

    internal static void UpdateLoop(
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

    private static void StopLoop(AudioSource src)
    {
        if (src != null && src.isPlaying)
        {
            src.Stop();
            src.volume = 0f;
        }
    }
}
