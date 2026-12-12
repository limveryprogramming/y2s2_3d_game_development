using UnityEngine;

// summary
// KeyKey's order, anger, deadline and attack (teleport) numbers + its voice clips.
// The AudioSource that plays the clips is a scene object and stays on KeyKeyAnimatronic.
[CreateAssetMenu(fileName = "KeyKeySettings", menuName = "Game/Animatronic/KeyKey Settings")]
public class KeyKeySettings : ScriptableObject
{
    [Header("Order")]
    [Tooltip("The recipe steps the player must cook, in this order. The last step is the dish KeyKey wants.")]
    [SerializeField] private RecipeData[] orderSteps;

    [Tooltip("Ticked = KeyKey only orders during the Cook objective. Unticked = orders as soon as it is activated.")]
    [SerializeField] private bool onlyDuringCookObjective = true;

    [Tooltip("Ticked = after an order is finished, KeyKey orders again after Next Order Delay seconds.")]
    [SerializeField] private bool repeatOrders = false;
    [Min(0f)] [SerializeField] private float nextOrderDelay = 10f;

    [Header("Before the order")]
    [Tooltip("What KeyKey says while the food is not fetched yet (before the Cook objective). Repeated every Tip Repeat Seconds.")]
    [TextArea] [SerializeField] private string fetchFoodReminder = "Where is my chicken? Go to the Freezer Room and bring it here first!";

    [Header("Tips")]
    [Tooltip("Repeat the tip for the current step every X seconds (0 = only when the step changes).")]
    [Min(0f)] [SerializeField] private float tipRepeatSeconds = 20f;
    [Tooltip("How fast KeyKey turns to face the player while it is calm.")]
    [Min(0f)] [SerializeField] private float facePlayerSpeed = 3f;

    [Header("Punish")]
    [Tooltip("Unticked = mistakes, waiting too long and the 6 AM deadline only write a Debug.Log.")]
    [SerializeField] private bool punishEnabled = false;

    [Header("Anger")]
    [Min(1)] [SerializeField] private int maxAnger = 3;
    [Tooltip("Seconds after getting angry in which KeyKey cannot get angry again (so one mistake = one anger).")]
    [Min(0f)] [SerializeField] private float angerCooldown = 1.5f;
    [Tooltip("Seconds without finishing the next step at dice level 1 before KeyKey gets angry (+1).")]
    [Min(0f)] [SerializeField] private float maxIdleSeconds = 90f;
    [Tooltip("Same, at dice level 21 (higher level = less waiting).")]
    [Min(0f)] [SerializeField] private float minIdleSeconds = 30f;

    [Header("Deadline (6 AM)")]
    [Tooltip("Real seconds before 6 AM at which an unfinished order makes KeyKey teleport to the player and jumpscare. Must be > 0.")]
    [Min(0.1f)] [SerializeField] private float deadlineSecondsBefore6AM = 1f;

    [Header("Attack (anger is full)")]
    [Tooltip("KeyKey teleports this far in front of the player's view (metres, flat). Walls / NavMesh edges pull it closer.")]
    [Min(0.3f)] [SerializeField] private float teleportDistance = 1.2f;
    [Tooltip("Seconds KeyKey stands in front of the player, staring, before the jumpscare.")]
    [Min(0f)] [SerializeField] private float jumpscareDelay = 2f;

    [Header("Feedback")]
    [SerializeField] private Color calmColor = Color.white;
    [SerializeField] private Color angryColor = Color.red;
    [SerializeField] private AudioClip tipClip;
    [SerializeField] private AudioClip angryClip;
    [SerializeField] private AudioClip happyClip;
    [SerializeField] private AudioClip chaseClip;
    [SerializeField] private AudioClip jumpscareClip;
    [SerializeField] private Vector2 pitchRange = new Vector2(0.9f, 1.1f);

    public RecipeData[] OrderSteps { get { return orderSteps; } }
    public bool OnlyDuringCookObjective { get { return onlyDuringCookObjective; } }
    public bool RepeatOrders { get { return repeatOrders; } }
    public float NextOrderDelay { get { return nextOrderDelay; } }
    public string FetchFoodReminder { get { return fetchFoodReminder; } }
    public float TipRepeatSeconds { get { return tipRepeatSeconds; } }
    public float FacePlayerSpeed { get { return facePlayerSpeed; } }
    public bool PunishEnabled { get { return punishEnabled; } }
    public int MaxAnger { get { return maxAnger; } }
    public float AngerCooldown { get { return angerCooldown; } }
    public float MaxIdleSeconds { get { return maxIdleSeconds; } }
    public float MinIdleSeconds { get { return minIdleSeconds; } }
    public float DeadlineSecondsBefore6AM { get { return deadlineSecondsBefore6AM; } }
    public float TeleportDistance { get { return teleportDistance; } }
    public float JumpscareDelay { get { return jumpscareDelay; } }
    public Color CalmColor { get { return calmColor; } }
    public Color AngryColor { get { return angryColor; } }
    public AudioClip TipClip { get { return tipClip; } }
    public AudioClip AngryClip { get { return angryClip; } }
    public AudioClip HappyClip { get { return happyClip; } }
    public AudioClip ChaseClip { get { return chaseClip; } }
    public AudioClip JumpscareClip { get { return jumpscareClip; } }
    public Vector2 PitchRange { get { return pitchRange; } }
}
