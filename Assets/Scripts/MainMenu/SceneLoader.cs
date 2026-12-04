using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// summary
// Loads a scene asynchronously and shows a loading progress bar.
// Bind each scene button's OnClick to SceneLoader.Load and type the scene name as the argument.
// The scene must be added to Scenes In Build (File > Build Profiles / Build Settings) first.
public class SceneLoader : MonoBehaviour
{
    [SerializeField] GameObject loadingPanel;     // Loading screen (hidden by default)
    [SerializeField] Slider progressBar;          // Progress bar, Min 0 / Max 1
    [SerializeField] float minLoadingTime = 0.8f; // Minimum display time so it doesn't flash by

    bool isLoading;

    // Load by scene name (the string argument can be set directly in the Inspector).
    public void Load(string sceneName)
    {
        if (isLoading) return;
        StartCoroutine(LoadRoutine(sceneName));
    }

    // Load by index in Build Settings.
    public void Load(int buildIndex)
    {
        if (isLoading) return;
        StartCoroutine(LoadRoutine(SceneUtility.GetScenePathByBuildIndex(buildIndex)));
    }

    IEnumerator LoadRoutine(string scene)
    {
        isLoading = true;
        loadingPanel.SetActive(true);
        progressBar.value = 0f;

        AsyncOperation op = SceneManager.LoadSceneAsync(scene);
        if (op == null)
        {
            Debug.LogError($"Scene \"{scene}\" not found. Check that it is added to Build Settings.");
            loadingPanel.SetActive(false);
            isLoading = false;
            yield break;
        }

        // Unity pauses at 90% until activation is allowed, so we release it manually
        op.allowSceneActivation = false;

        float shown = 0f;
        float elapsed = 0f;

        while (shown < 1f || elapsed < minLoadingTime)
        {
            elapsed += Time.unscaledDeltaTime;

            // Map Unity's 0..0.9 progress to 0..1 and ease the bar toward it
            float target = Mathf.Clamp01(op.progress / 0.9f);
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 1.5f);
            progressBar.value = shown;
            yield return null;
        }

        // fade to black, switch the scene, fade back in. ScreenFader finishes it, because this object
        // is destroyed together with the menu scene.
        ScreenFader.ActivateWithFade(op);
    }
}