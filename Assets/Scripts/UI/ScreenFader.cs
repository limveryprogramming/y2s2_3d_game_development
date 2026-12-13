using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// summary
// Black screen transition between scenes: fade to black (alpha 0 -> 1), load the scene, fade back in (1 -> 0).
//
// - Lives on the FadeCanvas prefab (Assets/Resources/FadeCanvas.prefab, made by Tools > UI > Create Fade Canvas):
//     FadeCanvas (Canvas, CanvasGroup, GraphicRaycaster, Animator, ScreenFader)
//     └── Black (full screen black Image)
// - You do NOT put it in any scene. The first time it is needed it is spawned from Resources and kept
//   alive across scenes (DontDestroyOnLoad). Edit the prefab to change the colour, add a logo, etc.
// - SceneTravel (every door, Retry, night start) loads scenes through it.
// - The fade itself is played by the Animator (states FadeOut / FadeIn, alpha of the CanvasGroup).
//   Fade Out / Fade In Seconds set how long they take. No Animator -> the alpha is faded by code.
// - Runs on unscaled time, so it still works while the game is paused (Time.timeScale = 0).
// - While the screen is not clear it blocks UI clicks.
// - Events for sound or other scripts: FadeOutStarted, FadedOut (fully black), FadeInStarted, FadeInFinished.
public class ScreenFader : MonoBehaviour
{
    public const string ResourcePath = "FadeCanvas";
    public const string FadeOutState = "FadeOut";
    public const string FadeInState = "FadeIn";

    private static readonly int FadeOutHash = Animator.StringToHash(FadeOutState);
    private static readonly int FadeInHash = Animator.StringToHash(FadeInState);

    [SerializeField] private CanvasGroup group;
    [SerializeField] private Animator animator;

    [Header("Timing (seconds, unscaled)")]
    [SerializeField] private float fadeOutSeconds = 0.5f;
    [Tooltip("Stay fully black this long after the new scene is loaded (lets the player / camera settle first).")]
    [SerializeField] private float holdBlackSeconds = 0.1f;
    [SerializeField] private float fadeInSeconds = 0.6f;

    public static event Action FadeOutStarted;
    public static event Action FadedOut;
    public static event Action FadeInStarted;
    public static event Action FadeInFinished;

    public static bool IsBusy { get; private set; }

    private static ScreenFader instance;
    private float nextFadeInSeconds = -1f;   // one-off length for the next FadeIn() (e.g. a slow opening fade)
    private float nextExtraBlackSeconds;      // one-off: stay black this much longer after the next scene load

    public static ScreenFader Instance
    {
        get
        {
            if (instance == null) Create();
            return instance;
        }
    }

    // ---------- public API ----------

    // Fade to black, load the scene, fade back in. onArrived runs after the fade in has finished.
    public static void LoadScene(string scene, Action onArrived = null)
    {
        Instance.StartCoroutine(Instance.LoadRoutine(scene, onArrived));
    }

    public IEnumerator FadeOut()
    {
        FadeOutStarted?.Invoke();
        SetBlocking(true);
        yield return Play(FadeOutHash, fadeOutSeconds, 1f);
        FadedOut?.Invoke();
    }

    public IEnumerator FadeIn()
    {
        float seconds = nextFadeInSeconds > 0f ? nextFadeInSeconds : fadeInSeconds;
        nextFadeInSeconds = -1f;
        return FadeIn(seconds);
    }

    public IEnumerator FadeIn(float seconds)
    {
        FadeInStarted?.Invoke();
        yield return Play(FadeInHash, seconds, 0f);
        SetBlocking(false);
        FadeInFinished?.Invoke();
    }

    // Once, for the scene that is loading now: stay black blackSeconds longer, then fade in over fadeSeconds.
    // Call it from the new scene's Awake / Start (e.g. the Tutorial's opening black screen).
    public void SetNextArrival(float blackSeconds, float fadeSeconds)
    {
        nextExtraBlackSeconds = Mathf.Max(0f, blackSeconds);
        nextFadeInSeconds = fadeSeconds;
    }

    // fully black at once (no fade), e.g. before a slow fade in at the start of a scene
    public void SetBlack()
    {
        SetBlocking(true);
        if (animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, FadeOutHash))
        {
            // the Animator keeps writing the alpha of its last state: park it on the end of FadeOut
            animator.Play(FadeOutHash, 0, 1f);
            animator.Update(0f);
        }
        group.alpha = 1f;
    }

    // ---------- routines ----------

    private IEnumerator LoadRoutine(string scene, Action onArrived)
    {
        IsBusy = true;
        yield return FadeOut();

        AsyncOperation op = SceneManager.LoadSceneAsync(scene);
        if (op != null)
        {
            while (!op.isDone) yield return null;
        }
        else
        {
            Debug.LogError("[Fade] could not load scene \"" + scene + "\".");
        }

        yield return ArriveRoutine(onArrived);
    }

    private IEnumerator ArriveRoutine(Action onArrived)
    {
        // one frame so Awake / Start of the new scene ran (player spawned at the door, camera in place)
        yield return null;
        float hold = holdBlackSeconds + nextExtraBlackSeconds;
        nextExtraBlackSeconds = 0f;
        if (hold > 0f) yield return new WaitForSecondsRealtime(hold);

        yield return FadeIn();
        IsBusy = false;
        onArrived?.Invoke();
    }

    // plays the Animator state (clips are 1 second long, so speed = 1 / seconds),
    // or fades the alpha by code when there is no Animator
    private IEnumerator Play(int stateHash, float seconds, float targetAlpha)
    {
        seconds = Mathf.Max(0.01f, seconds);

        if (animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, stateHash))
        {
            animator.speed = 1f / seconds;
            animator.Play(stateHash, 0, 0f);
            animator.Update(0f);

            float timeout = seconds + 1f;
            while (timeout > 0f)
            {
                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                if (info.shortNameHash == stateHash && info.normalizedTime >= 1f) break;
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            group.alpha = targetAlpha;   // the state holds its last frame anyway, this just makes sure
            yield break;
        }

        float start = group.alpha;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / seconds;
            group.alpha = Mathf.Lerp(start, targetAlpha, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        group.alpha = targetAlpha;
    }

    private void SetBlocking(bool block)
    {
        group.blocksRaycasts = block;
        group.interactable = block;
    }

    // ---------- setup ----------

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        if (group == null) group = GetComponent<CanvasGroup>();
        if (animator == null) animator = GetComponent<Animator>();
        if (animator != null) animator.updateMode = AnimatorUpdateMode.UnscaledTime;

        group.alpha = 0f;
        SetBlocking(false);
    }

    private static void Create()
    {
        ScreenFader prefab = Resources.Load<ScreenFader>(ResourcePath);
        if (prefab != null)
        {
            ScreenFader spawned = Instantiate(prefab);
            spawned.name = prefab.name;
            instance = spawned;   // Awake already set it, this is just in case
            return;
        }

        // no prefab yet (Tools > UI > Create Fade Canvas not run): build a plain one by code so travel still works
        Debug.LogWarning("[Fade] Resources/" + ResourcePath + ".prefab not found, using a plain black fade. " +
                         "Run Tools > UI > Create Fade Canvas to make the prefab.");
        GameObject go = new GameObject("FadeCanvas (auto)");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;
        go.AddComponent<CanvasGroup>();
        go.AddComponent<GraphicRaycaster>();

        GameObject black = new GameObject("Black", typeof(RectTransform), typeof(Image));
        black.transform.SetParent(go.transform, false);
        RectTransform rt = (RectTransform)black.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        black.GetComponent<Image>().color = Color.black;

        go.AddComponent<ScreenFader>();   // Awake sets instance
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        instance = null;
        IsBusy = false;
        FadeOutStarted = null;
        FadedOut = null;
        FadeInStarted = null;
        FadeInFinished = null;
    }
}
