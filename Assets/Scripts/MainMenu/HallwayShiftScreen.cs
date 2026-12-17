using System;
using System.Collections;
using System.Collections.Generic;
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
//     Fade to black, "SHIFT COMPLETE" + the night, then the NEXT night's call (the ShiftStart Night Lines of
//     night + 1, e.g. the Sheepy talk before Night 2) plays on the black card with its subtitles,
//     then the Exit step is completed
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
    [SerializeField] private string shiftCompleteFormat = "SHIFT COMPLETE\n<size=55%>NIGHT {0}</size>";   // {0} night, {1} clock

    [Header("Subtitles on the black card")]
    [Tooltip("The call's subtitles are drawn on the card (PlayerUI's HintText is under it). Height from the bottom, in canvas units.")]
    [SerializeField] private float subtitleBottom = 120f;
    [SerializeField] private float subtitleFontSize = 36f;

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
        SetText(shiftCompleteFormat);
        SetPlayerFrozen(true);

        // the next night's call (Night 2-5 lines) is shown along the bottom of the card
        List<GameAudioLibrary.NightLine> calls = NightDialogue.LinesFor(GameAudioLibrary.NightTrigger.ShiftStart, GameProgress.CurrentNight + 1);
        TMP_Text subtitle = calls.Count > 0 ? CreateSubtitleText() : null;

        // "Press any key to skip" covers the bell AND the call: a skip stops the bell right away (see Update)
        DialogueSkip.Begin(subtitle != null ? subtitle : nightText);
        PlayBell();

        yield return Fade(0f, 1f);

        // the call only starts once the bell has finished ringing (and the card was up for Hold Seconds)
        for (float t = 0f; !DialogueSkip.WasSkipped && (IsBellRinging || t < holdSeconds); t += Time.unscaledDeltaTime)
            yield return null;
        StopBell();

        // the next night's call, on this black card BEFORE the save:
        // every ShiftStart line of night + 1 plays in list order, one after the other.
        if (!DialogueSkip.WasSkipped) yield return NextNightCallRoutine(calls, subtitle);
        DialogueSkip.End();
        if (subtitle != null) Destroy(subtitle.gameObject);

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

    // ---------- next night's call ----------

    // skipping (DialogueSkip, begun by ClockOutRoutine) ends every remaining call of this card
    private IEnumerator NextNightCallRoutine(List<GameAudioLibrary.NightLine> calls, TMP_Text subtitle)
    {
        if (calls.Count == 0) yield break;

        for (int i = 0; i < calls.Count && !DialogueSkip.WasSkipped; i++)
        {
            if (i > 0) yield return WaitShowingSubtitle(subtitle, callEndPause);
            if (DialogueSkip.WasSkipped) break;
            NightDialogue.Say(calls[i]);
            yield return WaitShowingSubtitle(subtitle, NightDialogue.Seconds(calls[i]));
        }
        if (subtitle != null) subtitle.text = "";
        yield return WaitShowingSubtitle(subtitle, callEndPause);
    }

    // ---------- clock-out bell ----------

    // The bell only rings here (SHIFT COMPLETE). It has its own source on this card, so a skip can stop it
    // and it never carries on into the main menu (the card goes with the Hallway scene).
    private AudioSource bell;

    private bool IsBellRinging
    {
        get { return bell != null && bell.isPlaying; }
    }

    private void PlayBell()
    {
        AudioClip clip = GameSfx.Lib != null ? GameSfx.Lib.clockOutBell : null;
        if (clip == null) return;
        if (bell == null)
        {
            bell = gameObject.AddComponent<AudioSource>();
            bell.playOnAwake = false;
            bell.loop = false;
            bell.spatialBlend = 0f;
            bell.ignoreListenerPause = true;
        }
        bell.outputAudioMixerGroup = AudioManager.EffectiveSfxGroup;
        bell.clip = clip;
        bell.volume = AudioManager.EffectiveSfxVolume;   // Sound Effects slider
        bell.Play();
    }

    private void StopBell()
    {
        if (bell != null) bell.Stop();
    }

    private void Update()
    {
        // skipped while the card fades in: cut the bell straight away
        if (IsBellRinging && DialogueSkip.WasSkipped) StopBell();
    }

    // waits (real time) while copying the current subtitle line onto the card (stops early on a skip)
    private IEnumerator WaitShowingSubtitle(TMP_Text subtitle, float seconds)
    {
        for (float t = 0f; t < seconds && !DialogueSkip.WasSkipped; t += Time.unscaledDeltaTime)
        {
            if (subtitle != null) subtitle.text = Subtitles.CurrentText ?? "";
            yield return null;
        }
    }

    // a copy of NightText (same font), along the bottom of the card
    private TMP_Text CreateSubtitleText()
    {
        if (nightText == null) return null;
        TMP_Text t = Instantiate(nightText, nightText.transform.parent);
        t.name = "CallSubtitle";
        t.text = "";
        t.fontSize = subtitleFontSize;
        t.enableAutoSizing = false;
        t.alignment = TextAlignmentOptions.Bottom;
        t.richText = true;
        Subtitles.SetOutline(t, true);   // dialogue: black outline
        RectTransform rt = t.rectTransform;
        rt.anchorMin = new Vector2(0.1f, 0f);
        rt.anchorMax = new Vector2(0.9f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(0f, 200f);
        rt.anchoredPosition = new Vector2(0f, subtitleBottom);
        return t;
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
