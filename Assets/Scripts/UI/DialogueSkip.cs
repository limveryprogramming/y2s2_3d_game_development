using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// summary
// "Press any key to skip" for the opening intro (camera move + the Boss's car call) and the next night's call
// on the SHIFT COMPLETE card.
// While it is on, a small line shows right under the dialogue text, and any key / mouse button / gamepad button
// stops the voice and clears the subtitles (Subtitles.Clear + GameSfx.StopVoice).
//
// Use:
//   DialogueSkip.Begin(subtitleText);   // null = PlayerUI's HintText (where Subtitles shows the lines)
//   ... if (DialogueSkip.WasSkipped) stop waiting ...
//   DialogueSkip.End();
//
// Only used where the player is not playing (cinematic / black card): during gameplay every key moves the player.
public class DialogueSkip : MonoBehaviour
{
    public const string Message = "Press any key to skip";

    // input is ignored this long after Begin, so a key pressed just before does not skip at once
    private const float GraceSeconds = 0.4f;
    private const float Gap = 8f;   // space between the dialogue and the skip line

    private static DialogueSkip instance;

    private TMP_Text under;          // the dialogue text the skip line sits under
    private TMP_Text label;          // "Press any key to skip"
    private float grace;
    private bool endWhenSilent;

    // true from the moment the player skipped until the next Begin()
    public static bool WasSkipped { get; private set; }

    public static bool IsOn
    {
        get { return instance != null && instance.label != null; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        instance = null;
        WasSkipped = false;
    }

    // ---------- public API ----------

    // under: the text that shows the dialogue (null = Subtitles' HintText).
    // endWhenSilent: hide the skip line by itself once the voice and the subtitles are over.
    public static void Begin(TMP_Text underText = null, bool endWhenSilent = false)
    {
        WasSkipped = false;
        if (underText == null) underText = Subtitles.HintText;
        if (underText == null)
        {
            Debug.LogWarning("[DialogueSkip] no dialogue text to put the skip line under.");
            return;
        }

        if (instance == null) instance = new GameObject("DialogueSkip").AddComponent<DialogueSkip>();
        instance.Show(underText, endWhenSilent);
    }

    public static void End()
    {
        if (instance != null) instance.Hide();
    }

    // ---------- Unity ----------

    private void OnDestroy()
    {
        Hide();
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (label == null) return;
        if (under == null) { Hide(); return; }   // the dialogue text went with its scene / card

        Place();

        grace -= Time.unscaledDeltaTime;
        if (grace > 0f) return;

        if (AnyPressed())
        {
            Debug.Log("[DialogueSkip] dialogue skipped");
            WasSkipped = true;
            Subtitles.Clear();
            GameSfx.StopVoice();
            Hide();
            return;
        }

        if (endWhenSilent && !GameSfx.IsVoicePlaying && Subtitles.CurrentText == null && !Subtitles.HasQueued)
            Hide();
    }

    // ---------- helpers ----------

    private void Show(TMP_Text underText, bool silentEnd)
    {
        Hide();
        under = underText;
        endWhenSilent = silentEnd;
        grace = GraceSeconds;

        // a sibling of the dialogue text (same canvas), so it stays on screen between lines
        // when Subtitles hides HintText
        GameObject go = new GameObject("SkipHint", typeof(RectTransform));
        go.layer = under.gameObject.layer;
        go.transform.SetParent(under.transform.parent, false);
        go.transform.SetSiblingIndex(under.transform.GetSiblingIndex() + 1);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.font = under.font;
        t.fontSize = Mathf.Max(18f, (under.enableAutoSizing ? under.fontSizeMax : under.fontSize) * 0.55f);
        t.enableAutoSizing = false;
        t.alignment = TextAlignmentOptions.Top;
        t.color = new Color(1f, 1f, 1f, 0.6f);
        t.fontStyle = FontStyles.Italic;
        t.raycastTarget = false;
        t.text = Message;
        Subtitles.SetOutline(t, true);

        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(Mathf.Max(600f, under.rectTransform.rect.width), t.fontSize * 1.5f);
        label = t;
        Place();
    }

    private void Hide()
    {
        if (label != null) Destroy(label.gameObject);
        label = null;
        under = null;
    }

    // right under the dialogue's last line (a long line can wrap past the bottom of its box)
    private void Place()
    {
        // everything below is in the dialogue box's local space
        Rect box = under.rectTransform.rect;
        float bottom = box.yMin;
        if (under.gameObject.activeInHierarchy && !string.IsNullOrEmpty(under.text))
        {
            Bounds b = under.textBounds;
            if (b.size.y > 0f) bottom = Mathf.Min(bottom, b.min.y);
        }
        // the label's pivot is on its top edge: put that point just under the dialogue
        label.rectTransform.position = under.rectTransform.TransformPoint(new Vector3(box.center.x, bottom - Gap, 0f));
    }

    private static bool AnyPressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && k.anyKey.wasPressedThisFrame) return true;

        Mouse m = Mouse.current;
        if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame
                          || m.middleButton.wasPressedThisFrame)) return true;

        Gamepad g = Gamepad.current;
        if (g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame
                          || g.buttonNorth.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame
                          || g.startButton.wasPressedThisFrame)) return true;

        return false;
    }
}
