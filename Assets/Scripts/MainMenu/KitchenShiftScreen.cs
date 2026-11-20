using System.Collections;
using TMPro;
using UnityEngine;

// summary
// The black full-screen card in the Kitchen (GameCanvas: black Image + NightText), like HallwayShiftScreen.
//
// When the shift starts (the player comes out of the FreezerRoom into the Kitchen with the food,
// NightManager calls NightClock.Begin): "NIGHT 1" + "12:00 AM" on black, hold, then fade out.
// Any other time (walking in from the Hallway before the food, coming back later, retry after a jumpscare):
// the card stays hidden.
//
// Put it on the GameCanvas in the Kitchen. Night Text / Canvas Group are found automatically if left empty.
public class KitchenShiftScreen : MonoBehaviour
{
    [Header("References (empty = found automatically)")]
    [SerializeField] private CanvasGroup group;
    [SerializeField] private TMP_Text nightText;

    [Header("Text")]
    [SerializeField] private string format = "NIGHT {0}\n<size=55%>{1}</size>";   // {0} night, {1} clock

    [Header("Timing (real seconds)")]
    [SerializeField] private float holdSeconds = 2f;
    [SerializeField] private float fadeSeconds = 1f;

    [Tooltip("Turn the player's movement off while the card is on screen.")]
    [SerializeField] private bool freezePlayer = true;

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
            if (nightText == null) nightText = GetComponentInChildren<TMP_Text>(true);
        }
        if (nightText == null) Debug.LogWarning(name + ": no TextMeshPro text found, the card shows no text.", this);

        player = FindAnyObjectByType<PlayerController>();
        SetVisible(0f);
    }

    // subscribed before any Start(), so NightManager.Start -> NightClock.Begin is never missed
    private void OnEnable()
    {
        NightClock.ShiftStarted += HandleShiftStarted;
    }

    private void OnDisable()
    {
        NightClock.ShiftStarted -= HandleShiftStarted;
    }

    private void HandleShiftStarted()
    {
        if (!IsShowing) StartCoroutine(ShowRoutine());
    }

    private IEnumerator ShowRoutine()
    {
        IsShowing = true;
        if (nightText != null)
            nightText.text = string.Format(format, GameProgress.CurrentNight, NightClock.FormatClock(0));   // 12:00 AM
        SetVisible(1f);
        SetPlayerFrozen(true);

        yield return new WaitForSecondsRealtime(holdSeconds);

        for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
        {
            SetVisible(Mathf.Lerp(1f, 0f, t / fadeSeconds));
            yield return null;
        }

        SetVisible(0f);
        SetPlayerFrozen(false);
        IsShowing = false;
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
