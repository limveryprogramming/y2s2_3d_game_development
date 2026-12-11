using System;
using UnityEngine;

// summary
// Sheepy's hour announcements: one recorded voice clip (+ subtitle) for each hour of the night.
// SheepyHourAnnouncer plays the line when the night clock reaches that hour.
//
// The asset lives in Assets/Resources/SheepyHourLines.asset and is loaded automatically.
// Drag your recorded clips into the Clip slots (element 0 = 1 AM ... element 5 = 6 AM).
// A slot with no clip: only the subtitle shows (no sound). Empty subtitle too: that hour is skipped.
[CreateAssetMenu(fileName = "SheepyHourLines", menuName = "Game/Animatronic/Sheepy Hour Lines")]
public class SheepyHourLines : ScriptableObject
{
    [Serializable]
    public class HourLine
    {
        [Tooltip("Your recorded voice line for this hour.")]
        public AudioClip clip;
        [Tooltip("Subtitle shown while the clip plays. Empty = no subtitle.")]
        [TextArea] public string subtitle;
    }

    [Tooltip("Name shown before the subtitle (\"Sheepy: ...\"). Empty = no name.")]
    [SerializeField] private string speakerName = "Sheepy";
    [SerializeField] private Color speakerColor = new Color(0.75f, 0.9f, 1f);
    [Range(0f, 1f)]
    [SerializeField] private float volume = 1f;

    [Tooltip("Element 0 = 1 AM, 1 = 2 AM, 2 = 3 AM, 3 = 4 AM, 4 = 5 AM, 5 = 6 AM.")]
    [SerializeField] private HourLine[] hours = new HourLine[NightClock.HoursPerNight];

    public string SpeakerName { get { return speakerName; } }
    public Color SpeakerColor { get { return speakerColor; } }
    public float Volume { get { return volume; } }

    // hour = 1 (1 AM) ... 6 (6 AM). null if that hour has no line.
    public HourLine GetLine(int hour)
    {
        int index = hour - 1;
        if (hours == null || index < 0 || index >= hours.Length) return null;
        return hours[index];
    }

    private static SheepyHourLines cached;

    // Resources/SheepyHourLines (null if the asset is missing)
    public static SheepyHourLines Default
    {
        get
        {
            if (cached == null) cached = Resources.Load<SheepyHourLines>("SheepyHourLines");
            return cached;
        }
    }
}
