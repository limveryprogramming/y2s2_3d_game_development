using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// The Boss / player lines of each night (GameAudioLibrary > Night Lines).
// Game scripts call NightDialogue.Trigger(...) at the moments that can have a line:
// - ShiftStart:   HallwayShiftScreen: played on the black SHIFT COMPLETE card of the night BEFORE
//                 (a Night 2 line plays when Night 1 clocks out), before the save menu
// - SheepySeen:   SheepyAnimatronic, when the player looks at it while it runs at them
// - BearlyAtDoor: BearlyAnimatronic, when he starts pushing a door
// The Night 1 call is not a Night Line: it starts with the car intro in the Tutorial lot (GameAudioLibrary > Car Intro Line).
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

    // plays every line for this trigger (this night, this scene) that has not played yet tonight
    public static void Trigger(GameAudioLibrary.NightTrigger trigger)
    {
        GameAudioLibrary.NightLine line;
        while ((line = Take(trigger)) != null) Say(line);
    }

    // the next unplayed line for this trigger, marked as played; null when there is none.
    // Use with Say() when the caller has to wait for the line (HallwayShiftScreen keeps the screen black meanwhile).
    public static GameAudioLibrary.NightLine Take(GameAudioLibrary.NightTrigger trigger)
    {
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib == null || lib.nightLines == null) return null;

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
            return line;
        }
        return null;
    }

    // every line for this trigger and night, in list order, WITHOUT marking them as played.
    // Used by HallwayShiftScreen: the next night's ShiftStart call plays on the clock-out card before the save.
    public static List<GameAudioLibrary.NightLine> LinesFor(GameAudioLibrary.NightTrigger trigger, int night)
    {
        List<GameAudioLibrary.NightLine> result = new List<GameAudioLibrary.NightLine>();
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib == null || lib.nightLines == null) return result;
        foreach (GameAudioLibrary.NightLine line in lib.nightLines)
        {
            if (line != null && line.night == night && line.trigger == trigger) result.Add(line);
        }
        return result;
    }

    // how long the line lasts (clip length, or the subtitle's reading time when there is no clip)
    public static float Seconds(GameAudioLibrary.NightLine line)
    {
        if (line == null) return 0f;
        if (line.clip != null) return line.clip.length;
        return string.IsNullOrEmpty(line.subtitle) ? 0f : Subtitles.ReadingSeconds(line.subtitle);
    }

    // Tutorial: the Boss's first call, started with the car intro (GameAudioLibrary > Car Intro Line)
    public static float SayCarIntro()
    {
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib == null || lib.carIntroLine == null || lib.carIntroLine.clip == null) return 0f;
        Say(lib.carIntroLine);
        return Seconds(lib.carIntroLine);
    }

    public static void Say(GameAudioLibrary.NightLine line)
    {
        if (line == null) return;
        GameAudioLibrary lib = GameSfx.Lib;
        float volume = lib != null ? lib.dialogueVolume : 1f;

        Debug.Log("[NightDialogue] night " + line.night + " " + line.trigger
            + (line.clip != null ? " (" + line.clip.name + ")" : " (no clip)"));

        if (line.cues != null && line.cues.Length > 0)
        {
            SayCues(line, volume);
            return;
        }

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

    // Timed subtitle parts: each part stays until the next one starts, the voice starts with the first part.
    // The first part's time is a lead-in (silence at the start of the clip), so it is folded into that part.
    private static void SayCues(GameAudioLibrary.NightLine line, float volume)
    {
        GameAudioLibrary.SubtitleCue[] cues = line.cues;
        float end = line.clip != null ? line.clip.length + 0.5f : 0f;
        AudioClip clip = line.clip;
        bool voiceQueued = false;

        for (int i = 0; i < cues.Length; i++)
        {
            GameAudioLibrary.SubtitleCue cue = cues[i];
            if (cue == null || string.IsNullOrEmpty(cue.text)) continue;

            float start = voiceQueued ? cue.time : 0f;
            float next = i + 1 < cues.Length ? cues[i + 1].time : end;
            float seconds = next > start ? next - start : Subtitles.ReadingSeconds(cue.text);

            System.Action onStart = null;
            if (!voiceQueued) { onStart = () => GameSfx.PlayVoice(clip, volume); voiceQueued = true; }
            Subtitles.Say(line.speaker, cue.text, line.speakerColor, seconds, false, onStart);
        }
    }
}
