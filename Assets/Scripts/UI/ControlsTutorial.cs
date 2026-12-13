using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// summary
// New-player controls checklist, on the PlayerUI prefab (PlayerUI > ControlsTutorial panel),
// so it is in the main menu parking lot and in every game scene.
//
//   CONTROLS
//   [WASD]             Move                 <- Player/Move
//   [Mouse]            Look around          <- Player/Look
//   [Left Click]       Interact             <- Player/Interact
//   [Hold Left Click]  Doors & actions      <- Player/Interact held
//
// Input comes from PlayerInputActions (the same actions PlayerController, doors and devices use).
// Each line turns green and is crossed out when the player does it. When every line is done the
// panel fades out and is never shown again (saved in PlayerPrefs).
// Only shown in the Show In Scenes list (default: the Tutorial lot); the game scenes never show it.
// Waits while the PlayerUI canvas is hidden (menu intro, tablet open) and while the Hallway "NIGHT 1" card is up.
// The panel and its texts are in the prefab: edit them there. Built by Tools > Main Menu > Use Player UI.
public class ControlsTutorial : MonoBehaviour
{
    private const string DoneKey = "ControlsTutorialDone";

    [Tooltip("Assets/Scripts/Player/PlayerInputActions")]
    [SerializeField] private InputActionAsset inputActions;

    [Header("UI (in the PlayerUI prefab)")]
    [SerializeField] private CanvasGroup panel;
    [Tooltip("In this order: Move, Look, Interact, Hold Interact.")]
    [SerializeField] private TMP_Text[] lines = new TMP_Text[4];
    [SerializeField] private Color doneColor = new Color(0.45f, 0.9f, 0.45f);

    [Tooltip("The panel only shows in these scenes. Every other scene (Hallway, Kitchen...) never shows it.")]
    [SerializeField] private string[] showInScenes = { "Tutorial" };

    [Header("Timing")]
    [SerializeField, Min(0f)] private float delayBeforeShow = 0.5f;
    [SerializeField, Min(0.05f)] private float fadeSeconds = 0.6f;

    [Header("Detection")]
    [SerializeField, Min(0f)] private float moveSeconds = 0.4f;     // moved this long in total
    [SerializeField, Min(0f)] private float lookAmount = 250f;      // mouse moved this far in total (pixels)
    [SerializeField, Min(0f)] private float holdSeconds = 0.6f;     // left button held this long in one press

    [Header("Testing")]
    [Tooltip("Show it every time, even after it was finished once.")]
    [SerializeField] private bool alwaysShow = false;

    private Canvas canvas;
    private InputAction move, look, interact;
    private bool[] done;
    private float moved, looked, held;

    public static bool IsFinished => PlayerPrefs.GetInt(DoneKey, 0) == 1;

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
        if (panel == null) return;      // panel not built yet (Tools > Main Menu > Use Player UI)
        panel.gameObject.SetActive(false);

        if (inputActions == null)
        {
            Debug.LogError(name + ": ControlsTutorial has no Input Actions. Assign Assets/Scripts/Player/PlayerInputActions.", this);
            return;
        }
        move = inputActions.FindAction("Player/Move", true);
        look = inputActions.FindAction("Player/Look", true);
        interact = inputActions.FindAction("Player/Interact", true);
    }

    private void Start()
    {
        if (panel == null || move == null || (IsFinished && !alwaysShow)) return;
        if (System.Array.IndexOf(showInScenes, SceneManager.GetActiveScene().name) < 0) return;
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        // let HallwayShiftScreen / the menu intro start first
        yield return null;
        yield return WaitUntilVisible();
        yield return new WaitForSeconds(delayBeforeShow);

        done = new bool[lines.Length];
        panel.alpha = 0f;
        panel.gameObject.SetActive(true);
        yield return Fade(0f, 1f);

        while (!AllDone())
        {
            if (!CanPlay()) { yield return WaitUntilVisible(); continue; }
            Track();
            yield return null;
        }

        PlayerPrefs.SetInt(DoneKey, 1);
        PlayerPrefs.Save();

        yield return new WaitForSeconds(1f);
        yield return Fade(1f, 0f);
        panel.gameObject.SetActive(false);
    }

    // the HUD is on screen and the player can move (no intro, panel, or night card in the way)
    private bool CanPlay()
    {
        if (canvas != null && !canvas.enabled) return false;
        HallwayShiftScreen card = FindAnyObjectByType<HallwayShiftScreen>();
        return card == null || !card.IsShowing;
    }

    private IEnumerator WaitUntilVisible()
    {
        while (!CanPlay()) yield return null;
    }

    // ---------- input ----------

    private void Track()
    {
        if (move.enabled && move.ReadValue<Vector2>().sqrMagnitude > 0.01f) moved += Time.deltaTime;
        if (look.enabled) looked += look.ReadValue<Vector2>().magnitude;
        held = interact.IsPressed() ? held + Time.deltaTime : 0f;

        if (moved >= moveSeconds) MarkDone(0);
        if (looked >= lookAmount) MarkDone(1);
        if (interact.WasPressedThisFrame()) MarkDone(2);
        if (held >= holdSeconds) MarkDone(3);
    }

    private void MarkDone(int i)
    {
        if (i >= lines.Length || done[i]) return;
        done[i] = true;
        if (lines[i] == null) return;
        lines[i].text = "<s>" + lines[i].text + "</s>";
        lines[i].color = doneColor;
    }

    private bool AllDone()
    {
        for (int i = 0; i < done.Length; i++)
            if (!done[i] && lines[i] != null) return false;
        return true;
    }

    private IEnumerator Fade(float from, float to)
    {
        for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
        {
            panel.alpha = Mathf.Lerp(from, to, t / fadeSeconds);
            yield return null;
        }
        panel.alpha = to;
    }

    [ContextMenu("Reset (show it again)")]
    private void ResetDone()
    {
        PlayerPrefs.DeleteKey(DoneKey);
        Debug.Log("Controls tutorial will show again.");
    }
}
