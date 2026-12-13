using System;
using System.Collections;
using TMPro;
using UnityEngine;

// summary
// The fade to black shown when a night is started from the main menu, then loads the scene MainMenu passes (the Hallway).
// The "NIGHT 1 / 11:00 PM" card itself is in the Hallway (HallwayShiftScreen); tick Show Night Text to show it here too.
//
// The fade is an Animator clip (Tools > Main Menu > Build Menu UI creates it):
// the "Show" state animates the CanvasGroup alpha 0 -> 1, holds, and the scene loads when the clip ends.
// No Animator assigned -> a simple fade in code is used instead, so it still works.
//
// Started by MainMenu with Play(). Fires Finished right before the scene loads (for a sound, for example).
[RequireComponent(typeof(CanvasGroup))]
public class NightTransition : MonoBehaviour
{
    public const string ShowStateName = "Show";

    [SerializeField] private TMP_Text nightText;
    [SerializeField] private string nightFormat = "NIGHT {0}";

    [Tooltip("Unticked = only fade to black here; the \"NIGHT 1 / 11:00 PM\" card is shown in the Hallway (HallwayShiftScreen).")]
    [SerializeField] private bool showNightText = false;
    [SerializeField] private Animator animator;

    [Tooltip("Only used when Play() gets no scene. MainMenu always passes its Start Scene (Hallway).")]
    [SerializeField] private string firstScene = "Kitchen";

    [Header("Fallback fade (no Animator)")]
    [SerializeField] private float fadeSeconds = 0.8f;
    [SerializeField] private float holdSeconds = 1.5f;

    public bool IsPlaying { get; private set; }

    public event Action Finished;

    private CanvasGroup group;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
    }

    // scene = null -> First Scene (Kitchen). Continue passes "Hallway".
    public void Play(int night, string scene = null)
    {
        if (IsPlaying) return;
        gameObject.SetActive(true);
        StartCoroutine(PlayRoutine(night, string.IsNullOrEmpty(scene) ? firstScene : scene));
    }

    private IEnumerator PlayRoutine(int night, string scene)
    {
        IsPlaying = true;
        if (nightText != null)
        {
            nightText.gameObject.SetActive(showNightText);
            if (showNightText) nightText.text = string.Format(nightFormat, night);
        }

        group.alpha = 0f;
        group.blocksRaycasts = true;    // no more menu clicks while the transition runs
        group.interactable = false;

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.Play(ShowStateName, 0, 0f);
            yield return null;          // let the Animator enter the state before reading its length
            float length = animator.GetCurrentAnimatorStateInfo(0).length;
            yield return new WaitForSecondsRealtime(length);
        }
        else
        {
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = t / fadeSeconds;
                yield return null;
            }
            group.alpha = 1f;
            yield return new WaitForSecondsRealtime(holdSeconds);
        }

        Finished?.Invoke();
        if (!SceneTravel.Go(scene))
        {
            // scene missing from Scenes In Build: hide again so the menu is usable
            group.alpha = 0f;
            group.blocksRaycasts = false;
            gameObject.SetActive(false);
        }
        IsPlaying = false;
    }
}
