using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Makes sure every scene has exactly ONE active AudioListener (Unity warns
// "There are 2 audio listeners in the scene" otherwise, e.g. when an extra camera was added with GameObject > Camera).
// Nothing to put in the scene: it runs by itself after every scene load.
// It keeps the listener on the Main Camera (tag MainCamera) and switches the others off,
// and prints which ones it switched off so they can be removed from the scene later.
public static class AudioListenerGuard
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    // With "Enter Play Mode Options > Reload Scene" off, sceneLoaded does NOT fire for the scene that is
    // already open when Play is pressed, so check it here too.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CheckFirstScene()
    {
        HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);
        if (listeners.Length <= 1) return;

        // keep the one on the main camera, otherwise the first one found
        AudioListener keep = null;
        Camera main = Camera.main;
        if (main != null) keep = main.GetComponent<AudioListener>();
        if (keep == null || !keep.enabled) keep = listeners[0];

        foreach (AudioListener l in listeners)
        {
            if (l == keep || !l.enabled) continue;
            l.enabled = false;
            Debug.Log("[AudioListenerGuard] " + scene.name + ": switched off the extra AudioListener on \"" + l.name +
                      "\" (kept \"" + keep.name + "\"). Remove it from the scene to keep things clean.", l);
        }
    }
}
