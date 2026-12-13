using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// The Boss / player lines of each night (GameAudioLibrary > Night Lines).
// Game scripts call NightDialogue.Trigger(...) at the moments that can have a line:
// - ShiftStart:   HallwayShiftScreen, when the "NIGHT X" card fades out
// - SheepySeen:   SheepyAnimatronic, when the player looks at it while it runs at them
// - BearlyAtDoor: BearlyAnimatronic, when he starts pushing a door
// Every line plays ONCE per night: dying and retrying the night does not repeat it.
// The line is spoken 2D (Boss on the phone / the player's own thoughts) with a subtitle when it has one.
public static class NightDialogue
{
    private static readonly HashSet<int> played = new HashSet<int>();   // indexes into Night Lines, this night
    private static int playedNight = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        played.Clear();
        playedNight = -1;
    }

    public static void Trigger(GameAudioLibrary.NightTrigger trigger)
    {
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib == null || lib.nightLines == null) return;

        int night = GameProgress.CurrentNight;
        if (night != playedNight)
        {
            played.Clear();
            playedNight = night;
        }

        string scene = SceneManager.GetActiveScene().name;
        for (int i = 0; i < lib.nightLines.Length; i++)
        {
            GameAudioLibrary.NightLine line = lib.nightLines[i];
            if (line == null || line.night != night || line.trigger != trigger) continue;
            if (!string.IsNullOrEmpty(line.scene) && line.scene != scene) continue;
            if (!played.Add(i)) continue;

            Say(line, lib.dialogueVolume);
        }
    }

    private static void Say(GameAudioLibrary.NightLine line, float volume)
    {
        Debug.Log("[NightDialogue] night " + line.night + " " + line.trigger
            + (line.clip != null ? " (" + line.clip.name + ")" : " (no clip)"));

        if (string.IsNullOrEmpty(line.subtitle))
        {
            GameSfx.PlayVoice(line.clip, volume);
            return;
        }

        float seconds = Subtitles.ReadingSeconds(line.subtitle);
        if (line.clip != null) seconds = Mathf.Max(seconds, line.clip.length + 0.5f);
        AudioClip clip = line.clip;
        Subtitles.Say(line.speaker, line.subtitle, line.speakerColor, seconds, false, () => GameSfx.PlayVoice(clip, volume));
    }
}
