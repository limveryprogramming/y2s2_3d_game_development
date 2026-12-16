using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Switches every room light in the current scene off and back on (for example Bearly appearing in the dark).
// - If the scene has PowerLights, they do it (so the brightness they control comes back exactly as it was).
// - Otherwise every Point / Spot light that is on is switched off, and only those are switched back on.
// Directional lights (sun / moon) are left alone.
// Loading another scene always ends the blackout.
public static class RoomBlackout
{
    public static bool IsOn { get; private set; }

    private static readonly List<Light> switchedOff = new List<Light>();

    // switch click (+ a scary sting when the lights go off), from GameAudioLibrary > Lights
    private static void PlaySound(bool off)
    {
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib == null) return;
        GameSfx.Play2D(off ? lib.lightsOff : lib.lightsOn, lib.lightsVolume);
        if (off) GameSfx.Play2D(lib.blackoutSting, lib.lightsVolume);
    }

    public static void Set(bool on)
    {
        if (IsOn == on) return;
        IsOn = on;
        PlaySound(on);

        PowerLights[] powerLights = Object.FindObjectsByType<PowerLights>(FindObjectsSortMode.None);
        if (powerLights.Length > 0)
        {
            foreach (PowerLights p in powerLights) p.SetBlackout(on);
            return;
        }

        if (on)
        {
            switchedOff.Clear();
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional || !l.enabled || JumpscareFaceLight.IsFaceLight(l)) continue;
                l.enabled = false;
                switchedOff.Add(l);
            }
        }
        else
        {
            foreach (Light l in switchedOff)
            {
                if (l != null) l.enabled = true;
            }
            switchedOff.Clear();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        IsOn = false;
        switchedOff.Clear();
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        IsOn = false;
        switchedOff.Clear();
    }
}
