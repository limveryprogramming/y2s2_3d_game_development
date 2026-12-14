using UnityEngine;

// summary
// KeyKey's order, anger, deadline and attack (chase) numbers + its voice clips.
// The AudioSource that plays the clips is a scene object and stays on KeyKeyAnimatronic.
[CreateAssetMenu(fileName = "KeyKeySettings", menuName = "Game/Animatronic/KeyKey Settings")]
public class KeyKeySettings : ScriptableObject
{
    [Header("Order")]
    [Tooltip("What KeyKey orders on every night (Assets/Settings/Game/NightMenu). Empty = Order Steps below on every night.")]
    [SerializeField] private NightMenu nightMenu;

    [Tooltip("Fallback when Night Menu is empty: the recipe steps the player must cook, in this order. The last step is the dish KeyKey wants.")]
    [SerializeField] private RecipeData[] orderSteps;

    [Tooltip("Ticked = KeyKey only orders during the Cook objective. Unticked = orders as soon as it is activated.")]
    [SerializeField] private bool onlyDuringCookObjective = true;

    [Tooltip("Ticked = after an order is finished, KeyKey orders again after Next Order Delay seconds.")]
    [SerializeField] private bool repeatOrders = false;
    [Min(0f)] [SerializeField] private float nextOrderDelay = 10f;

    [Header("Before the order")]
    [Tooltip("What KeyKey says while the food is not fetched yet (before the Cook objective). Repeated every Tip Repeat Seconds.\n" +
             "{food} is replaced with that night's raw food, e.g. \"Raw Chicken Drumstick and Onion\".")]
    [TextArea] [SerializeField] private string fetchFoodReminder = "Where is my {food}? Go to the Freezer Room and bring it here first!";

    [Header("Tips")]
    [Tooltip("Repeat the tip for the current step every X seconds (0 = only when the step changes).")]
    [Min(0f)] [SerializeField] private float tipRepeatSeconds = 20f;

    [Header("Punish")]
    [Tooltip("Unticked = mistakes, waiting too long and the 6 AM deadline only write a Debug.Log.")]
    [SerializeField] private bool punishEnabled = false;

    [Header("Anger")]
    [Min(1)] [SerializeField] private int maxAnger = 3;
    [Tooltip("Seconds after getting angry in which KeyKey cannot get angry again (so one mistake = one anger).")]
    [Min(0f)] [SerializeField] private float angerCooldown = 1.5f;
    [Tooltip("Seconds without finishing the next step before KeyKey gets angry (+1), per night. " +
             "Element 0 = Night 1, Element 1 = Night 2... Nights after the last one use the last value.")]
    [SerializeField] private float[] idleSecondsPerNight = { 90f, 75f, 60f, 45f, 30f };

    [Header("Deadline (6 AM)")]
    [Tooltip("Real seconds before 6 AM at which an unfinished order makes KeyKey run at the player and jumpscare. Must be > 0.")]
    [Min(0.1f)] [SerializeField] private float deadlineSecondsBefore6AM = 1f;

    [Header("Attack (anger is full)")]
    [Tooltip("How fast KeyKey walks at the player once its anger is full (NavMeshAgent speed).")]
    [Min(0f)] [SerializeField] private float chaseSpeed = 7f;
    [Tooltip("Speed of the walk animation while chasing. 1 = as animated, 2 = twice as fast.")]
    [Min(0f)] [SerializeField] private float chaseAnimSpeed = 2f;
    [Tooltip("How often the path to the player is refreshed while chasing (seconds).")]
    [Min(0.02f)] [SerializeField] private float chaseRepathInterval = 0.1f;
    [Tooltip("How fast KeyKey turns to follow its path while chasing (degrees per second). 0 = instantly.")]
    [Min(0f)] [SerializeField] private float chaseTurnSpeed = 540f;
    [Tooltip("KeyKey jumpscares right away once it is this close to the player (metres, flat).\n" +
             "If the profile has an animated jumpscare camera clip, the distance where that camera's first frame\n" +
             "meets the player's eyes is used instead, so KeyKey does not slide onto the player.")]
    [Min(0.3f)] [SerializeField] private float jumpscareDistance = 1.2f;

    [Header("Feedback")]
    [Tooltip("KeyKey's eye colour at 0 anger.")]
    [SerializeField] private Color calmColor = Color.white;
    [Tooltip("KeyKey's eye colour at max anger (the eyes blend towards it with every anger point).")]
    [SerializeField] private Color angryColor = Color.black;
    [SerializeField] private AudioClip tipClip;
    [SerializeField] private AudioClip angryClip;
    [SerializeField] private AudioClip happyClip;
    [SerializeField] private AudioClip chaseClip;
    [SerializeField] private AudioClip jumpscareClip;
    [SerializeField] private Vector2 pitchRange = new Vector2(0.9f, 1.1f);

    public RecipeData[] OrderSteps { get { return orderSteps; } }

    // The dishes KeyKey orders on this night (night starts at 1): the Night Menu, or Order Steps as one dish
    public NightMenu.Dish[] DishesForNight(int night)
    {
        if (nightMenu != null)
        {
            NightMenu.Dish[] dishes = nightMenu.DishesFor(night);
            if (dishes.Length > 0) return dishes;
        }
        if (orderSteps == null || orderSteps.Length == 0) return System.Array.Empty<NightMenu.Dish>();
        return new[] { new NightMenu.Dish { steps = orderSteps } };
    }
    public bool OnlyDuringCookObjective { get { return onlyDuringCookObjective; } }
    public bool RepeatOrders { get { return repeatOrders; } }
    public float NextOrderDelay { get { return nextOrderDelay; } }
    public string FetchFoodReminder { get { return fetchFoodReminder; } }
    public float TipRepeatSeconds { get { return tipRepeatSeconds; } }
    public bool PunishEnabled { get { return punishEnabled; } }
    public int MaxAnger { get { return maxAnger; } }
    public float AngerCooldown { get { return angerCooldown; } }
    // Idle wait for one night (night starts at 1); 0 or no list = never angry for waiting
    public float IdleSecondsForNight(int night)
    {
        if (idleSecondsPerNight == null || idleSecondsPerNight.Length == 0) return 0f;
        return Mathf.Max(0f, idleSecondsPerNight[Mathf.Clamp(night - 1, 0, idleSecondsPerNight.Length - 1)]);
    }
    public float DeadlineSecondsBefore6AM { get { return deadlineSecondsBefore6AM; } }
    public float ChaseSpeed { get { return chaseSpeed; } }
    public float ChaseAnimSpeed { get { return chaseAnimSpeed; } }
    public float ChaseRepathInterval { get { return chaseRepathInterval; } }
    public float ChaseTurnSpeed { get { return chaseTurnSpeed; } }
    public float JumpscareDistance { get { return jumpscareDistance; } }
    public Color CalmColor { get { return calmColor; } }
    public Color AngryColor { get { return angryColor; } }
    public AudioClip TipClip { get { return tipClip; } }
    public AudioClip AngryClip { get { return angryClip; } }
    public AudioClip HappyClip { get { return happyClip; } }
    public AudioClip ChaseClip { get { return chaseClip; } }
    public AudioClip JumpscareClip { get { return jumpscareClip; } }
    public Vector2 PitchRange { get { return pitchRange; } }
}
