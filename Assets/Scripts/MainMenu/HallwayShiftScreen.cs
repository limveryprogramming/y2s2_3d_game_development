using System;
using System.Collections;
using TMPro;
using UnityEngine;

// summary
// The black full-screen card in the Hallway (GameCanvas: black Image + NightText).
// The Hallway is where every night starts AND ends:
//
// - Start of the night (coming from the main menu):
//     "NIGHT 1" + "11:00 PM" on black, hold, then fade out and the player can walk.
//     The clock stays at 11 PM until the player reaches the Kitchen (see NightClock).
// - Exit step (the player comes back to the Hallway after turning the power off):
//     the player holds the clock-out door (ClockOutDoor calls ClockOut()). Without a ClockOutDoor in the
//     scene it happens as soon as the player walks in.
//     Fade to black, "CLOCK OUT" + the time, the Exit step is completed
//     (NightObjective -> Done -> GameProgress.CompleteNight) and the main menu loads
//     (it opens the save menu by itself).
// - Any other time (walking back from the StoreRoom...): the card stays hidden.
//
// Put it on the GameCanvas in the Hallway. Night Text / Canvas Group are found automatically if left empty.
public class HallwayShiftScreen : MonoBehaviour
{
    [Header("References (empty = found automatically)")]
    [SerializeField] private CanvasGroup group;
    [SerializeField] private TMP_Text nightText;

    [Header("Text")]
    [SerializeField] private string startFormat = "NIGHT {0}\n<size=55%>{1}</size>";      // {0} night, {1} clock
    [SerializeField] private string clockOutFormat = "CLOCK OUT\n<size=55%>{1}</size>";   // {0} night, {1} clock

    [Header("Timing (real seconds)")]
    [SerializeField] private float holdSeconds = 2f;
    [SerializeField] private float fadeSeconds = 1f;

    [Header("End of the night")]
    [SerializeField] private string mainMenuScene = "MainMenu";

    [Tooltip("Turn the player's movement off while the card is on screen.")]
    [SerializeField] private bool freezePlayer = true;

    public event Action ShiftStarted;   // the intro card finished, the player can move
    public event Action ClockedOut;     // the night is over, the main menu is loading

    public bool IsShowing { get; private set; }

    private PlayerController player;

    private void Awake()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        if (nightText == null)
        {
            foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.name == "NightText") { nightText = t; break; }
            }
        }
        if (nightText == null) Debug.LogWarning(name + ": no NightText found, the card shows no text.", this);

        player = FindAnyObjectByType<PlayerController>();
    }

    private void Start()
    {
        if (NightObjective.Stage == ObjectiveStage.Exit && !HasClockOutDoor())
        {
            // no ClockOutDoor in the Hallway: clock out as soon as the player walks in (old behaviour)
            StartCoroutine(ClockOutRoutine());
        }
        else if (IsStartOfNight())
        {
            StartCoroutine(IntroRoutine());
        }
        else
        {
            SetVisible(0f);
        }
    }

    // coming straight from a menu (MainMenu, or the clock-in door in the Tutorial lot), or pressing Play in the Hallway
    private static bool IsStartOfNight()
    {
        if (NightObjective.Stage != ObjectiveStage.GoToStoreRoom) return false;
        string from = SceneTravel.FromScene;
        return string.IsNullOrEmpty(from) || from == "MainMenu" || from == "Tutorial";
    }

    // ---------- start of the night ----------

    private IEnumerator IntroRoutine()
    {
        IsShowing = true;
        SetText(startFormat);
        SetVisible(1f);
        SetPlayerFrozen(true);

        yield return new WaitForSecondsRealtime(holdSeconds);
        yield return Fade(1f, 0f);

        SetVisible(0f);
        SetPlayerFrozen(false);
        IsShowing = false;
        ShiftStarted?.Invoke();
    }

    // ---------- end of the night ----------

    // Task 5: called by ClockOutDoor when the player holds the clock-out door at the Exit step.
    // false = not the Exit step, or the card is already on screen.
    public bool ClockOut()
    {
        if (IsShowing || NightObjective.Stage != ObjectiveStage.Exit) return false;
        StartCoroutine(ClockOutRoutine());
        return true;
    }

    private static bool HasClockOutDoor()
    {
        return FindAnyObjectByType<ClockOutDoor>() != null;
    }

    private IEnumerator ClockOutRoutine()
    {
        IsShowing = true;
        SetText(clockOutFormat);
        SetPlayerFrozen(true);

        yield return Fade(0f, 1f);
        yield return new WaitForSecondsRealtime(holdSeconds);

        Debug.Log("[Hallway] clocked out, night " + GameProgress.CurrentNight + " complete");
        NightObjective.Complete(ObjectiveStage.Exit);   // -> Done -> GameProgress.CompleteNight()
        ClockedOut?.Invoke();

        if (!SceneTravel.Go(mainMenuScene))
        {
            // main menu missing from Scenes In Build: at least let the player move again
            SetPlayerFrozen(false);
            IsShowing = false;
        }
    }

    // ---------- helpers ----------

    private void SetText(string format)
    {
        if (nightText != null) nightText.text = string.Format(format, GameProgress.CurrentNight, NightClock.ClockText);
    }

    private IEnumerator Fade(float from, float to)
    {
        for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
        {
            SetVisible(Mathf.Lerp(from, to, t / fadeSeconds));
            yield return null;
        }
        SetVisible(to);
    }

    private void SetVisible(float alpha)
    {
        group.alpha = alpha;
        group.blocksRaycasts = alpha > 0f;
        group.interactable = false;
    }

    private void SetPlayerFrozen(bool frozen)
    {
        if (freezePlayer && player != null) player.enabled = !frozen;
    }
}
