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
// Recorded lines (GameAudioLibrary > KeyKey: order / complete per dish, "Good. Next!", dish served, chase)
// are used first when the line has one. Otherwise the mood clips below, otherwise:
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
        keyKey.DishServed += HandleDishServed;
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
        keyKey.DishServed -= HandleDishServed;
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
        GameAudioLibrary.DishLines dish = SingleDishLines();
        Say("Order up! I want " + keyKey.OrderDishNames + ". Do exactly what I tell you!", Mood.Talk, true,
            dish != null ? dish.order : null);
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
        Say("Good. Next!", Mood.Happy, false, Lib != null ? Lib.keyKeyGoodNext : null);
    }

    private void HandleOrderCompleted()
    {
        GameAudioLibrary.DishLines dish = SingleDishLines();
        Say("Perfect! That is how you make " + keyKey.OrderDishNames + "!", Mood.Happy, true,
            dish != null ? dish.complete : null);
    }

    // one dish of a multi-dish order (Night 5) is done; the tip for the next dish comes right after
    private void HandleDishServed(FoodData served, FoodData next)
    {
        string line = next == served
            ? "Good " + FoodName(served) + "! Now one more."
            : "Good " + FoodName(served) + "! Now make the " + FoodName(next) + ".";
        AudioClip recorded = Lib == null ? null : (next == served ? Lib.keyKeyDishServedSame : Lib.keyKeyDishServedNext);
        Say(line, Mood.Happy, true, recorded);
    }

    private static string FoodName(FoodData food)
    {
        return food != null && !string.IsNullOrEmpty(food.foodName) ? food.foodName : "food";
    }

    private void HandleComplained(string reason)
    {
        // interrupts the current line; the repeated tip (TipGiven) is queued right behind it
        Say(reason, Mood.Angry, true);
    }

    private void HandleChaseStarted()
    {
        Say("THAT IS IT! YOU ARE RUINING MY KITCHEN!", Mood.Furious, true, Lib != null ? Lib.keyKeyChased : null);
    }

    private void HandleJumpscared()
    {
        Subtitles.Clear();
        if (voice != null) voice.Stop();
    }

    // ---------- recorded lines ----------

    private static GameAudioLibrary Lib
    {
        get { return GameSfx.Lib; }
    }

    // the recorded order / complete lines of tonight's dish, null when the order mixes dishes (Night 5)
    private GameAudioLibrary.DishLines SingleDishLines()
    {
        return Lib != null ? Lib.FindDish(keyKey.SingleDishFood) : null;
    }

    // ---------- talking ----------

    // recordedLine: a recorded clip of exactly this line (GameAudioLibrary > KeyKey), used instead of the mood clip / babble
    private void Say(string text, Mood mood, bool interrupt, AudioClip recordedLine = null)
    {
        if (string.IsNullOrEmpty(text)) return;

        AudioClip recorded = recordedLine != null ? recordedLine : ClipFor(mood);
        float seconds = Subtitles.ReadingSeconds(text);
        if (recorded != null) seconds = Mathf.Max(seconds, recorded.length + 0.5f);

        Subtitles.Say(speakerName, text, speakerColor, seconds, interrupt, () => Speak(text, mood, recordedLine));
    }

    // called by Subtitles when the line appears on screen
    private void Speak(string text, Mood mood, AudioClip recordedLine)
    {
        if (voice == null) return;

        voice.Stop();
        AudioClip clip = recordedLine != null ? recordedLine : ClipFor(mood);
        if (clip == null)
        {
            if (babble != null) Destroy(babble);
            babble = MakeBabble(text, mood);
            clip = babble;
        }
        voice.pitch = 1f;
        voice.PlayOneShot(clip, volume * AudioManager.EffectiveSfxVolume);   // Sound Effects slider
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

    // KeyKey's babble: a big chef, low voice; the mood changes the pitch and speed (BabbleVoice makes the sound)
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
        return BabbleVoice.Make(text, basePitch, syllableSeconds, wobble, "KeyKeyBabble");
    }
}
