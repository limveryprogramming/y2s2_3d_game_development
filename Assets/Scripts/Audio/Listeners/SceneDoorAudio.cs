using UnityEngine;

// summary
// Door sounds for a SceneDoor: open when the player walks through, a "locked" sound when it is locked.
// Added by GameSfx when the scene loads (no need to put it on the door by hand). Clips: GameAudioLibrary > Doors.
[RequireComponent(typeof(SceneDoor))]
public class SceneDoorAudio : MonoBehaviour
{
    private SceneDoor door;

    private void Awake()
    {
        door = GetComponent<SceneDoor>();
    }

    private void OnEnable()
    {
        door.Opened += HandleOpened;
        door.LockedAttempt += HandleLocked;
    }

    private void OnDisable()
    {
        door.Opened -= HandleOpened;
        door.LockedAttempt -= HandleLocked;
    }

    // 2D: the next scene starts loading right away, a sound in this room would be cut off
    private void HandleOpened()
    {
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib != null) GameSfx.Play2D(lib.doorOpen, lib.doorVolume);
    }

    private void HandleLocked()
    {
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib != null) GameSfx.PlayAt(lib.doorLocked, transform.position, lib.doorVolume);
    }
}
