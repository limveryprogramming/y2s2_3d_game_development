using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// summary
// Subtitles for characters that talk (e.g. KeyKey). The lines show on the shared HintText of PlayerUI as
//   KeyKey: Put the Flour in the Bowl first, then add the Raw Chicken.
//
// Lines play one after another (a queue). A line with interrupt = true throws away what is playing and waiting.
// Doors also use HintText for "Hold to enter": while a door prompt is on screen the subtitle waits behind it,
// and comes back when the player looks away from the door.
//
// Nothing to set up: the first Subtitles.Say() in a scene creates the object and finds "HintText".
public class Subtitles : MonoBehaviour
{
    private class Line
    {
        public string text;          // already formatted ("<color>KeyKey:</color> ...")
        public float seconds;
        public Action onStart;       // e.g. play the voice when the line appears
    }

    private static Subtitles instance;

    private readonly Queue<Line> queue = new Queue<Line>();
    private TMP_Text hint;
    private Line current;
    private float timer;
    private string written;          // the text this script last put on HintText
    private float hintOutlineWidth;  // HintText's own outline, put back when a line ends
    private Color32 hintOutlineColor;

    // ---------- public API ----------

    // speaker can be null/empty for a line without a name.
    // seconds <= 0 = worked out from the length of the text.
    public static void Say(string speaker, string text, Color speakerColor, float seconds = 0f,
                           bool interrupt = false, Action onStart = null)
    {
        if (string.IsNullOrEmpty(text)) return;
        Subtitles s = Get();
        if (s == null) return;

        string formatted = string.IsNullOrEmpty(speaker)
            ? text
            : "<color=#" + ColorUtility.ToHtmlStringRGB(speakerColor) + "><b>" + speaker + ":</b></color> " + text;

        if (interrupt) s.ClearAll();
        else if (s.IsQueued(formatted)) return;   // same line already playing / waiting (e.g. a repeated tip)

        s.queue.Enqueue(new Line
        {
            text = formatted,
            seconds = seconds > 0f ? seconds : ReadingSeconds(text),
            onStart = onStart
        });
    }

    // the line on screen right now (formatted, with the speaker), null when none
    public static string CurrentText
    {
        get { return instance != null && instance.current != null ? instance.current.text : null; }
    }

    // lines are waiting behind the current one
    public static bool HasQueued
    {
        get { return instance != null && instance.queue.Count > 0; }
    }

    // the text the lines are shown on (PlayerUI's HintText), null when the scene has none
    public static TMP_Text HintText
    {
        get { return Get().hint; }
    }

    // removes every line (e.g. on a jumpscare)
    public static void Clear()
    {
        if (instance != null) instance.ClearAll();
    }

    // enough time to read the line
    public static float ReadingSeconds(string text)
    {
        return Mathf.Clamp(1.5f + 0.055f * (text != null ? text.Length : 0), 2.5f, 9f);
    }

    // black outline on dialogue text, so it reads on any background
    public const float OutlineWidth = 0.2f;
    public static readonly Color OutlineColor = Color.black;

    public static void SetOutline(TMP_Text text, bool on)
    {
        if (text == null) return;
        text.outlineWidth = on ? OutlineWidth : 0f;
        if (on) text.outlineColor = OutlineColor;
    }

    // ---------- Unity ----------

    private static Subtitles Get()
    {
        if (instance != null) return instance;
        instance = new GameObject("Subtitles").AddComponent<Subtitles>();
        return instance;
    }

    private void Awake()
    {
        foreach (TMP_Text t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name == "HintText") { hint = t; break; }
        }
        if (hint == null) Debug.LogWarning("[Subtitles] no 'HintText' in this scene, subtitles are not shown.", this);
        else { hintOutlineWidth = hint.outlineWidth; hintOutlineColor = hint.outlineColor; }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // LateUpdate: doors show / hide their prompt in Update, the subtitle fills in after them
    private void LateUpdate()
    {
        if (current != null)
        {
            timer -= Time.deltaTime;
            if (timer <= 0f) current = null;
        }

        if (current == null && queue.Count > 0)
        {
            current = queue.Dequeue();
            timer = current.seconds;
            current.onStart?.Invoke();
        }

        if (hint == null) return;

        // a door prompt is on HintText right now: wait behind it (the line keeps its time)
        bool usedByOther = hint.gameObject.activeSelf && hint.text != written;
        if (usedByOther) return;

        if (current != null)
        {
            if (hint.text != current.text) hint.text = current.text;
            if (written == null) SetOutline(hint, true);   // dialogue: black outline
            written = current.text;
            if (!hint.gameObject.activeSelf) hint.gameObject.SetActive(true);
        }
        else if (written != null)
        {
            // our line is over: hide HintText again (doors show it themselves when needed)
            hint.text = "";
            written = null;
            hint.outlineWidth = hintOutlineWidth;   // door prompts keep their own look
            hint.outlineColor = hintOutlineColor;
            hint.gameObject.SetActive(false);
        }
    }

    private void ClearAll()
    {
        queue.Clear();
        current = null;
        timer = 0f;
    }

    private bool IsQueued(string formatted)
    {
        if (current != null && current.text == formatted) return true;
        foreach (Line l in queue)
        {
            if (l.text == formatted) return true;
        }
        return false;
    }
}
