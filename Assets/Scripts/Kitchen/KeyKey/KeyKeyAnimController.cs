
using System.Collections;
using UnityEngine;

public class KeyKeyAnimController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private AudioSource voiceSource;
    [SerializeField] private GameObject visualRoot;

    [Header("Voice")]
    [SerializeField, Min(0f)] private float gapBetweenClips = 0.2f;

    private Coroutine speakRoutine;

    public bool IsSpeaking { get; private set; }

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (voiceSource == null) voiceSource = GetComponent<AudioSource>();
        if (visualRoot == null) visualRoot = gameObject;
    }

    public void SetActive(bool active)
    {
        if (!active) StopSpeaking();
        if (visualRoot != null) visualRoot.SetActive(active);
    }

    // Plays an animation by trigger name. Does nothing if the Animator has no such parameter yet.
    public void Play(AnimatronicAnim anim)
    {
        if (animator == null || !animator.gameObject.activeInHierarchy) return;

        string trigger = anim.ToString();   // Enum name == Animator trigger name

        if (HasTrigger(trigger)) animator.SetTrigger(trigger);
    }

    // Checks the Animator has this parameter, so a missing one never spams the Console
    private bool HasTrigger(string triggerName)
    {
        if (animator.runtimeAnimatorController == null) return false;

        foreach (var p in animator.parameters)
        {
            if (p.name == triggerName && p.type == AnimatorControllerParameterType.Trigger)
                return true;
        }
        return false;
    }

    public void Speak(params AudioClip[] clips)
    {
        if (voiceSource == null || clips == null || clips.Length == 0) return;
        if (!gameObject.activeInHierarchy) return;

        StopSpeaking();
        speakRoutine = StartCoroutine(SpeakRoutine(clips));
    }

    public void StopSpeaking()
    {
        if (speakRoutine != null)
        {
            StopCoroutine(speakRoutine);
            speakRoutine = null;
        }

        if (voiceSource != null) voiceSource.Stop();
        IsSpeaking = false;
    }

    private IEnumerator SpeakRoutine(AudioClip[] clips)
    {
        IsSpeaking = true;

        foreach (var clip in clips)
        {
            if (clip == null) continue;

            voiceSource.clip = clip;
            voiceSource.Play();
            yield return new WaitForSeconds(clip.length + gapBetweenClips);
        }

        IsSpeaking = false;
        speakRoutine = null;
    }

    private void OnDisable()
    {
        speakRoutine = null;
        IsSpeaking = false;
    }
}
public enum KeyKeyAnim
{
    Idle,
    GiveOrder,
    Correct,
    Angry, //Wrong
    JumpScare
}
