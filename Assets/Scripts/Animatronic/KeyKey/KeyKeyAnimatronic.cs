using System;
using UnityEngine;

// summary
// KeyKey (Kitchen animatronic) - the picky customer.
//
// 1. When the Cook objective starts (or when KeyKey is activated during it), KeyKey places an ORDER:
//    a list of recipe steps the player must cook IN THIS ORDER (e.g. Batter Chicken -> Cook Chicken).
// 2. KeyKey gets ANGRY (+1) when the player does not follow the recipe:
//    - a cooking station rejects the food (wrong ingredient, missing / wrong seasoning),
//    - a station cooks a recipe that is not the next step of the order,
//    - the player is too slow (Patience runs out; the timer then starts again).
// 3. Anger reaches Max Anger (3) -> jumpscare (NightManager fails the night).
// 4. Every step cooked in order -> the order is complete, KeyKey calms down and the Cook objective is done.
//
// The dice level (AnimatronicDice, set by AnimatronicLevelManager / custom night) controls the patience:
// level 1 = slowest (Max Patience), level 21 = fastest (Min Patience). Level 0 = KeyKey is off and hidden.
// KeyKey only gets angry while NightManager allows it to attack (AttackAllowed), so it stops at 6 AM.
//
// Other scripts (order UI, sounds, particles) listen to the events below; KeyKey does not know about them.
[RequireComponent(typeof(AnimatronicDice))]
public class KeyKeyAnimatronic : AnimatronicBase
{
    private const int MaxDiceLevel = 21;

    [Header("Order")]
    [Tooltip("The recipe steps the player must cook, in this order. The last step is the dish KeyKey wants.")]
    [SerializeField] private RecipeData[] orderSteps;

    [Tooltip("Ticked = KeyKey only orders during the Cook objective. Unticked = orders as soon as it is activated.")]
    [SerializeField] private bool onlyDuringCookObjective = true;

    [Tooltip("Editor only: when pressing Play in this scene, jump the night objective to Cook so KeyKey orders right away.")]
    [SerializeField] private bool editorTestStartAtCook = false;

    [Tooltip("Ticked = after an order is finished, KeyKey orders again after Next Order Delay seconds.")]
    [SerializeField] private bool repeatOrders = false;
    [SerializeField] private float nextOrderDelay = 10f;

    [Header("Anger")]
    [Min(1)]
    [SerializeField] private int maxAnger = 3;

    [Tooltip("Seconds after getting angry in which KeyKey cannot get angry again (so one mistake = one anger).")]
    [SerializeField] private float angerCooldown = 1.5f;

    [Tooltip("Seconds the player gets per order at dice level 1.")]
    [SerializeField] private float maxPatienceSeconds = 120f;

    [Tooltip("Seconds the player gets per order at dice level 21.")]
    [SerializeField] private float minPatienceSeconds = 40f;

    [Header("Feedback (optional)")]
    [SerializeField] private Color calmColor = Color.white;
    [SerializeField] private Color angryColor = Color.red;
    [SerializeField] private AudioSource voice;
    [SerializeField] private AudioClip angryClip;
    [SerializeField] private AudioClip happyClip;
    [SerializeField] private AudioClip jumpscareClip;
    [SerializeField] private Vector2 pitchRange = new Vector2(0.9f, 1.1f);

    [Header("Jumpscare")]
    [Tooltip("How far in front of the player's camera KeyKey appears when it jumpscares.")]
    [SerializeField] private float jumpscareDistance = 1.2f;

    // ---------- events ----------
    public event Action<RecipeData[]> OrderStarted;
    public event Action<int> StepCompleted;            // index of the step just cooked
    public event Action OrderCompleted;
    public event Action<int, int> AngerChanged;        // (anger, max anger)
    public event Action<string> Complained;            // why KeyKey got angry (for UI / debug)

    // ---------- state ----------
    public override AnimatronicId Id
    {
        get { return AnimatronicId.KeyKey; }
    }

    public bool HasOrder { get; private set; }
    public int CurrentStep { get; private set; }
    public int Anger { get; private set; }
    public float PatienceLeft { get; private set; }

    public int MaxAnger
    {
        get { return maxAnger; }
    }

    public RecipeData[] OrderSteps
    {
        get { return orderSteps; }
    }

    // patience for one order, from the dice level (higher level = less time)
    public float PatienceSeconds
    {
        get
        {
            float t = Mathf.Clamp01((dice.Level - 1) / (float)(MaxDiceLevel - 1));
            return Mathf.Lerp(maxPatienceSeconds, minPatienceSeconds, t);
        }
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private AnimatronicDice dice;
    private FoodInteractablesScript[] stations;
    private Renderer[] renderers;
    private MaterialPropertyBlock colorBlock;
    private float angerCooldownTimer;
    private float nextOrderTimer = -1f;   // < 0 = no new order waiting

    // ---------- Unity ----------

    protected override void Awake()
    {
        base.Awake();
        dice = GetComponent<AnimatronicDice>();
        renderers = GetComponentsInChildren<Renderer>();
        colorBlock = new MaterialPropertyBlock();
        stations = FindObjectsByType<FoodInteractablesScript>();

        if (orderSteps == null || orderSteps.Length == 0)
            Debug.LogError(name + ": Order Steps is empty, KeyKey has nothing to order.", this);
        if (stations.Length == 0)
            Debug.LogWarning(name + ": no cooking stations (FoodInteractablesScript) in this scene.", this);
    }

    private void OnEnable()
    {
        foreach (FoodInteractablesScript station in stations)
        {
            station.Cooked += HandleCooked;
            station.Rejected += HandleRejected;
        }
        NightObjective.StageChanged += HandleStageChanged;
    }

    private void OnDisable()
    {
        foreach (FoodInteractablesScript station in stations)
        {
            if (station == null) continue;
            station.Cooked -= HandleCooked;
            station.Rejected -= HandleRejected;
        }
        NightObjective.StageChanged -= HandleStageChanged;
    }

    protected override void Start()
    {
        if (editorTestStartAtCook && Application.isEditor && NightObjective.Stage < ObjectiveStage.Cook)
            NightObjective.ForceStage(ObjectiveStage.Cook);

        base.Start();
        ApplyAngerColor();
    }

    // ---------- AnimatronicBase hooks ----------

    protected override void OnActivated()
    {
        dice.Log("activated, waiting to order");
        TryStartOrder();
    }

    protected override void OnReset()
    {
        HasOrder = false;
        CurrentStep = 0;
        Anger = 0;
        PatienceLeft = 0f;
        angerCooldownTimer = 0f;
        nextOrderTimer = -1f;
        SetCollidersEnabled(true);
        ApplyAngerColor();
        AngerChanged?.Invoke(Anger, maxAnger);
    }

    // KeyKey never jumpscares just by touching the player, only from anger
    protected override bool CanJumpscare()
    {
        return false;
    }

    protected override void Tick()
    {
        if (angerCooldownTimer > 0f) angerCooldownTimer -= Time.deltaTime;

        // waiting to place the next order
        if (nextOrderTimer >= 0f)
        {
            nextOrderTimer -= Time.deltaTime;
            if (nextOrderTimer < 0f) TryStartOrder();
            return;
        }

        if (!HasOrder || !dice.AttackAllowed) return;

        PatienceLeft -= Time.deltaTime;
        if (PatienceLeft <= 0f)
        {
            PatienceLeft = PatienceSeconds;      // give the player another round of time
            angerCooldownTimer = 0f;             // being too slow always counts
            AddAnger("too slow! Where is my " + DishName + "?");
        }
    }

    // ---------- order ----------

    private void TryStartOrder()
    {
        if (!IsActive || HasJumpscared || HasOrder) return;
        if (orderSteps == null || orderSteps.Length == 0) return;
        if (onlyDuringCookObjective && NightObjective.Stage != ObjectiveStage.Cook) return;

        HasOrder = true;
        CurrentStep = 0;
        PatienceLeft = PatienceSeconds;
        nextOrderTimer = -1f;

        dice.Log("ORDER: " + DishName + " in " + PatienceLeft.ToString("F0") + "s. Follow the recipe!");
        OrderStarted?.Invoke(orderSteps);
    }

    private void HandleStageChanged(ObjectiveStage stage)
    {
        if (!onlyDuringCookObjective) return;

        if (stage == ObjectiveStage.Cook) TryStartOrder();
        else if (HasOrder) CancelOrder();   // objective moved on (or night reset): no more complaining
    }

    private void CancelOrder()
    {
        HasOrder = false;
        nextOrderTimer = -1f;
        dice.Log("order cancelled");
    }

    private void HandleCooked(RecipeData recipe)
    {
        if (!CanReact()) return;

        if (recipe == orderSteps[CurrentStep])
        {
            dice.Log("step " + (CurrentStep + 1) + "/" + orderSteps.Length + " done: " + recipe.name);
            StepCompleted?.Invoke(CurrentStep);
            CurrentStep++;

            if (CurrentStep >= orderSteps.Length) CompleteOrder();
            return;
        }

        AddAnger("that is not the recipe! I wanted " + orderSteps[CurrentStep].name + ", not " + recipe.name);
    }

    private void HandleRejected(FoodData food)
    {
        if (!CanReact()) return;

        string foodName = food != null ? food.foodName : "that";
        AddAnger("wrong! " + foodName + " does not go there. Follow the recipe!");
    }

    private void CompleteOrder()
    {
        HasOrder = false;
        dice.Log("order complete, KeyKey is happy");
        PlayVoice(happyClip);
        OrderCompleted?.Invoke();

        // KeyKey's order is the night's Cook mission
        if (onlyDuringCookObjective) NightObjective.Complete(ObjectiveStage.Cook);

        if (repeatOrders) nextOrderTimer = nextOrderDelay;
    }

    // only react while there is an order and the night lets KeyKey attack
    private bool CanReact()
    {
        return IsActive && !HasJumpscared && HasOrder && dice.AttackAllowed;
    }

    // ---------- anger ----------

    private void AddAnger(string reason)
    {
        if (angerCooldownTimer > 0f) return;
        angerCooldownTimer = angerCooldown;

        Anger = Mathf.Min(Anger + 1, maxAnger);
        dice.Log("ANGER " + Anger + "/" + maxAnger + ": " + reason);

        ApplyAngerColor();
        Complained?.Invoke(reason);
        AngerChanged?.Invoke(Anger, maxAnger);

        if (Anger >= maxAnger) Jumpscare();
        else PlayVoice(angryClip);
    }

    private void Jumpscare()
    {
        HasOrder = false;
        dice.Log("JUMPSCARE! KeyKey is too angry.");

        // appear right in front of the player's face
        Camera cam = Camera.main;
        if (cam != null)
        {
            SetCollidersEnabled(false);   // do not push the player away
            Vector3 camPos = cam.transform.position;
            transform.position = camPos + cam.transform.forward * jumpscareDistance - Vector3.up * 0.5f;
            Vector3 look = camPos - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(look);
        }

        PlayVoice(jumpscareClip);
        TriggerJumpscare();
    }

    // ---------- helpers ----------

    private string DishName
    {
        get
        {
            RecipeData last = orderSteps[orderSteps.Length - 1];
            return last != null && last.outputFood != null ? last.outputFood.foodName : "food";
        }
    }

    private void ApplyAngerColor()
    {
        if (renderers == null) return;

        Color color = Color.Lerp(calmColor, angryColor, maxAnger > 0 ? Anger / (float)maxAnger : 0f);
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(colorBlock);
            colorBlock.SetColor(BaseColorId, color);   // URP Lit
            colorBlock.SetColor(ColorId, color);       // Built-in / Unlit
            r.SetPropertyBlock(colorBlock);
        }
    }

    private void PlayVoice(AudioClip clip)
    {
        if (voice == null || clip == null) return;
        voice.pitch = UnityEngine.Random.Range(pitchRange.x, pitchRange.y);
        voice.PlayOneShot(clip);
    }

    private void SetCollidersEnabled(bool enabled)
    {
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = enabled;
    }
}
