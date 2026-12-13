using UnityEngine;

// summary
// Bearly's door rules. How he waits / attacks comes from his PhaseAttackSettings asset;
// the door itself is a scene object and stays on BearlyAnimatronic.
[CreateAssetMenu(fileName = "BearlySettings", menuName = "Game/Animatronic/Bearly Settings")]
public class BearlySettings : ScriptableObject
{
    [Tooltip("How long the player must keep the door fully closed (without letting go) to make Bearly leave.")]
    [Min(0f)]
    [SerializeField] private float holdToDefendSeconds = 2f;

    [Header("Walking")]
    [Tooltip("Walk speed (m/s) to the approach point and the check point. 0 = teleport like before.")]
    [Min(0f)]
    [SerializeField] private float walkSpeed = 1.5f;

    [Tooltip("How fast he turns toward the point he walks to (degrees per second). 0 = turn instantly.")]
    [Min(0f)]
    [SerializeField] private float walkTurnSpeed = 360f;

    [Header("Appear In The Dark")]
    [Tooltip("Lights stay off this long while he moves to the attack point. 0 = no blackout.")]
    [Min(0f)]
    [SerializeField] private float lightsOffSeconds = 1.5f;

    [Tooltip("After he shows up in the room facing the player, he stares this long before the jumpscare. 0 = jumpscare right away.")]
    [Min(0f)]
    [SerializeField] private float revealToJumpscareSeconds = 1f;

    [Tooltip("Turn to face the player when he shows up at the door.")]
    [SerializeField] private bool facePlayer = true;
    [Tooltip("Keep turning toward the player while he stands at the door.")]
    [SerializeField] private bool keepFacingPlayer = true;
    [Tooltip("Extra turn (degrees) if the model's front is not its blue Z axis.")]
    [SerializeField] private float faceYawOffset = 0f;

    public float HoldToDefendSeconds { get { return holdToDefendSeconds; } }
    public float WalkSpeed { get { return walkSpeed; } }
    public float WalkTurnSpeed { get { return walkTurnSpeed; } }
    public float LightsOffSeconds { get { return lightsOffSeconds; } }
    public float RevealToJumpscareSeconds { get { return revealToJumpscareSeconds; } }
    public bool FacePlayer { get { return facePlayer; } }
    public bool KeepFacingPlayer { get { return keepFacingPlayer; } }
    public float FaceYawOffset { get { return faceYawOffset; } }
}
