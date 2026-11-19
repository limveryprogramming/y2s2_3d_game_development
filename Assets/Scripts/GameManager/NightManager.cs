using System;
using UnityEngine;

// Runs the night clock: a real-time night (6 minutes by default) shown as 12 AM -> 6 AM.
// With the default length, 1 real second = 1 in-game minute, and 1 real minute = 1 in-game hour.
//
// For every animatronic in the schedule you choose:
// - Start Attacking At:        before this hour the animatronic is not allowed to attack.
// - Guaranteed Attack At:      when this hour arrives, its next dice roll passes for sure
//                              (it attacks once, even if the dice would have failed).
// - Quiet Seconds Before Guarantee: for this many real seconds before the guaranteed attack,
//                              the animatronic is not allowed to start an attack,
//                              so the guaranteed attack does not come right after a normal one.
//
// When 6 AM is reached the night is complete: every animatronic stops and goes back to its rest point.
// If an animatronic jumpscares the player, the night fails and the clock stops.
//
// Put this on the GameManager object and fill the schedule in the Inspector.
// Other scripts (clock UI, audio, win/lose screens) can listen to the events below.
public class NightManager : MonoBehaviour
{
    public const int HoursPerNight = 6;
    private const int MinutesPerHour = 60;

    [Serializable]
    private class AnimatronicSchedule
    {
        public AnimatronicDice dice;    // the animatronic's dice component

        [Tooltip("The animatronic cannot attack before this hour.")]
        public NightHour startAttackingAt = NightHour.TwelveAM;

        [Tooltip("When this hour arrives, the animatronic attacks once for sure.")]
        public bool useGuaranteedAttack = true;
        public NightHour guaranteedAttackAt = NightHour.ThreeAM;

        [Tooltip("Real seconds before the guaranteed attack in which it may NOT start an attack.")]
        [Min(0f)] public float quietSecondsBeforeGuarantee = 15f;

        [NonSerialized] public AnimatronicBase body;
        [NonSerialized] public bool guaranteeDone;
        [NonSerialized] public bool allowed;
        [NonSerialized] public bool quietLogged;
    }

    [Header("Night Length")]
    [Tooltip("Real seconds from 12 AM to 6 AM. 360 = 6 minutes (1 second = 1 in-game minute).")]
    [Min(6f)]
    [SerializeField] private float nightLengthSeconds = 360f;

    [SerializeField] private bool startOnPlay = true;

    [Header("Animatronics")]
    [SerializeField] private AnimatronicSchedule[] schedule;

    [Header("Debug")]
    [SerializeField] private bool showDebugLog = true;

    [Tooltip("Print the clock every X real seconds.")]
    [Min(1f)]
    [SerializeField] private float logEverySeconds = 60f;

    // hour = 0 (12 AM) ... 6 (6 AM)
    public event Action<int> HourChanged;
    public event Action NightCompleted;     // survived until 6 AM
    public event Action NightFailed;        // an animatronic jumpscared the player

    public bool IsRunning { get; private set; }
    public float ElapsedSeconds { get; private set; }
    public int CurrentHour { get; private set; }

    public float SecondsPerHour
    {
        get { return nightLengthSeconds / HoursPerNight; }
    }

    // in-game minutes since 12 AM (0 - 360)
    public int CurrentGameMinutes
    {
        get
        {
            float progress = Mathf.Clamp01(ElapsedSeconds / nightLengthSeconds);
            return Mathf.FloorToInt(progress * HoursPerNight * MinutesPerHour);
        }
    }

    // for a clock UI, for example "2:35 AM"
    public string ClockText
    {
        get { return FormatClock(CurrentGameMinutes); }
    }

    private float nextLogTime;

    private void OnValidate()
    {
        if (schedule == null) return;

        // the guarantee cannot happen before the animatronic is allowed to attack
        foreach (AnimatronicSchedule entry in schedule)
        {
            if (entry != null && entry.guaranteedAttackAt < entry.startAttackingAt)
                entry.guaranteedAttackAt = entry.startAttackingAt;
        }
    }

    private void Start()
    {
        if (schedule != null)
        {
            foreach (AnimatronicSchedule entry in schedule)
            {
                if (entry == null || entry.dice == null) continue;

                entry.body = entry.dice.GetComponent<AnimatronicBase>();
                if (entry.body != null) entry.body.Jumpscared += HandleJumpscare;
            }
        }

        if (startOnPlay) StartNight();
    }

    private void OnDestroy()
    {
        if (schedule == null) return;

        foreach (AnimatronicSchedule entry in schedule)
        {
            if (entry != null && entry.body != null) entry.body.Jumpscared -= HandleJumpscare;
        }
    }

    private void Update()
    {
        if (!IsRunning) return;

        ElapsedSeconds += Time.deltaTime;

        if (ElapsedSeconds >= nightLengthSeconds)
        {
            CompleteNight();
            return;
        }

        int hour = Mathf.FloorToInt(ElapsedSeconds / SecondsPerHour);
        if (hour != CurrentHour)
        {
            CurrentHour = hour;
            HourChanged?.Invoke(hour);
        }

        UpdateSchedule();

        if (ElapsedSeconds >= nextLogTime)
        {
            nextLogTime += logEverySeconds;
            LogClock();
        }
    }

    // Start (or restart) the night from 12 AM
    public void StartNight()
    {
        ElapsedSeconds = 0f;
        CurrentHour = 0;
        IsRunning = true;
        nextLogTime = logEverySeconds;

        if (schedule != null)
        {
            foreach (AnimatronicSchedule entry in schedule)
            {
                if (entry == null) continue;
                entry.guaranteeDone = false;
                entry.quietLogged = false;
                entry.allowed = true;   // UpdateSchedule below turns it off if it is too early
                if (entry.dice != null) entry.dice.SetAttackAllowed(true);
            }
        }

        Log("Night started at 12:00 AM (night length " + nightLengthSeconds.ToString("F0") + "s, 1 hour = "
            + SecondsPerHour.ToString("F0") + "s)");

        UpdateSchedule();
        HourChanged?.Invoke(0);
    }

    // ---------- schedule (checked every frame) ----------

    private void UpdateSchedule()
    {
        if (schedule == null) return;

        foreach (AnimatronicSchedule entry in schedule)
        {
            if (entry == null || entry.dice == null) continue;

            float startTime = (int)entry.startAttackingAt * SecondsPerHour;
            float guaranteeTime = Mathf.Max((int)entry.startAttackingAt, (int)entry.guaranteedAttackAt) * SecondsPerHour;
            bool guaranteePending = entry.useGuaranteedAttack && !entry.guaranteeDone;

            // guaranteed attack time reached
            if (guaranteePending && ElapsedSeconds >= guaranteeTime)
            {
                entry.guaranteeDone = true;
                guaranteePending = false;
                SetAllowed(entry, true);
                entry.dice.ForceNextAttack();
                Log(entry.dice.name + " GUARANTEED ATTACK at " + ClockText + ": its next dice roll will pass");
                continue;
            }

            bool inQuietWindow = guaranteePending && ElapsedSeconds >= guaranteeTime - entry.quietSecondsBeforeGuarantee;
            bool allowed = ElapsedSeconds >= startTime && !inQuietWindow;

            if (inQuietWindow && !entry.quietLogged)
            {
                entry.quietLogged = true;
                Log(entry.dice.name + " quiet for " + entry.quietSecondsBeforeGuarantee.ToString("F0")
                    + "s before its guaranteed attack at " + FormatClock((int)entry.guaranteedAttackAt * MinutesPerHour));
            }

            SetAllowed(entry, allowed);
        }
    }

    private void SetAllowed(AnimatronicSchedule entry, bool allowed)
    {
        if (entry.allowed == allowed) return;

        entry.allowed = allowed;
        entry.dice.SetAttackAllowed(allowed);
        if (allowed) Log(entry.dice.name + " can attack from now on (" + ClockText + ")");
    }

    // ---------- end of the night ----------

    private void CompleteNight()
    {
        ElapsedSeconds = nightLengthSeconds;
        CurrentHour = HoursPerNight;
        IsRunning = false;

        StopAllAnimatronics(true);
        Log("6:00 AM! Night complete, all animatronics stopped.");

        HourChanged?.Invoke(HoursPerNight);
        NightCompleted?.Invoke();
    }

    private void HandleJumpscare()
    {
        if (!IsRunning) return;

        IsRunning = false;
        StopAllAnimatronics(false);   // the one that jumpscared stays where it is
        Log("Night FAILED at " + ClockText + " (jumpscare)");

        NightFailed?.Invoke();
    }

    // no more attacks; sendHome = also put every animatronic back at its rest point
    private void StopAllAnimatronics(bool sendHome)
    {
        if (schedule == null) return;

        foreach (AnimatronicSchedule entry in schedule)
        {
            if (entry == null || entry.dice == null) continue;

            entry.allowed = false;
            entry.dice.SetAttackAllowed(false);

            if (sendHome && entry.body != null && entry.body.gameObject.activeInHierarchy)
                entry.body.ResetAnimatronic();
        }
    }

    // ---------- helpers ----------

    private void LogClock()
    {
        Log(ClockText + "  (real time " + ElapsedSeconds.ToString("F0") + "s / " + nightLengthSeconds.ToString("F0") + "s)");
    }

    // 0 -> "12:00 AM", 95 -> "1:35 AM", 360 -> "6:00 AM"
    public static string FormatClock(int gameMinutesSinceMidnight)
    {
        int hour = gameMinutesSinceMidnight / MinutesPerHour;
        int minute = gameMinutesSinceMidnight % MinutesPerHour;
        int shownHour = hour == 0 ? 12 : hour;
        return shownHour + ":" + minute.ToString("00") + " AM";
    }

    private void Log(string message)
    {
        if (showDebugLog) Debug.Log("[Night] " + message);
    }
}
