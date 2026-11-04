using UnityEngine;
using UnityEngine.UI;

// summary
// Settings panel: volume sliders and mute toggles for BGM and SFX.
// Set each Slider to Min = 0, Max = 1.
public class SettingsMenu : MonoBehaviour
{
    [SerializeField] Slider bgmSlider;
    [SerializeField] Slider sfxSlider;
    [SerializeField] Toggle bgmMuteToggle;
    [SerializeField] Toggle sfxMuteToggle;

    void OnEnable()
    {
        var am = AudioManager.Instance;
        if (am == null) return;

        // Show the saved values first (without firing callbacks), then bind the events
        bgmSlider.SetValueWithoutNotify(am.BgmVolume);
        sfxSlider.SetValueWithoutNotify(am.SfxVolume);
        bgmMuteToggle.SetIsOnWithoutNotify(am.BgmMuted);
        sfxMuteToggle.SetIsOnWithoutNotify(am.SfxMuted);

        bgmSlider.onValueChanged.AddListener(am.SetBgmVolume);
        sfxSlider.onValueChanged.AddListener(OnSfxVolumeChanged);
        bgmMuteToggle.onValueChanged.AddListener(am.SetBgmMuted);
        sfxMuteToggle.onValueChanged.AddListener(am.SetSfxMuted);
    }

    void OnDisable()
    {
        var am = AudioManager.Instance;
        if (am == null) return;

        // Unbind so listeners don't stack up each time the panel opens
        bgmSlider.onValueChanged.RemoveListener(am.SetBgmVolume);
        sfxSlider.onValueChanged.RemoveListener(OnSfxVolumeChanged);
        bgmMuteToggle.onValueChanged.RemoveListener(am.SetBgmMuted);
        sfxMuteToggle.onValueChanged.RemoveListener(am.SetSfxMuted);
    }

    void OnSfxVolumeChanged(float v)
    {
        AudioManager.Instance.SetSfxVolume(v);
    }

    // Optional: hook the SFX slider's PointerUp event to this to preview the sound on release.</summary>
    public void PreviewSfx()
    {
        AudioManager.Instance.PlaySfx(null);
    }
}