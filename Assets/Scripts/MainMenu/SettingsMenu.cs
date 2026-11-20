using UnityEngine;
using UnityEngine.UI;

// summary
// Settings panel: only two volume sliders, BGM and Sound Effects.
// Each Slider: Min = 0, Max = 1. The values are saved by AudioManager (PlayerPrefs).
//
// Sliders left empty in the Inspector are found by name inside this panel:
// "BackGroundMusicSlider" and "SoundEffectSlider" (the names in SettingsMenuCanvas.prefab).
public class SettingsMenu : MonoBehaviour
{
    private const string BgmSliderName = "BackGroundMusicSlider";
    private const string SfxSliderName = "SoundEffectSlider";

    [SerializeField] private Slider bgmSlider;
    [SerializeField] private Slider sfxSlider;

    [Tooltip("Play the click sound when the player lets go of the SFX slider, so they can hear the new volume.")]
    [SerializeField] private bool previewSfxOnChange = true;

    private void Awake()
    {
        if (bgmSlider == null) bgmSlider = FindSlider(BgmSliderName);
        if (sfxSlider == null) sfxSlider = FindSlider(SfxSliderName);

        if (bgmSlider == null) Debug.LogError(name + ": no BGM slider (" + BgmSliderName + ") found.", this);
        if (sfxSlider == null) Debug.LogError(name + ": no SFX slider (" + SfxSliderName + ") found.", this);
    }

    private void OnEnable()
    {
        AudioManager am = AudioManager.Instance;
        if (am == null)
        {
            Debug.LogWarning(name + ": no AudioManager in the game yet, the volume sliders do nothing. "
                + "Put the AudioManager in the MainMenu scene.", this);
            return;
        }

        // show the saved values first (without firing callbacks), then listen
        if (bgmSlider != null)
        {
            bgmSlider.SetValueWithoutNotify(am.BgmVolume);
            bgmSlider.onValueChanged.AddListener(OnBgmChanged);
        }
        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(am.SfxVolume);
            sfxSlider.onValueChanged.AddListener(OnSfxChanged);
        }
    }

    private void OnDisable()
    {
        // unbind so listeners do not stack up every time the panel opens
        if (bgmSlider != null) bgmSlider.onValueChanged.RemoveListener(OnBgmChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
    }

    private void OnBgmChanged(float value)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.SetBgmVolume(value);
    }

    private void OnSfxChanged(float value)
    {
        if (AudioManager.Instance == null) return;
        AudioManager.Instance.SetSfxVolume(value);
        if (previewSfxOnChange) AudioManager.Instance.PlaySfxPreview();
    }

    private Slider FindSlider(string sliderName)
    {
        foreach (Slider s in GetComponentsInChildren<Slider>(true))
        {
            if (s.name == sliderName) return s;
        }
        return null;
    }
}
