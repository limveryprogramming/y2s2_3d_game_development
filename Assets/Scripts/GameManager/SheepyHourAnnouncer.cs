using UnityEngine;

// summary
// There is no clock on the screen: Sheepy tells the player the time instead.
// Every time the night clock reaches a new hour (1 AM, 2 AM ... 6 AM), the recorded voice line for that hour
// plays over the speakers (2D sound) with its subtitle on HintText, in whatever room the player is.
//
// The lines (clip + subtitle per hour) come from Assets/Resources/SheepyHourLines.asset.
// Sheepy has no generated voice: an hour without a clip only shows its subtitle.
//
// Nothing to put in a scene: one announcer is created automatically when the game starts and lives across scenes.
// It only reads NightClock, so it works in rooms without a NightManager too.
// The hour already announced is remembered across scenes, so walking into another room does not repeat it.
// A new night (NightClock.Reset -> shift not started) starts counting again from 12 AM.
public class SheepyHourAnnouncer : MonoBehaviour
{
    private static SheepyHourAnnouncer instance;
    private static int lastAnnouncedHour;       // 0 = 12 AM (the shift start is not announced)

    private AudioSource voice;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateOnStart()
    {
        if (instance != null) return;
        GameObject go = new GameObject("SheepyHourAnnouncer");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SheepyHourAnnouncer>();
    }

    // Pressing Play in the editor (with Domain Reload off) must not keep the last play's hour
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        instance = null;
        lastAnnouncedHour = 0;
    }

    private void Awake()
    {
        // 2D sound: the voice comes over the speakers, so it sounds the same in every room
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;

        if (SheepyHourLines.Default == null)
            Debug.LogWarning("[Sheepy] Resources/SheepyHourLines asset not found, the hours will not be announced.");
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        // before the shift (11 PM) or after a reset: nothing announced yet this night
        if (!NightClock.IsStarted)
        {
            lastAnnouncedHour = 0;
            return;
        }

        int hour = Mathf.Min(NightClock.GameMinutes / 60, NightClock.HoursPerNight);
        if (hour < lastAnnouncedHour) lastAnnouncedHour = hour;   // the clock was restarted (e.g. night retry)
        if (hour <= lastAnnouncedHour) return;

        lastAnnouncedHour = hour;
        Announce(hour);
    }

    private void Announce(int hour)
    {
        SheepyHourLines lines = SheepyHourLines.Default;
        SheepyHourLines.HourLine line = lines != null ? lines.GetLine(hour) : null;
        if (line == null) return;

        AudioClip clip = line.clip;
        float volume = lines.Volume;
        Debug.Log("[Sheepy] " + hour + " AM" + (clip != null ? " (" + clip.name + ")" : " (no clip yet)"));

        if (string.IsNullOrEmpty(line.subtitle))
        {
            Play(clip, volume);   // no subtitle: just the voice
            return;
        }

        // the subtitle stays at least as long as the clip
        float seconds = Subtitles.ReadingSeconds(line.subtitle);
        if (clip != null) seconds = Mathf.Max(seconds, clip.length + 0.5f);
        Subtitles.Say(lines.SpeakerName, line.subtitle, lines.SpeakerColor, seconds, false, () => Play(clip, volume));
    }

    private void Play(AudioClip clip, float volume)
    {
        if (voice == null || clip == null) return;
        voice.Stop();
        voice.outputAudioMixerGroup = AudioManager.EffectiveSfxGroup;
        voice.PlayOneShot(clip, volume * AudioManager.EffectiveSfxVolume);   // Sound Effects slider
    }
}
