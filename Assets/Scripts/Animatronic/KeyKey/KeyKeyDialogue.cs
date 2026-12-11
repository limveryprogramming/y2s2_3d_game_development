using System;
using TMPro;
using UnityEngine;

// summary
// KeyKey TALKS to the player instead of showing a recipe list on the screen.
// Every order, tip, complaint and praise is spoken by KeyKey (a voice that comes from KeyKey in the room)
// and shown as a subtitle on the shared HintText:
//   KeyKey: Put the Flour in the Bowl first, then add the Raw Chicken.
//
// It only listens to KeyKeyAnimatronic's events, KeyKey does not know this script exists.
//
// Voice: with no clip assigned below, KeyKey "babbles" (short robot syllables made in code, like an
// animatronic voice box) for as long as the line. Drag real recorded clips into the mood slots to use them instead.
//
// (This used to be KeyKeyOrderUI. If it still sits on an old on-screen text, that text is cleared and hidden.)
public class KeyKeyDialogue : MonoBehaviour
{
    private enum Mood { Talk, Angry, Happy, Furious }

    [Tooltip("Empty = found automatically in this scene.")]
    [SerializeField] private KeyKeyAnimatronic keyKey;

    [Header("Subtitle")]
    [SerializeField] private string speakerName = "KeyKey";
    [SerializeField] private Color speakerColor = new Color(1f, 0.85f, 0.4f);

    [Header("Voice")]
    [Tooltip("Where the voice plays from. Empty = an AudioSource is added on KeyKey (3D sound, so it comes from KeyKey).")]
    [SerializeField] private AudioSource voice;
    [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;
    [Tooltip("Optional recorded clips. Empty = babble voice made in code.")]
    [SerializeField] private AudioClip talkClip;
    [SerializeField] private AudioClip angryClip;
    [SerializeField] private AudioClip happyClip;
    [SerializeField] private AudioClip furiousClip;
    [Tooltip("Base pitch of the babble voice in Hz (KeyKey is a big chef: low).")]
    [SerializeField] private float babblePitch = 150f;

    private const int SampleRate = 22050;
    private AudioClip babble;     // the last generated babble, destroyed when the next one is made

    // ---------- Unity ----------

    private void Awake()
    {
        if (keyKey == null) keyKey = FindAnyObjectByType<KeyKeyAnimatronic>(FindObjectsInactive.Include);
        if (keyKey == null)
        {
            Debug.LogWarning(name + ": no KeyKeyAnimatronic in this scene, KeyKey has nothing to say.", this);
            return;
        }

        // the old order list text (when this is on it): KeyKey talks now, the list is not shown any more
        TMP_Text oldLabel = GetComponent<TMP_Text>();
        if (oldLabel != null)
        {
            oldLabel.text = "";
            oldLabel.enabled = false;
        }

        if (voice == null)
        {
            voice = keyKey.gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;          // 3D: the voice comes from KeyKey
            voice.minDistance = 2f;
            voice.maxDistance = 25f;
            voice.rolloffMode = AudioRolloffMode.Linear;
        }
    }

    private void OnEnable()
    {
        if (keyKey == null) return;
        keyKey.OrderStarted += HandleOrderStarted;
        keyKey.StepCompleted += HandleStepCompleted;
        keyKey.OrderCompleted += HandleOrderCompleted;
        keyKey.Complained += HandleComplained;
        keyKey.TipGiven += HandleTipGiven;
        keyKey.ChaseStarted += HandleChaseStarted;
        keyKey.Jumpscared += HandleJumpscared;
    }

    private void OnDisable()
    {
        if (keyKey == null) return;
        keyKey.OrderStarted -= HandleOrderStarted;
        keyKey.StepCompleted -= HandleStepCompleted;
        keyKey.OrderCompleted -= HandleOrderCompleted;
        keyKey.Complained -= HandleComplained;
        keyKey.TipGiven -= HandleTipGiven;
        keyKey.ChaseStarted -= HandleChaseStarted;
        keyKey.Jumpscared -= HandleJumpscared;
    }

    private void OnDestroy()
    {
        if (babble != null) Destroy(babble);
    }

    // ---------- what KeyKey says ----------

    private void HandleOrderStarted(RecipeData[] steps)
    {
        Say("Order up! I want " + DishName(steps) + ". Do exactly what I tell you!", Mood.Talk, true);
        // the first tip (TipGiven) comes right after and is queued behind this line
    }

    private void HandleTipGiven(string tip)
    {
        Say(tip, Mood.Talk, false);
    }

    private void HandleStepCompleted(int step)
    {
        RecipeData[] steps = keyKey.OrderSteps;
        if (steps != null && step >= steps.Length - 1) return;   // last step: OrderCompleted praises instead
        Say("Good. Next!", Mood.Happy, false);
    }

    private void HandleOrderCompleted()
    {
        Say("Perfect! That is how you make " + DishName(keyKey.OrderSteps) + "!", Mood.Happy, true);
    }

    private void HandleComplained(string reason)
    {
        // interrupts the current line; the repeated tip (TipGiven) is queued right behind it
        Say(reason, Mood.Angry, true);
    }

    private void HandleChaseStarted()
    {
        Say("THAT IS IT! YOU ARE RUINING MY KITCHEN!", Mood.Furious, true);
    }

    private void HandleJumpscared()
    {
        Subtitles.Clear();
        if (voice != null) voice.Stop();
    }

    // ---------- talking ----------

    private void Say(string text, Mood mood, bool interrupt)
    {
        if (string.IsNullOrEmpty(text)) return;

        AudioClip recorded = ClipFor(mood);
        float seconds = Subtitles.ReadingSeconds(text);
        if (recorded != null) seconds = Mathf.Max(seconds, recorded.length + 0.5f);

        Subtitles.Say(speakerName, text, speakerColor, seconds, interrupt, () => Speak(text, mood));
    }

    // called by Subtitles when the line appears on screen
    private void Speak(string text, Mood mood)
    {
        if (voice == null) return;

        voice.Stop();
        AudioClip clip = ClipFor(mood);
        if (clip == null)
        {
            if (babble != null) Destroy(babble);
            babble = MakeBabble(text, mood);
            clip = babble;
        }
        voice.pitch = 1f;
        voice.PlayOneShot(clip, volume);
    }

    private AudioClip ClipFor(Mood mood)
    {
        switch (mood)
        {
            case Mood.Angry: return angryClip;
            case Mood.Happy: return happyClip;
            case Mood.Furious: return furiousClip != null ? furiousClip : angryClip;
            default: return talkClip;
        }
    }

    // A robot voice box: one short buzzy "syllable" per few letters, each at a slightly different pitch.
    private AudioClip MakeBabble(string text, Mood mood)
    {
        float basePitch = babblePitch;
        float syllableSeconds = 0.09f;
        float wobble = 0.25f;              // how much the pitch jumps between syllables
        switch (mood)
        {
            case Mood.Angry: basePitch *= 0.85f; syllableSeconds = 0.075f; wobble = 0.35f; break;
            case Mood.Happy: basePitch *= 1.3f; syllableSeconds = 0.08f; wobble = 0.3f; break;
            case Mood.Furious: basePitch *= 0.7f; syllableSeconds = 0.065f; wobble = 0.45f; break;
        }

        int syllables = Mathf.Clamp(CountLetters(text) / 3, 3, 40);
        float gapSeconds = syllableSeconds * 0.35f;
        int syllableSamples = Mathf.RoundToInt(syllableSeconds * SampleRate);
        int gapSamples = Mathf.RoundToInt(gapSeconds * SampleRate);
        float[] data = new float[syllables * (syllableSamples + gapSamples)];

        System.Random rng = new System.Random(text.GetHashCode());
        int index = 0;
        double phase = 0;
        for (int s = 0; s < syllables; s++)
        {
            float freq = basePitch * (1f + wobble * ((float)rng.NextDouble() * 2f - 1f));
            // sentences go down in pitch at the end
            if (s == syllables - 1) freq *= 0.8f;

            for (int i = 0; i < syllableSamples; i++)
            {
                float t = i / (float)syllableSamples;
                float envelope = Mathf.Min(1f, t * 12f) * Mathf.Min(1f, (1f - t) * 6f);   // quick in, quick out
                phase += freq / SampleRate;
                double p = phase - Math.Floor(phase);
                float square = p < 0.5 ? 1f : -1f;
                float sine = Mathf.Sin((float)(p * 2.0 * Math.PI));
                data[index++] = (square * 0.35f + sine * 0.65f) * envelope * 0.5f;
            }
            index += gapSamples;   // silence between syllables
        }

        AudioClip clip = AudioClip.Create("KeyKeyBabble", data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static int CountLetters(string text)
    {
        int n = 0;
        foreach (char c in text)
        {
            if (char.IsLetter(c)) n++;
        }
        return n;
    }

    private static string DishName(RecipeData[] steps)
    {
        if (steps == null || steps.Length == 0) return "food";
        RecipeData last = steps[steps.Length - 1];
        return last != null && last.outputFood != null && !string.IsNullOrEmpty(last.outputFood.foodName)
            ? last.outputFood.foodName
            : "food";
    }
}
