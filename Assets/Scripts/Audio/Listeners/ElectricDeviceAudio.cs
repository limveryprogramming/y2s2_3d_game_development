using UnityEngine;

// summary
// Sounds for the power switch (ElectricDevice) in the Store Room:
// - starts pulling the lever: Lever Pull + the Electric Hum loop (stops when the player lets go),
// - fully charged: Power On, Turn Off mode reached 0%: Power Off.
// Added by GameSfx when the scene loads. Clips: GameAudioLibrary > Power Switch.
[RequireComponent(typeof(ElectricDevice))]
public class ElectricDeviceAudio : MonoBehaviour
{
    private ElectricDevice device;
    private AudioSource hum;

    private void Awake()
    {
        device = GetComponent<ElectricDevice>();
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib != null && lib.electricHum != null) hum = GameSfx.MakeLoop(gameObject, lib.electricHum, lib.electricVolume * 0.6f, true);
    }

    private void OnEnable()
    {
        device.ChargingStateChanged += HandleCharging;
        device.FullyCharged += HandleFullyCharged;
        device.FullyOff += HandleFullyOff;
    }

    private void OnDisable()
    {
        device.ChargingStateChanged -= HandleCharging;
        device.FullyCharged -= HandleFullyCharged;
        device.FullyOff -= HandleFullyOff;
        if (hum != null) hum.Stop();
    }

    private void HandleCharging(bool charging)
    {
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib == null) return;

        if (charging)
        {
            GameSfx.PlayAt(lib.leverPull, transform.position, lib.electricVolume);
            if (hum != null && !hum.isPlaying) hum.Play();
        }
        else if (hum != null)
        {
            hum.Stop();
        }
    }

    private void HandleFullyCharged()
    {
        if (hum != null) hum.Stop();
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib != null) GameSfx.PlayAt(lib.powerOn, transform.position, lib.electricVolume, 2f, 30f);
    }

    private void HandleFullyOff()
    {
        if (hum != null) hum.Stop();
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib != null) GameSfx.PlayAt(lib.powerOff, transform.position, lib.electricVolume, 2f, 30f);
    }
}
