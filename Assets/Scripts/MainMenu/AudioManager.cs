using UnityEngine;
using UnityEngine.Audio;

// summary
// Global audio manager: plays BGM and SFX and controls their volume. Volumes are saved with PlayerPrefs.
// Place it in the first scene (main menu); it persists across scenes.
//
// Volume goes through an Audio Mixer (rubric: "Audio Mixer with exposed volume parameters"):
// 1. Create > Audio Mixer, add two groups under Master: BGM and SFX.
// 2. On each group, right click the Volume in the Inspector > "Expose ... to script",
//    then rename the exposed parameters (Audio Mixer window, top right) to BGMVolume and SFXVolume.
// 3. Set the BGM Source's Output to the BGM group and the SFX Source's Output to the SFX group.
// 4. Drag the mixer into Mixer below.
// Every other AudioSource in the game (KeyKey's voice, doors...) should also output to the SFX group,
// then the SFX slider controls them too.
// Without a mixer it falls back to setting the two AudioSources' volume directly.
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private const float MinDecibels = -80f;   // the mixer's "silent"

    [Header("Audio Mixer")]
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private string bgmVolumeParameter = "BGMVolume";
    [SerializeField] private string sfxVolumeParameter = "SFXVolume";

    [Header("Audio Sources")]
    [SerializeField] private AudioSource bgmSource;   // Enable Loop on this one
    [SerializeField] private AudioSource sfxSource;

    [Header("Default Clips")]
    [SerializeField] private AudioClip defaultBgm;
    [SerializeField] private AudioClip defaultClick;

    [Header("SFX Variation")]
    [SerializeField] private Vector2 sfxPitchRange = new Vector2(0.95f, 1.05f);

    [Tooltip("Seconds between two volume preview clicks while dragging the SFX slider.")]
    [SerializeField] private float previewCooldown = 0.15f;

    private const string KeyBgmVol = "BgmVolume";
    private const string KeySfxVol = "SfxVolume";

    public float BgmVolume { get; private set; }
    public float SfxVolume { get; private set; }

    public AudioMixerGroup SfxMixerGroup => sfxSource != null ? sfxSource.outputAudioMixerGroup : null;

    public AudioMixerGroup BgmMixerGroup => bgmSource != null ? bgmSource.outputAudioMixerGroup : null;

    public static AudioMixerGroup EffectiveSfxGroup => Instance != null ? Instance.SfxMixerGroup : null;

    // When an AudioMixer is active, the mixer group handles attenuation so individual sources stay at 1.0.
    // Without a mixer, scale by AudioManager.SfxVolume (or saved PlayerPrefs when played directly in a room).
    public static float EffectiveSfxVolume
    {
        get
        {
            if (Instance != null) return Instance.mixer != null ? 1f : Instance.SfxVolume;
            return PlayerPrefs.GetFloat(KeySfxVol, 0.8f);
        }
    }

    // Same idea for background sounds outside the BGM source (e.g. the rain loop): scale by the BGM slider.
    public static float EffectiveBgmVolume
    {
        get
        {
            if (Instance != null) return Instance.mixer != null ? 1f : Instance.BgmVolume;
            return PlayerPrefs.GetFloat(KeyBgmVol, 0.6f);
        }
    }

    private float lastPreviewTime = -1f;

    private void Awake()
    {
        // prevent duplicates when returning to the main menu scene
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        BgmVolume = PlayerPrefs.GetFloat(KeyBgmVol, 0.6f);
        SfxVolume = PlayerPrefs.GetFloat(KeySfxVol, 0.8f);
    }

    private void Start()
    {
        // the mixer only accepts SetFloat after Awake, so apply here
        Apply();
        // the menu music only plays in the main menu (the Tutorial scene has an AudioManager too)
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenu") PlayDefaultBgm();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // push the current volumes to the mixer (or straight to the sources if there is no mixer)
    private void Apply()
    {
        if (mixer != null)
        {
            mixer.SetFloat(bgmVolumeParameter, ToDecibels(BgmVolume));
            mixer.SetFloat(sfxVolumeParameter, ToDecibels(SfxVolume));
            return;
        }

        if (bgmSource != null) bgmSource.volume = BgmVolume;
        if (sfxSource != null) sfxSource.volume = SfxVolume;
    }

    // slider 0..1 -> mixer decibels (the ear hears volume on a log scale)
    private static float ToDecibels(float volume)
    {
        return volume <= 0.0001f ? MinDecibels : Mathf.Log10(volume) * 20f;
    }

    public void PlayBgm(AudioClip clip)
    {
        // skip if this clip is already playing
        if (clip == null || bgmSource == null || (bgmSource.clip == clip && bgmSource.isPlaying)) return;
        bgmSource.clip = clip;
        bgmSource.loop = true;
        bgmSource.Play();
    }

    // back to the menu music (GameSfx calls this when the MainMenu loads after a night)
    // GameAudioLibrary > Menu Music wins over Default Bgm when it is set
    public void PlayDefaultBgm()
    {
        GameAudioLibrary lib = GameAudioLibrary.Default;
        PlayBgm(lib != null && lib.menuMusic != null ? lib.menuMusic : defaultBgm);
    }

    public void StopBgm()
    {
        if (bgmSource == null) return;
        bgmSource.Stop();
        bgmSource.clip = null;
    }

    public void PlaySfx(AudioClip clip)
    {
        // fall back to the default click sound if no clip is given
        if (clip == null) clip = defaultClick;
        if (clip == null || sfxSource == null) return;

        sfxSource.pitch = Random.Range(sfxPitchRange.x, sfxPitchRange.y);
        sfxSource.PlayOneShot(clip);
    }

    // a click so the player hears the new SFX volume (limited, so dragging the slider does not spam it)
    public void PlaySfxPreview()
    {
        if (Time.unscaledTime - lastPreviewTime < previewCooldown) return;
        lastPreviewTime = Time.unscaledTime;
        PlaySfx(null);
    }

    public void SetBgmVolume(float v)
    {
        BgmVolume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(KeyBgmVol, BgmVolume);
        Apply();
    }

    public void SetSfxVolume(float v)
    {
        SfxVolume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(KeySfxVol, SfxVolume);
        Apply();
    }
}
