using UnityEngine;

// summary
// Global audio manager: handles BGM and SFX. Volume and mute states are saved with PlayerPrefs.
// Place it in the first scene (main menu); it persists across scenes.

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Audio Sources")]
    [SerializeField] AudioSource bgmSource;   // Enable Loop on this one
    [SerializeField] AudioSource sfxSource;

    [Header("Default Clips")]
    [SerializeField] AudioClip defaultBgm;
    [SerializeField] AudioClip defaultClick;

    const string KeyBgmVol = "BgmVolume";
    const string KeyBgmMute = "BgmMute";
    const string KeySfxVol = "SfxVolume";
    const string KeySfxMute = "SfxMute";

    public float BgmVolume { get; private set; }
    public float SfxVolume { get; private set; }
    public bool BgmMuted { get; private set; }
    public bool SfxMuted { get; private set; }

    void Awake()
    {
        // Prevent duplicates when returning to the main menu scene
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        BgmVolume = PlayerPrefs.GetFloat(KeyBgmVol, 0.6f);
        SfxVolume = PlayerPrefs.GetFloat(KeySfxVol, 0.8f);
        BgmMuted = PlayerPrefs.GetInt(KeyBgmMute, 0) == 1;
        SfxMuted = PlayerPrefs.GetInt(KeySfxMute, 0) == 1;
        Apply();
    }

    void Start()
    {
        if (defaultBgm != null) PlayBgm(defaultBgm);
    }

    // Push the current volume/mute values to the audio sources
    void Apply()
    {
        bgmSource.volume = BgmVolume;
        bgmSource.mute = BgmMuted;
        sfxSource.volume = SfxVolume;
        sfxSource.mute = SfxMuted;
    }

    public void PlayBgm(AudioClip clip)
    {
        // Skip if this clip is already playing
        if (clip == null || (bgmSource.clip == clip && bgmSource.isPlaying)) return;
        bgmSource.clip = clip;
        bgmSource.loop = true;
        bgmSource.Play();
    }

    public void PlaySfx(AudioClip clip)
    {
        // Fall back to the default click sound if no clip is given
        if (clip == null) clip = defaultClick;
        if (clip != null) sfxSource.PlayOneShot(clip);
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

    public void SetBgmMuted(bool muted)
    {
        BgmMuted = muted;
        PlayerPrefs.SetInt(KeyBgmMute, muted ? 1 : 0);
        Apply();
    }

    public void SetSfxMuted(bool muted)
    {
        SfxMuted = muted;
        PlayerPrefs.SetInt(KeySfxMute, muted ? 1 : 0);
        Apply();
    }
}