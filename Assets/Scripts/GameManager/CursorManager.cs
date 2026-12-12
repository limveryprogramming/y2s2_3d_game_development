using UnityEngine;
using UnityEngine.SceneManagement;

// One rule for the mouse cursor in the whole game:
// - MainMenu scene (main menu + save slot menu): cursor visible and free (unless MenuCursorLocked).
// - Tutorial (the 3D parking lot, plain Player prefab + SceneDoor) is gameplay: hidden and locked.
// - Every other scene (gameplay): cursor hidden and locked, always.
//
// Created automatically when the game starts, nothing to put in any scene.
// It re-applies the rule every frame, so other scripts (e.g. PlayerController being disabled
// during a jumpscare or scene change) cannot make the cursor show up in gameplay.
public class CursorManager : MonoBehaviour
{
    private static readonly string[] MenuScenes = { "MainMenu" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        var go = new GameObject("[CursorManager]");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<CursorManager>();
        // a lock set by one scene (e.g. the car intro) must never hide the cursor in the next one
        SceneManager.sceneLoaded += (scene, mode) => MenuCursorLocked = false;
    }

    // Set by the 3D main menu (MenuInteractor) while the player walks around the menu room:
    // the cursor is then hidden and locked like in gameplay. Only used in the menu scenes.
    public static bool MenuCursorLocked { get; set; }

    // true = cursor should be visible in the active scene
    public static bool ShowCursor
    {
        get { return System.Array.IndexOf(MenuScenes, SceneManager.GetActiveScene().name) >= 0 && !MenuCursorLocked; }
    }

    private void LateUpdate()
    {
        Apply();
    }

    // Clicking back into the Game view / window can reset the cursor, so apply again on focus
    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) Apply();
    }

    private static void Apply()
    {
        bool show = ShowCursor;
        CursorLockMode mode = show ? CursorLockMode.None : CursorLockMode.Locked;

        if (Cursor.visible != show) Cursor.visible = show;
        if (Cursor.lockState != mode) Cursor.lockState = mode;
    }
}
