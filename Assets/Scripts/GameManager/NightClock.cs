using System;
using UnityEngine;

// summary
// The night's clock, shared by every scene (static, so it survives scene changes).
//
// - Before the shift starts the clock shows 11:00 PM and does not move
//   (Hallway -> StoreRoom -> FreezerRoom: the player is getting ready for work).
// - The first time the player walks into the Kitchen, NightManager calls Begin(): 12:00 AM.
// - From then on NightManager (in whatever room the player is) adds time with Advance(),
//   until 6:00 AM. Leaving the Kitchen does NOT reset or pause the clock.
// - Once the power is turned off in the StoreRoom (TurnOffPower done) the clock shows 6:20 AM.
// - A new night (New Game / Load / night complete) calls Reset() through GameProgress.
public static class NightClock
{
    public const int HoursPerNight = 6;
    private const int MinutesPerHour = 60;

    // in-game minutes past 6:00 AM shown once the power has been turned off (6:20 AM)
    public const int PowerOffExtraMinutes = 20;

    public static bool IsStarted { get; private set; }
    public static float ElapsedSeconds { get; private set; }
    public static float NightLengthSeconds { get; private set; } = 360f;

    public static event Action ShiftStarted;

    public static bool IsOver => IsStarted && ElapsedSeconds >= NightLengthSeconds;

    // in-game minutes since 12 AM (0 - 360)
    public static int GameMinutes
    {
        get
        {
            if (!IsStarted) return 0;
            float progress = Mathf.Clamp01(ElapsedSeconds / NightLengthSeconds);
            return Mathf.FloorToInt(progress * HoursPerNight * MinutesPerHour);
        }
    }

    // the minutes the clock shows: GameMinutes, plus 20 once the power is off after the shift (6:20 AM)
    public static int ShownMinutes
    {
        get
        {
            if (!IsStarted) return 0;
            bool powerOff = IsOver && NightObjective.HasCompleted(ObjectiveStage.TurnOffPower);
            return GameMinutes + (powerOff ? PowerOffExtraMinutes : 0);
        }
    }

    // "11:00 PM" before the shift, "12:00 AM" ... "6:00 AM" during it, "6:20 AM" after the power is turned off
    public static string ClockText
    {
        get { return IsStarted ? FormatClock(ShownMinutes) : "11:00 PM"; }
    }

    // Start the shift at 12:00 AM. Does nothing if it already started this night.
    public static void Begin(float nightLengthSeconds)
    {
        if (IsStarted) return;
        IsStarted = true;
        ElapsedSeconds = 0f;
        NightLengthSeconds = Mathf.Max(6f, nightLengthSeconds);
        Debug.Log("[Clock] shift started, 12:00 AM");
        ShiftStarted?.Invoke();
    }

    public static void Advance(float seconds)
    {
        if (!IsStarted) return;
        ElapsedSeconds = Mathf.Min(ElapsedSeconds + seconds, NightLengthSeconds);
    }

    // Jump straight to 6:00 AM (the shift ends early, e.g. KeyKey's order is done).
    // NightManager sees IsOver on its next Update and completes the night.
    public static void FinishNow()
    {
        if (!IsStarted)
        {
            IsStarted = true;
            ShiftStarted?.Invoke();
        }
        ElapsedSeconds = NightLengthSeconds;
        Debug.Log("[Clock] shift finished early, 6:00 AM");
    }

    // back to 11 PM, shift not started (new night)
    public static void Reset()
    {
        IsStarted = false;
        ElapsedSeconds = 0f;
    }

    // 0 -> "12:00 AM", 95 -> "1:35 AM", 360 -> "6:00 AM"
    public static string FormatClock(int gameMinutesSinceMidnight)
    {
        int hour = gameMinutesSinceMidnight / MinutesPerHour;
        int minute = gameMinutesSinceMidnight % MinutesPerHour;
        int shownHour = hour == 0 ? 12 : hour;
        return shownHour + ":" + minute.ToString("00") + " AM";
    }

    // Pressing Play in the editor (with Domain Reload off) must not keep the last play's clock
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        Reset();
        ShiftStarted = null;
    }
}
