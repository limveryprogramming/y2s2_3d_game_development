using System;
using System.Collections;
using UnityEngine;

public class KeyKeyController : MonoBehaviour
{
    [SerializeField] GameObject model;          // The model to show/hide
    [SerializeField] Animator animator;
    [SerializeField] AudioSource voiceSource;
    [SerializeField, Min(0f)] float crossFadeTime = 0.1f;

    int[] animHashes;
    Coroutine speaking;

    public AnimatronicAnim CurrentAnim { get; private set; }
    public bool IsSpeaking => speaking != null;

    void Awake()
    {
        if (model == null || animator == null || voiceSource == null)
        {
            Debug.LogError($"{name}: Model, Animator or VoiceSource is not assigned!", this);
            enabled = false;
            return;
        }

        // Convert enum names to hashes so we don't use strings every call
        var values = (AnimatronicAnim[])Enum.GetValues(typeof(AnimatronicAnim));
        animHashes = new int[values.Length];
        foreach (var v in values)
            animHashes[(int)v] = Animator.StringToHash(v.ToString());
    }

    public void SetActive(bool active)
    {
        if (model == null) return;

        if (!active) StopSpeaking();
        model.SetActive(active);
        if (active) Play(AnimatronicAnim.Idle);
    }

    public void Play(AnimatronicAnim anim)
    {
        if (model == null || animator == null || animHashes == null) return;
        if (!model.activeInHierarchy) return;

        int hash = animHashes[(int)anim];

        // Skip silently if the Animator has no state with this name yet
        if (!animator.HasState(0, hash)) return;

        CurrentAnim = anim;
        animator.CrossFadeInFixedTime(hash, crossFadeTime);
    }

    // Play several voice clips in order (e.g. order voice -> first hint)
    public void Speak(params AudioClip[] clips)
    {
        if (voiceSource == null || clips == null || clips.Length == 0) return;
        if (!isActiveAndEnabled) return;

        StopSpeaking();
        speaking = StartCoroutine(SpeakRoutine(clips));
    }

    public void StopSpeaking()
    {
        if (speaking != null) StopCoroutine(speaking);
        speaking = null;
        if (voiceSource != null) voiceSource.Stop();
    }

    IEnumerator SpeakRoutine(AudioClip[] clips)
    {
        foreach (var clip in clips)
        {
            if (clip == null) continue;
            voiceSource.clip = clip;
            voiceSource.Play();
            yield return new WaitForSeconds(clip.length);
        }
        speaking = null;
    }

    void OnDisable()
    {
        speaking = null;
    }
}