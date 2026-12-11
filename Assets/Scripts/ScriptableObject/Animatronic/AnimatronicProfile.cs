using UnityEngine;

// summary
// WHO an animatronic is + how its dice behaves. One asset per character (Assets/Settings/Animatronic).
// Every animatronic (AnimatronicBase) points to one profile; AnimatronicDice reads its numbers from it.
//
// Making a new animatronic:
// 1. Add its name to the AnimatronicId enum (at the end).
// 2. Create > Game > Animatronic > Profile, set the Id and the dice numbers.
// 3. Drag the profile into the new character's Profile slot.
// The level manager, night levels JSON and custom night then work with it automatically.
[CreateAssetMenu(fileName = "AnimatronicProfile", menuName = "Game/Animatronic/Profile")]
public class AnimatronicProfile : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private AnimatronicId id;
    [SerializeField] private string displayName = "Animatronic";
    [Tooltip("Optional picture for menus (custom night, game over screen...).")]
    [SerializeField] private Sprite portrait;

    [Header("Jumpscare")]
    [Tooltip("Optional: lock the player's camera onto this animatronic's face when it jumpscares " +
             "(Create > Game > Animatronic > Jumpscare Camera Settings). Empty = no camera lock.")]
    [SerializeField] private JumpscareCameraSettings jumpscareCamera;

    [Header("Dice")]
    [Tooltip("Level used when no night settings / custom night give one. 0 = off.")]
    [Range(0, AnimatronicDice.DiceMax)]
    [SerializeField] private int defaultLevel = 10;

    [Tooltip("Seconds between dice rolls.")]
    [Min(0.1f)]
    [SerializeField] private float rollInterval = 5f;

    [Tooltip("Guaranteed move after this many seconds without one. 0 = no guarantee.")]
    [Min(0f)]
    [SerializeField] private float guaranteeSeconds = 20f;

    [Tooltip("Idle time when the room starts: for this many seconds every roll fails. 0 = none.")]
    [Min(0f)]
    [SerializeField] private float startDelaySeconds = 8f;

    public AnimatronicId Id { get { return id; } }
    public string DisplayName { get { return displayName; } }
    public Sprite Portrait { get { return portrait; } }
    public JumpscareCameraSettings JumpscareCamera { get { return jumpscareCamera; } }
    public int DefaultLevel { get { return defaultLevel; } }
    public float RollInterval { get { return rollInterval; } }
    public float GuaranteeSeconds { get { return guaranteeSeconds; } }
    public float StartDelaySeconds { get { return startDelaySeconds; } }
}
