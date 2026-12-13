using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
//     On the final night (Final Night, default 5) the CLOCK OUT card goes plain black, the ending picture
//     (the pay cheque) shows for Ending Seconds, then the main menu loads WITHOUT the save menu.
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
    [Tooltip("Extra black seconds after the Boss's call has finished, before the fade.")]
    [SerializeField] private float callEndPause = 0.5f;

    [Header("End of the night")]
    [SerializeField] private string mainMenuScene = "MainMenu";

    [Tooltip("Turn the player's movement off while the card is on screen.")]
    [SerializeField] private bool freezePlayer = true;

    [Header("Ending (after the final night)")]
    [Tooltip("Clocking out on this night (or later) ends the game: black screen, the ending picture, then the main menu.")]
    [SerializeField] private int finalNight = 5;

    [Tooltip("The picture shown at the end (the pay cheque). Empty = Resources/Ending/EndingCheque.")]
    [SerializeField] private Sprite endingSprite;

    [Tooltip("Seconds of plain black between CLOCK OUT and the ending picture.")]
    [SerializeField] private float endingBlackSeconds = 1f;

    [Tooltip("Seconds the ending picture stays on screen (fade in included) before the main menu loads.")]
    [SerializeField] private float endingSeconds = 8f;

    [Tooltip("Free space around the picture, in canvas units.")]
    [SerializeField] private float endingMargin = 80f;

    private const string EndingResourcePath = "Ending/EndingCheque";

    public event Action ShiftStarted;   // the intro card finished, the player can move
    public event Action ClockedOut;     // the night is over, the main menu is loading

    public bool IsShowing { get; private set; }

    // CheatMode "skipnight": the Hallway loads at the Exit step and clocks out right away,
    // so a skipped night still shows CLOCK OUT (and the ending on the final night).
    public static bool ClockOutOnNextLoad { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        ClockOutOnNextLoad = false;
    }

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
        bool forceClockOut = ClockOutOnNextLoad;
        ClockOutOnNextLoad = false;

        if (NightObjective.Stage == ObjectiveStage.Exit && (forceClockOut || !HasClockOutDoor()))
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

        // tonight's call (Night 2-5): every ShiftStart line plays in list order, one after the other
        // (e.g. Night 2: the player reports Sheepy, then the Boss answers). The screen stays black until
        // the last one has finished. Played once per night, so a retry after a jumpscare goes straight on.
        GameAudioLibrary.NightLine call;
        bool hadCall = false;
        while ((call = NightDialogue.Take(GameAudioLibrary.NightTrigger.ShiftStart)) != null)
        {
            if (hadCall) yield return new WaitForSecondsRealtime(callEndPause);
            NightDialogue.Say(call);
            yield return new WaitForSecondsRealtime(NightDialogue.Seconds(call));
            hadCall = true;
        }
        if (hadCall) yield return new WaitForSecondsRealtime(callEndPause);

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
        if (GameSfx.Lib != null) GameSfx.Play2D(GameSfx.Lib.clockOutBell);

        yield return Fade(0f, 1f);
        yield return new WaitForSecondsRealtime(holdSeconds);

        // check before completing: CompleteNight() moves CurrentNight on to the next night
        bool isFinalNight = GameProgress.CurrentNight >= finalNight;

        Debug.Log("[Hallway] clocked out, night " + GameProgress.CurrentNight + " complete");
        NightObjective.Complete(ObjectiveStage.Exit);   // -> Done -> GameProgress.CompleteNight()
        ClockedOut?.Invoke();

        if (isFinalNight)
        {
            yield return EndingRoutine();
            GameProgress.FinishGame();   // main menu opens normally, no save menu
        }

        if (!SceneTravel.Go(mainMenuScene))
        {
            // main menu missing from Scenes In Build: at least let the player move again
            SetPlayerFrozen(false);
            IsShowing = false;
        }
    }

    // ---------- ending ----------

    // The card is already fully black here: hide the CLOCK OUT text, stay black for a moment,
    // then fade the ending picture in on top of the black card and keep it for endingSeconds.
    private IEnumerator EndingRoutine()
    {
        if (nightText != null) nightText.text = "";

        // victory music (Music slider): keeps playing into the main menu until its menu music takes over
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib != null && lib.endingMusic != null && AudioManager.Instance != null) AudioManager.Instance.PlayBgm(lib.endingMusic);
        else Debug.LogWarning(name + ": no victory music (GameAudioLibrary > Ending Music is empty).", this);

        Sprite sprite = endingSprite != null ? endingSprite : Resources.Load<Sprite>(EndingResourcePath);
        if (sprite == null)
        {
            Debug.LogWarning(name + ": no ending picture (assign Ending Sprite or add Resources/" + EndingResourcePath +
                             " imported as Sprite), going straight to the main menu.", this);
            yield break;
        }

        yield return new WaitForSecondsRealtime(endingBlackSeconds);

        Image picture = CreateEndingImage(sprite);
        float fadeIn = Mathf.Min(fadeSeconds, endingSeconds);
        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
        {
            picture.color = new Color(1f, 1f, 1f, t / fadeIn);
            yield return null;
        }
        picture.color = Color.white;

        yield return new WaitForSecondsRealtime(endingSeconds - fadeIn);
    }

    // full-screen (minus a margin) Image as the last child, so it draws over the black card
    private Image CreateEndingImage(Sprite sprite)
    {
        GameObject go = new GameObject("EndingPicture", typeof(RectTransform), typeof(Image));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.SetAsLastSibling();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(endingMargin, endingMargin);
        rt.offsetMax = new Vector2(-endingMargin, -endingMargin);

        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.color = new Color(1f, 1f, 1f, 0f);
        return image;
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
