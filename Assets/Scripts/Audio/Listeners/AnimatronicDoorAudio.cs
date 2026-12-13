using UnityEngine;

// summary
// Sounds for an AnimatronicDoor: a knock when an animatronic starts pushing it (Bearly at the door)
// and a creak when it starts swinging open by itself. Added by GameSfx when the scene loads.
// Clips: GameAudioLibrary > Doors (Door Knock, Door Creak).
[RequireComponent(typeof(AnimatronicDoor))]
public class AnimatronicDoorAudio : MonoBehaviour
{
    [Tooltip("The creak is not played again within this many seconds (letting go and grabbing the door again quickly).")]
    [SerializeField] private float creakCooldown = 2f;

    private AnimatronicDoor door;
    private bool wasPushed;
    private float lastCreak = -100f;

    private void Awake()
    {
        door = GetComponent<AnimatronicDoor>();
    }

    private void OnEnable()
    {
        door.OpeningChanged += HandleOpeningChanged;
        wasPushed = door.IsBeingPushed;
    }

    private void OnDisable()
    {
        door.OpeningChanged -= HandleOpeningChanged;
    }

    private void Update()
    {
        // AnimatronicDoor has no "pushed" event: watch the flag
        bool pushed = door.IsBeingPushed;
        if (pushed && !wasPushed)
        {
            GameAudioLibrary lib = GameSfx.Lib;
            if (lib != null) GameSfx.PlayAt(lib.doorKnock, transform.position, lib.doorVolume, 2f, 25f);
        }
        wasPushed = pushed;
    }

    private void HandleOpeningChanged(bool opening)
    {
        if (!opening || Time.time - lastCreak < creakCooldown) return;
        lastCreak = Time.time;
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib != null) GameSfx.PlayAt(lib.doorCreak, transform.position, lib.doorVolume);
    }
}
