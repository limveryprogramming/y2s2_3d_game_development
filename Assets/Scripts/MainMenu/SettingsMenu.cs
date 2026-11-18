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
        if (bgmMuteToggle != null) bgmMuteToggle.SetIsOnWithoutNotify(am.BgmMuted);
        if (sfxMuteToggle != null) sfxMuteToggle.SetIsOnWithoutNotify(am.SfxMuted);
        ...
        if (bgmMuteToggle != null) bgmMuteToggle.onValueChanged.AddListener(am.SetBgmMuted);
        if (sfxMuteToggle != null) sfxMuteToggle.onValueChanged.AddListener(am.SetSfxMuted);
    }

    void OnDisable()
    {
        if (bgmMuteToggle != null) bgmMuteToggle.SetIsOnWithoutNotify(am.BgmMuted);
        if (sfxMuteToggle != null) sfxMuteToggle.SetIsOnWithoutNotify(am.SfxMuted);
        ...
        if (bgmMuteToggle != null) bgmMuteToggle.onValueChanged.AddListener(am.SetBgmMuted);
        if (sfxMuteToggle != null) sfxMuteToggle.onValueChanged.AddListener(am.SetSfxMuted);
    }

    void OnSfxVolumeChanged(float v)
    {
        AudioManager.Instance.SetSfxVolume(v);
    }

    // Optional: hook the SFX slider's PointerUp event to this to preview the sound on release.
    public void PreviewSfx()
    {
        AudioManager.Instance.PlaySfx(null);
    }
}