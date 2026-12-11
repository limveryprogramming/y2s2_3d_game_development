using TMPro;
using UnityEngine;

// summary
// Shows the night clock on a TextMeshPro text (it is on PlayerUI, so every room has it):
// "11:00 PM" before the shift, then "12:00 AM" ... "6:00 AM" once the player has reached the Kitchen,
// "6:20 AM" after the power is turned off.
// Reads NightClock directly, so it works in rooms without a NightManager too.
//
// Show Clock is OFF by default: there is no clock on screen, Sheepy announces each hour instead
// (SheepyHourAnnouncer). Tick it to bring the on-screen clock back.
[RequireComponent(typeof(TMP_Text))]
public class NightClockText : MonoBehaviour
{
    [Tooltip("Off = no clock on screen (Sheepy tells the time instead).")]
    [SerializeField] private bool showClock = false;

    private TMP_Text label;
    private int shownMinutes = int.MinValue;
    private bool shownStarted;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();
        if (!showClock)
        {
            label.text = "";
            label.enabled = false;
        }
    }

    private void OnEnable()
    {
        Refresh(true);
    }

    private void Update()
    {
        Refresh(false);
    }

    // only rebuild the text when the shown minute changes
    private void Refresh(bool force)
    {
        if (!showClock) return;
        int minutes = NightClock.ShownMinutes;
        bool started = NightClock.IsStarted;
        if (!force && minutes == shownMinutes && started == shownStarted) return;

        shownMinutes = minutes;
        shownStarted = started;
        label.text = NightClock.ClockText;
    }
}
