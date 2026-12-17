using TMPro;
using UnityEngine;
using UnityEngine.UI;

// summary
// Settings panel: only two volume sliders, BGM and Sound Effects.
// Each Slider: Min = 0, Max = 1. The values are saved by AudioManager (PlayerPrefs).
//
// Sliders left empty in the Inspector are found by name inside this panel:
// "BackGroundMusicSlider" and "SoundEffectSlider" (the names in SettingsMenuCanvas.prefab).
// Optional percent texts next to them ("80%") are found the same way: "BackGroundMusicValue" and "SoundEffectValue"
// (made by Tools > Main Menu > Apply CRT Menu Style).
//
// What each slider controls:
// - Background Music: only the main menu music (AudioManager BGM source) and the rain.
// - Sound Effects: everything else (clicks, kitchen sounds, voices, the clock-out bell, jumpscares, room sounds).
public class SettingsMenu : MonoBehaviour
{
    private const string BgmSliderName = "BackGroundMusicSlider";
    private const string SfxSliderName = "SoundEffectSlider";
    private const string BgmValueName = "BackGroundMusicValue";
    private const string SfxValueName = "SoundEffectValue";

    [SerializeField] private Slider bgmSlider;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private TMP_Text bgmValueText;
    [SerializeField] private TMP_Text sfxValueText;

    [Tooltip("Play the click sound when the player lets go of the SFX slider, so they can hear the new volume.")]
    [SerializeField] private bool previewSfxOnChange = true;

    private void Awake()
    {
        if (bgmSlider == null) bgmSlider = FindSlider(BgmSliderName);
        if (sfxSlider == null) sfxSlider = FindSlider(SfxSliderName);
        if (bgmValueText == null) bgmValueText = FindText(BgmValueName);
        if (sfxValueText == null) sfxValueText = FindText(SfxValueName);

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
        ShowPercent(bgmValueText, am.BgmVolume);
        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(am.SfxVolume);
            sfxSlider.onValueChanged.AddListener(OnSfxChanged);
        }
        ShowPercent(sfxValueText, am.SfxVolume);
    }

    private void OnDisable()
    {
        // unbind so listeners do not stack up every time the panel opens
        if (bgmSlider != null) bgmSlider.onValueChanged.RemoveListener(OnBgmChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
    }

    private void OnBgmChanged(float value)
    {
        ShowPercent(bgmValueText, value);
        if (AudioManager.Instance != null) AudioManager.Instance.SetBgmVolume(value);
    }

    private void OnSfxChanged(float value)
    {
        ShowPercent(sfxValueText, value);
        if (AudioManager.Instance == null) return;
        AudioManager.Instance.SetSfxVolume(value);
        if (previewSfxOnChange) AudioManager.Instance.PlaySfxPreview();
    }

    private static void ShowPercent(TMP_Text text, float value)
    {
        if (text != null) text.text = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f) + "%";
    }

    private TMP_Text FindText(string textName)
    {
        foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true))
        {
            if (t.name == textName) return t;
        }
        return null;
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
