using UnityEngine;
using UnityEngine.SceneManagement;

// One rule for the mouse cursor in the whole game:
// - MainMenu scene (main menu + save slot menu): cursor visible and free.
// - Every other scene (gameplay): cursor hidden and locked, always.
//
// Created automatically when the game starts, nothing to put in any scene.
// It re-applies the rule every frame, so other scripts (e.g. PlayerController being disabled
// during a jumpscare or scene change) cannot make the cursor show up in gameplay.
public class CursorManager : MonoBehaviour
{
    private const string MenuScene = "MainMenu";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        var go = new GameObject("[CursorManager]");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<CursorManager>();
    }

    // Set by the 3D main menu (MenuInteractor) while the player walks around the menu room:
    // the cursor is then hidden and locked like in gameplay. Only used in the MainMenu scene.
    public static bool MenuCursorLocked { get; set; }

    // true = cursor should be visible in the active scene
    public static bool ShowCursor
    {
        get { return SceneManager.GetActiveScene().name == MenuScene && !MenuCursorLocked; }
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
