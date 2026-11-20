using System;
using System.Text;
using UnityEngine;

// summary
// KeyKey (Kitchen animatronic) - the chef who teaches the player the recipe.
//
// KeyKey does NOT move while it is calm. It stands in the kitchen, turns to face the player
// and gives TIPS on how to follow the recipe, step by step
// ("Put the Flour in the Bowl, then add the Raw Chicken").
//
// 1. When the Cook objective starts (or when KeyKey is activated during it), KeyKey gives an ORDER:
//    a list of recipe steps the player must cook IN THIS ORDER (e.g. Batter Chicken -> Cook Chicken).
// 2. KeyKey gets ANGRY (+1) when the player does not follow the recipe:
//    - a cooking station rejects the food (wrong ingredient, missing / wrong seasoning),
//    - a station cooks a recipe that is not the next step,
//    - the player is too slow (Patience runs out; the timer then starts again).
//    Every time, KeyKey repeats the tip for the current step.
// 3. Anger reaches Max Anger (3) -> KeyKey starts WALKING to the player (NavMeshAgent).
//    When it reaches the player -> jumpscare (NightManager fails the night).
// 4. Every step cooked in order -> KeyKey is happy and the Cook objective is done.
//
// The dice level (AnimatronicDice, set by AnimatronicLevelManager / custom night) controls the patience:
// level 1 = slowest (Max Patience), level 21 = fastest (Min Patience). Level 0 = KeyKey is off and hidden.
// KeyKey only gets angry while NightManager allows it to attack (AttackAllowed), so it stops at 6 AM.
//
// Without a NavMeshAgent KeyKey still chases, it just slides straight to the player.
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

    [Header("Tips")]
    [Tooltip("KeyKey repeats the tip for the current step every X seconds (0 = only when the step changes).")]
    [SerializeField] private float tipRepeatSeconds = 20f;

    [Tooltip("How fast KeyKey turns to face the player while it is calm.")]
    [SerializeField] private float facePlayerSpeed = 3f;

    [Header("Anger")]
    [Min(1)]
    [SerializeField] private int maxAnger = 3;

    [Tooltip("Seconds after getting angry in which KeyKey cannot get angry again (so one mistake = one anger).")]
    [SerializeField] private float angerCooldown = 1.5f;

    [Tooltip("Seconds the player gets per order at dice level 1.")]
    [SerializeField] private float maxPatienceSeconds = 120f;

    [Tooltip("Seconds the player gets per order at dice level 21.")]
    [SerializeField] private float minPatienceSeconds = 40f;

    [Header("Chase (anger is full)")]
    [SerializeField] private float chaseSpeed = 4.5f;
    [Tooltip("KeyKey jumpscares when it gets this close to the player (ignores height).")]
    [SerializeField] private float catchDistance = 1.5f;
    [SerializeField] private float repathInterval = 0.2f;

    [Header("Feedback (optional)")]
    [SerializeField] private Color calmColor = Color.white;
    [SerializeField] private Color angryColor = Color.red;
    [SerializeField] private AudioSource voice;
    [SerializeField] private AudioClip tipClip;
    [SerializeField] private AudioClip angryClip;
    [SerializeField] private AudioClip happyClip;
    [SerializeField] private AudioClip chaseClip;
    [SerializeField] private AudioClip jumpscareClip;
    [SerializeField] private Vector2 pitchRange = new Vector2(0.9f, 1.1f);

    // ---------- events ----------
    public event Action<RecipeData[]> OrderStarted;
    public event Action<int> StepCompleted;            // index of the step just cooked
    public event Action OrderCompleted;
    public event Action<int, int> AngerChanged;        // (anger, max anger)
    public event Action<string> Complained;            // why KeyKey got angry
    public event Action<string> TipGiven;              // how to do the current step
    public event Action ChaseStarted;                  // anger is full, KeyKey walks to the player

    // ---------- state ----------
    public override AnimatronicId Id
    {
        get { return AnimatronicId.KeyKey; }
    }

    public bool HasOrder { get; private set; }
    public bool IsChasing { get; private set; }
    public int CurrentStep { get; private set; }
    public int Anger { get; private set; }
    public float PatienceLeft { get; private set; }
    public string CurrentTip { get; private set; }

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
    private float tipTimer;
    private float repathTimer;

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
        StopMovement();     // KeyKey stands still until its anger is full
        dice.Log("activated, waiting to give the order");
        TryStartOrder();
    }

    protected override void OnReset()
    {
        HasOrder = false;
        IsChasing = false;
        CurrentStep = 0;
        Anger = 0;
        PatienceLeft = 0f;
        CurrentTip = null;
        angerCooldownTimer = 0f;
        nextOrderTimer = -1f;
        ApplyAngerColor();
        AngerChanged?.Invoke(Anger, maxAnger);
    }

    // touching the player does nothing; only the chase can jumpscare
    protected override bool CanJumpscare()
    {
        return false;
    }

    protected override void Tick()
    {
        if (IsChasing)
        {
            UpdateChase();
            return;
        }

        FacePlayer();

        if (angerCooldownTimer > 0f) angerCooldownTimer -= Time.deltaTime;

        // waiting to give the next order
        if (nextOrderTimer >= 0f)
        {
            nextOrderTimer -= Time.deltaTime;
            if (nextOrderTimer < 0f) TryStartOrder();
            return;
        }

        if (!HasOrder || !dice.AttackAllowed) return;

        // remind the player what to do
        if (tipRepeatSeconds > 0f)
        {
            tipTimer -= Time.deltaTime;
            if (tipTimer <= 0f) GiveTip();
        }

        PatienceLeft -= Time.deltaTime;
        if (PatienceLeft <= 0f)
        {
            PatienceLeft = PatienceSeconds;      // give the player another round of time
            angerCooldownTimer = 0f;             // being too slow always counts
            AddAnger("Too slow! Where is my " + DishName + "?");
        }
    }

    // ---------- order ----------

    private void TryStartOrder()
    {
        if (!IsActive || HasJumpscared || HasOrder || IsChasing) return;
        if (orderSteps == null || orderSteps.Length == 0) return;
        if (onlyDuringCookObjective && NightObjective.Stage != ObjectiveStage.Cook) return;

        HasOrder = true;
        CurrentStep = 0;
        PatienceLeft = PatienceSeconds;
        nextOrderTimer = -1f;

        dice.Log("ORDER: " + DishName + " in " + PatienceLeft.ToString("F0") + "s");
        OrderStarted?.Invoke(orderSteps);
        GiveTip();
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
            else GiveTip();     // tell the player the next step
            return;
        }

        AddAnger("That is not the recipe! I wanted " + orderSteps[CurrentStep].name + ", not " + recipe.name + ".");
    }

    private void HandleRejected(FoodData food)
    {
        if (!CanReact()) return;

        string foodName = food != null ? food.foodName : "That";
        AddAnger(foodName + " does not go there!");
    }

    private void CompleteOrder()
    {
        HasOrder = false;
        CurrentTip = null;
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
        return IsActive && !HasJumpscared && !IsChasing && HasOrder && dice.AttackAllowed;
    }

    // ---------- tips ----------

    private void GiveTip()
    {
        tipTimer = tipRepeatSeconds;
        if (!HasOrder || CurrentStep >= orderSteps.Length) return;

        CurrentTip = BuildTip(orderSteps[CurrentStep]);
        dice.Log("TIP: " + CurrentTip);
        PlayVoice(tipClip);
        TipGiven?.Invoke(CurrentTip);
    }

    // "Put the Flour in the Bowl first, then add the Raw Chicken."
    // "Put the Battered Chicken on the Grill."
    private string BuildTip(RecipeData recipe)
    {
        if (recipe == null) return "";

        string station = "the " + StationNameFor(recipe);
        string input = "the " + FoodName(recipe.inputFood);

        if (recipe.requiredSeasonings == null || recipe.requiredSeasonings.Count == 0)
            return "Put " + input + " on " + station + ".";

        StringBuilder sb = new StringBuilder("Put ");
        for (int i = 0; i < recipe.requiredSeasonings.Count; i++)
        {
            if (i > 0) sb.Append(i == recipe.requiredSeasonings.Count - 1 ? " and " : ", ");
            sb.Append("the ").Append(FoodName(recipe.requiredSeasonings[i]));
        }
        sb.Append(" in ").Append(station).Append(" first, then add ").Append(input).Append('.');
        return sb.ToString();
    }

    private string StationNameFor(RecipeData recipe)
    {
        foreach (FoodInteractablesScript s in stations)
        {
            if (s != null && s.CanCook(recipe)) return s.DisplayName;
        }
        return "station";
    }

    private static string FoodName(FoodData food)
    {
        return food != null && !string.IsNullOrEmpty(food.foodName) ? food.foodName : "food";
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

        if (Anger >= maxAnger)
        {
            StartChase();
            return;
        }

        PlayVoice(angryClip);
        GiveTip();      // tell the player again how to do it properly
    }

    // ---------- chase ----------

    private void StartChase()
    {
        HasOrder = false;
        IsChasing = true;
        CurrentTip = null;
        repathTimer = 0f;
        dice.Log("ANGER FULL! KeyKey is coming for the player.");

        if (Agent != null) Agent.speed = chaseSpeed;
        StartMovement();
        PlayVoice(chaseClip);
        ChaseStarted?.Invoke();
    }

    private void UpdateChase()
    {
        Vector3 target = Player.position;

        if (Agent != null && Agent.isOnNavMesh)
        {
            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                Agent.SetDestination(target);
            }
        }
        else
        {
            // no NavMesh: walk straight to the player
            Vector3 flat = new Vector3(target.x, transform.position.y, target.z);
            transform.position = Vector3.MoveTowards(transform.position, flat, chaseSpeed * Time.deltaTime);
            FacePlayer();
        }

        Vector3 offset = target - transform.position;
        offset.y = 0f;
        if (offset.magnitude <= catchDistance) CatchPlayer();
    }

    private void CatchPlayer()
    {
        IsChasing = false;
        StopMovement();
        if (Agent != null && Agent.isOnNavMesh) Agent.velocity = Vector3.zero;

        FacePlayer(true);
        dice.Log("JUMPSCARE! KeyKey caught the player.");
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

    // turn (only around Y) to look at the player
    private void FacePlayer(bool instant = false)
    {
        Vector3 look = Player.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude < 0.001f) return;

        Quaternion target = Quaternion.LookRotation(look);
        transform.rotation = instant
            ? target
            : Quaternion.Slerp(transform.rotation, target, facePlayerSpeed * Time.deltaTime);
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
}
