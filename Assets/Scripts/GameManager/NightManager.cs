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
// The time itself lives in NightClock (static), so it carries over between rooms:
// - Before the shift (Hallway, StoreRoom, FreezerRoom) the clock stays at 11:00 PM.
//   Animatronics still work and can still jumpscare; schedules treat it as 12 AM.
// - The first time the player enters Shift Start Scene (the Kitchen) after collecting every ingredient
//   (Get Food done), the clock starts at 12:00 AM. Entering the Kitchen before that keeps it at 11:00 PM.
// - After that every room's NightManager keeps the same clock running until 6:00 AM.
//
// When 6 AM is reached the night is complete: every animatronic stops and goes back to its rest point.
// Overtime: a room can ask to keep its animatronics working after 6 AM (RequestOvertime, called in Awake),
// e.g. the StoreRoom during the Turn Off Power step. The clock stays at 6 AM, the animatronics may attack,
// a jumpscare still fails the night. EndOvertime() stops them again.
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

    [Tooltip("Entering this scene starts the shift (11 PM -> 12 AM). Before that the clock stays at 11:00 PM.")]
    [SerializeField] private string shiftStartScene = "Kitchen";

    [Tooltip("The shift only starts once this mission step is DONE (Get Food = every ingredient collected in the FreezerRoom). "
             + "Entering the Kitchen before that keeps the clock at 11:00 PM.")]
    [SerializeField] private ObjectiveStage shiftStartsAfter = ObjectiveStage.GetFood;

    [Tooltip("Editor only: pressing Play straight in the Shift Start Scene starts the clock anyway (for testing the Kitchen).")]
    [SerializeField] private bool editorStartWhenPlayedHere = false;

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
    public bool IsOvertime { get; private set; }     // after 6 AM, animatronics still working (see RequestOvertime)

    // this room is the one that starts the shift (the Kitchen)
    public bool IsShiftStartScene => gameObject.scene.name == shiftStartScene;

    // true = reaching 6 AM does NOT end the night yet (e.g. KeyKey is walking to the player because its order
    // was not done in time). The clock stays at 6:00 AM and the animatronics keep running until it is set back to false.
    public bool HoldNightEnd { get; set; }
    public int CurrentHour { get; private set; }

    // real seconds since 12 AM (0 before the shift starts)
    public float ElapsedSeconds
    {
        get { return NightClock.ElapsedSeconds; }
    }

    public float SecondsPerHour
    {
        get { return NightLength / HoursPerNight; }
    }

    // in-game minutes since 12 AM (0 - 360)
    public int CurrentGameMinutes
    {
        get { return NightClock.GameMinutes; }
    }

    // for a clock UI: "11:00 PM" before the shift, then "2:35 AM"...
    public string ClockText
    {
        get { return NightClock.ClockText; }
    }

    private float NightLength
    {
        get { return NightClock.IsStarted ? NightClock.NightLengthSeconds : nightLengthSeconds; }
    }

    private float nextLogTime;
    private bool overtimeRequested;
    private bool failed;    // a jumpscare already failed the night in this room (the room reloads)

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

    // every animatronic whose jumpscare fails the night (scheduled or not)
    private readonly System.Collections.Generic.List<AnimatronicBase> listened = new System.Collections.Generic.List<AnimatronicBase>();

    private void Start()
    {
        if (schedule != null)
        {
            foreach (AnimatronicSchedule entry in schedule)
            {
                if (entry == null || entry.dice == null) continue;

                entry.body = entry.dice.GetComponent<AnimatronicBase>();
                Listen(entry.body);
            }
        }

        // An animatronic in this room that is NOT in the schedule (e.g. Sheepy in the Kitchen) can still
        // jumpscare the player: that must fail the night too, or NightFailRestart never reloads the room.
        AnimatronicBase[] all = FindObjectsByType<AnimatronicBase>(FindObjectsInactive.Include);
        foreach (AnimatronicBase body in all)
        {
            if (body.gameObject.scene != gameObject.scene || listened.Contains(body)) continue;
            Listen(body);
            Log(body.name + " is not in the schedule, but its jumpscare still fails the night");
        }

        if (startOnPlay) StartNight();
    }

    private void Listen(AnimatronicBase body)
    {
        if (body == null || listened.Contains(body)) return;
        body.Jumpscared += HandleJumpscare;
        listened.Add(body);
    }

    private void OnDestroy()
    {
        foreach (AnimatronicBase body in listened)
        {
            if (body != null) body.Jumpscared -= HandleJumpscare;
        }
        listened.Clear();
    }

    private void Update()
    {
        if (!IsRunning) return;

        // after 6 AM in overtime: no clock, no schedule, the animatronics are simply allowed to attack
        if (IsOvertime) return;

        // before the shift the clock stays at 11 PM, only the animatronics run
        if (!NightClock.IsStarted)
        {
            UpdateSchedule();
            return;
        }

        NightClock.Advance(Time.deltaTime);

        if (NightClock.IsOver)
        {
            if (HoldNightEnd) return;   // something still has to happen before the night can end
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

    // Start this room's night logic. The clock continues from NightClock (it is NOT reset here);
    // entering the shift start scene starts the clock at 12 AM if it has not started yet.
    public void StartNight()
    {
        if (ShouldStartShiftHere()) NightClock.Begin(nightLengthSeconds);

        IsRunning = true;
        CurrentHour = NightClock.IsStarted ? Mathf.FloorToInt(ElapsedSeconds / SecondsPerHour) : 0;
        nextLogTime = (Mathf.Floor(ElapsedSeconds / logEverySeconds) + 1f) * logEverySeconds;

        if (NightClock.IsOver)
        {
            if (overtimeRequested) StartOvertime();     // this room keeps its animatronics after 6 AM
            else CompleteNight();                       // already 6 AM (came back after the shift ended)
            return;
        }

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

        Log(NightClock.IsStarted
            ? "Room started at " + ClockText + " (night length " + NightLength.ToString("F0") + "s, 1 hour = "
              + SecondsPerHour.ToString("F0") + "s)"
            : "Room started before the shift (" + ClockText + "), the clock starts in " + shiftStartScene);

        UpdateSchedule();
        HourChanged?.Invoke(CurrentHour);
    }

    // ---------- overtime (after 6 AM) ----------

    // Call in Awake (before Start): when this room starts after 6 AM, keep the animatronics working instead of stopping them.
    public void RequestOvertime()
    {
        overtimeRequested = true;
    }

    // Stop the overtime: no more attacks, every animatronic back to its rest point.
    public void EndOvertime()
    {
        overtimeRequested = false;
        if (!IsOvertime) return;

        IsOvertime = false;
        IsRunning = false;
        StopAllAnimatronics(true);
        Log("overtime over, all animatronics stopped");
    }

    private void StartOvertime()
    {
        IsRunning = true;
        IsOvertime = true;
        CurrentHour = HoursPerNight;

        if (schedule != null)
        {
            foreach (AnimatronicSchedule entry in schedule)
            {
                if (entry == null || entry.dice == null) continue;
                entry.allowed = true;
                entry.dice.SetAttackAllowed(true);
            }
        }
        Log("Room started after 6:00 AM in OVERTIME: the animatronics here can still attack");
    }

    // Kitchen entered AFTER every ingredient was collected (Get Food done) -> the shift starts at 12 AM.
    // Walking into the Kitchen before that (e.g. on the way to the FreezerRoom) keeps the clock at 11 PM.
    private bool ShouldStartShiftHere()
    {
        if (gameObject.scene.name != shiftStartScene) return false;
        if (NightObjective.HasCompleted(shiftStartsAfter)) return true;

        // testing: Play pressed straight in the Kitchen
        return editorStartWhenPlayedHere && Application.isEditor && string.IsNullOrEmpty(SceneTravel.FromScene);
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
            // no guaranteed attacks before the shift starts (the clock is frozen at 11 PM)
            bool guaranteePending = entry.useGuaranteedAttack && !entry.guaranteeDone && NightClock.IsStarted;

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
        CurrentHour = HoursPerNight;
        IsRunning = false;

        StopAllAnimatronics(true);
        Log("6:00 AM! Night complete, all animatronics stopped.");

        HourChanged?.Invoke(HoursPerNight);
        NightCompleted?.Invoke();
    }

    private void HandleJumpscare()
    {
        // IsRunning is false after 6 AM (night complete). A jumpscare then still has to restart the room,
        // otherwise the player is stuck on the jumpscare camera with no controls.
        if (failed) return;
        failed = true;

        IsRunning = false;
        IsOvertime = false;
        HoldNightEnd = false;
        StopAllAnimatronics(false);   // the one that jumpscared stays where it is
        FreezeOtherAnimatronics();
        Log("Night FAILED at " + ClockText + " (jumpscare)");

        NightFailed?.Invoke();
    }

    // Every OTHER animatronic in this room (scheduled or not, e.g. Sheepy in the Kitchen) stops at once.
    // SetAttackAllowed(false) only blocks the next dice roll: an attack already running (Bearly's door check
    // -> lights off) or a chase (Sheepy) would otherwise go on and cover the jumpscare with a second one / a blackout.
    private void FreezeOtherAnimatronics()
    {
        foreach (AnimatronicBase body in listened)
        {
            if (body == null || body.HasJumpscared || !body.gameObject.activeInHierarchy) continue;
            body.FreezeForOtherJumpscare();
        }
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
        Log(ClockText + "  (real time " + ElapsedSeconds.ToString("F0") + "s / " + NightLength.ToString("F0") + "s)");
    }

    // 0 -> "12:00 AM", 95 -> "1:35 AM", 360 -> "6:00 AM"
    public static string FormatClock(int gameMinutesSinceMidnight)
    {
        return NightClock.FormatClock(gameMinutesSinceMidnight);
    }

    private void Log(string message)
    {
        if (showDebugLog) Debug.Log("[Night] " + message);
    }
}
