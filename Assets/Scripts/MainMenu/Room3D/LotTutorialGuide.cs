using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// summary
// First-steps guide in the 3D lot (Tutorial scene). Put it on its own object in the scene (not on the Player,
// the Player stays the plain shared prefab). The hints go to PlayerUI's HintText through Subtitles,
// so the door's own prompt ("Hold Left Click to enter") still wins while the player looks at the door:
//   1. "Use W A S D to walk"                          until the player has walked a little (Player/Move)
//   2. "Go to the door and hold Left Click to enter"  until the scene changes (the door is a normal SceneDoor)
// Waits until the player can move (after the car intro).
public class LotTutorialGuide : MonoBehaviour
{
    private const float Forever = 9999f;

    [Tooltip("Assets/Scripts/Player/PlayerInputActions")]
    [SerializeField] private InputActionAsset inputActions;

    [SerializeField] private string moveHint = "Use W A S D to walk";
    [SerializeField] private string doorHint = "Go to the door and hold Left Click to enter";
    [SerializeField, Min(0f)] private float moveSeconds = 0.6f;    // walked this long in total = step 1 done

    private InputAction move;

    private void Awake()
    {
        if (inputActions != null) move = inputActions.FindAction("Player/Move", true);
        else Debug.LogError(name + ": LotTutorialGuide has no Input Actions. Assign Assets/Scripts/Player/PlayerInputActions.", this);
    }

    private IEnumerator Start()
    {
        if (move == null) yield break;

        // PlayerController enables Move only while the player can walk (not during the car intro)
        yield return null;
        while (!move.enabled) yield return null;
        // the Boss's call can still be talking (e.g. the intro was skipped): let its subtitles finish first
        while (GameSfx.IsVoicePlaying) yield return null;

        Subtitles.Say(null, moveHint, Color.white, Forever, true);
        float moved = 0f;
        while (moved < moveSeconds)
        {
            if (move.enabled && move.ReadValue<Vector2>().sqrMagnitude > 0.01f) moved += Time.deltaTime;
            yield return null;
        }

        Subtitles.Say(null, doorHint, Color.white, Forever, true);
    }
}
