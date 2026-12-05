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
//    - the fryer BURNS the food (a recipe with Is Burnt, e.g. Overcook Chicken).
//    Every time, KeyKey repeats the tip for the current step.
//    Turning the fryer on WITHOUT OIL -> anger goes straight to max.
//    The fryer only checks oil and burning: frying the wrong food there does not make KeyKey angry.
// 3. Anger reaches Max Anger (3) -> KeyKey starts WALKING to the player (NavMeshAgent).
//    When it reaches the player -> jumpscare (NightManager fails the night).
// 4. Every step cooked in order -> KeyKey is happy and the Cook objective is done.
// 5. Waiting too long: no step finished for Idle Seconds -> anger +1 (then the wait starts again).
//    Every finished step resets the wait. The dice level sets the wait:
//    level 1 = Max Idle Seconds, level 21 = Min Idle Seconds. Level 0 = KeyKey is off and hidden.
// 6. The whole order must be done BEFORE 6 AM:
//    still not done Deadline Seconds before 6 AM -> KeyKey jumpscares (the night fails).
//
// KeyKey only gets angry while NightManager allows it to attack (AttackAllowed).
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

    [Header("Punish")]
    [Tooltip("Unticked (for now) = mistakes, waiting too long and the 6 AM deadline only write a Debug.Log. "
             + "KeyKey does not get angry, does not chase and does not jumpscare.")]
    [SerializeField] private bool punishEnabled = false;

    [Header("Anger")]
    [Min(1)]
    [SerializeField] private int maxAnger = 3;

    [Tooltip("Seconds after getting angry in which KeyKey cannot get angry again (so one mistake = one anger).")]
    [SerializeField] private float angerCooldown = 1.5f;

    [Tooltip("Seconds the player may go without finishing the next step at dice level 1 before KeyKey gets angry (+1).")]
    [SerializeField] private float maxIdleSeconds = 90f;

    [Tooltip("Same, at dice level 21 (higher level = less waiting).")]
    [SerializeField] private float minIdleSeconds = 30f;

    [Header("Deadline (6 AM)")]
    [Tooltip("Real seconds before 6 AM at which an unfinished order fails the night (KeyKey jumpscares). "
             + "Must be > 0, because at 6 AM itself every animatronic is stopped.")]
    [Min(0.1f)]
    [SerializeField] private float deadlineSecondsBefore6AM = 1f;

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
    public string CurrentTip { get; private set; }

    // seconds left before KeyKey gets angry for waiting too long on the current step
    public float IdleLeft { get; private set; }

    // how long KeyKey waits for the next step, from the dice level (higher level = less time)
    public float IdleSeconds
    {
        get
        {
            float t = Mathf.Clamp01((dice.Level - 1) / (float)(MaxDiceLevel - 1));
            return Mathf.Lerp(maxIdleSeconds, minIdleSeconds, t);
        }
    }

    // real seconds left to finish the order (until the deadline just before 6 AM); before the shift = full night
    public float TimeLeft
    {
        get
        {
            float total = NightClock.NightLengthSeconds - deadlineSecondsBefore6AM;
            return Mathf.Max(0f, total - (NightClock.IsStarted ? NightClock.ElapsedSeconds : 0f));
        }
    }

    public int MaxAnger
    {
        get { return maxAnger; }
    }

    public RecipeData[] OrderSteps
    {
        get { return orderSteps; }
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private AnimatronicDice dice;
    private FoodInteractablesScript[] stations;
    private FryerScript[] fryers;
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
        fryers = FindObjectsByType<FryerScript>();

        if (orderSteps == null || orderSteps.Length == 0)
            Debug.LogError(name + ": Order Steps is empty, KeyKey has nothing to order.", this);
        if (stations.Length == 0 && fryers.Length == 0)
            Debug.LogWarning(name + ": no cooking stations (FoodInteractablesScript / FryerScript) in this scene.", this);
    }

    private void OnEnable()
    {
        foreach (FoodInteractablesScript station in stations)
        {
            station.Cooked += HandleCooked;
            station.Rejected += HandleRejected;
        }
        foreach (FryerScript fryer in fryers)
        {
            fryer.Cooked += HandleFryerCooked;
            fryer.Burnt += HandleBurnt;
            fryer.DryFired += HandleDryFired;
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
        foreach (FryerScript fryer in fryers)
        {
            if (fryer == null) continue;
            fryer.Cooked -= HandleFryerCooked;
            fryer.Burnt -= HandleBurnt;
            fryer.DryFired -= HandleDryFired;
        }
        NightObjective.StageChanged -= HandleStageChanged;
    }

    protected override void Start()
    {
        if (editorTestStartAtCook && Application.isEditor && NightObjective.IsBefore(NightObjective.Stage, ObjectiveStage.Cook))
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
        CurrentTip = null;
        IdleLeft = 0f;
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

        if (!HasOrder) return;

        // the order must be done before 6 AM (checked even when attacks are paused by the schedule)
        if (NightClock.IsStarted && TimeLeft <= 0f)
        {
            MissDeadline();
            return;
        }

        if (!dice.CanAct) return;

        // remind the player what to do
        if (tipRepeatSeconds > 0f)
        {
            tipTimer -= Time.deltaTime;
            if (tipTimer <= 0f) GiveTip();
        }

        // waited too long without finishing the next step
        IdleLeft -= Time.deltaTime;
        if (IdleLeft <= 0f)
        {
            IdleLeft = IdleSeconds;        // the waiting starts again
            angerCooldownTimer = 0f;       // waiting too long always counts
            AddAnger("What are you waiting for? Do the next step!");
        }
    }

    // 6 AM is almost here and the dish is still not done -> the night fails
    private void MissDeadline()
    {
        HasOrder = false;
        CurrentTip = null;

        if (!punishEnabled)
        {
            Debug.Log("[KeyKey] (punish off) DEADLINE missed: the order was not done before 6 AM.", this);
            return;
        }

        dice.Log("DEADLINE! The order was not done before 6 AM.");
        Complained?.Invoke("It is almost 6 AM and there is still no " + DishName + "!");

        StopMovement();
        FacePlayer(true);
        PlayVoice(jumpscareClip);
        TriggerJumpscare();
    }

    // ---------- order ----------

    private void TryStartOrder()
    {
        if (!IsActive || HasJumpscared || HasOrder || IsChasing) return;
        if (orderSteps == null || orderSteps.Length == 0) return;
        if (onlyDuringCookObjective && NightObjective.Stage != ObjectiveStage.Cook) return;

        HasOrder = true;
        CurrentStep = 0;
        IdleLeft = IdleSeconds;
        nextOrderTimer = -1f;

        dice.Log("ORDER: " + DishName + ", must be done before 6 AM");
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
            IdleLeft = IdleSeconds;     // progress made: the waiting starts again

            if (CurrentStep >= orderSteps.Length) CompleteOrder();
            else GiveTip();     // tell the player the next step
            return;
        }

        AddAnger("That is not the recipe! I wanted " + orderSteps[CurrentStep].name + ", not " + recipe.name + ".");
    }

    // the fryer only checks oil and burning: frying the next step moves the order on, anything else is ignored
    private void HandleFryerCooked(RecipeData recipe)
    {
        if (!CanReact()) return;
        if (recipe == orderSteps[CurrentStep]) HandleCooked(recipe);
    }

    private void HandleBurnt(RecipeData recipe)
    {
        if (!CanReact()) return;

        string foodName = recipe != null && recipe.inputFood != null ? recipe.inputFood.foodName : "food";
        AddAnger("You burnt the " + foodName + "!");
    }

    // fryer turned on with no oil -> anger straight to max (KeyKey chases the player)
    private void HandleDryFired()
    {
        if (!IsActive || HasJumpscared || IsChasing || !dice.CanAct) return;

        angerCooldownTimer = 0f;
        if (punishEnabled) Anger = maxAnger - 1;   // AddAnger adds the last point and starts the chase
        AddAnger("No oil in the fryer?! You will burn my kitchen down!");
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
        return IsActive && !HasJumpscared && !IsChasing && HasOrder && dice.CanAct;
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

        string input = "the " + FoodName(recipe.inputFood);

        FryerScript fryer = FryerFor(recipe);
        if (fryer != null)
        {
            string fryerName = "the " + fryer.DisplayName;
            if (!fryer.HasOil) return "Pour the oil into " + fryerName + " FIRST, then turn it on and put " + input + " in.";
            if (!fryer.IsOn) return "Turn on " + fryerName + " and put " + input + " in. Do not burn it!";
            return "Put " + input + " in " + fryerName + ". Take it out before it burns!";
        }

        string station = "the " + StationNameFor(recipe);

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

    private FryerScript FryerFor(RecipeData recipe)
    {
        foreach (FryerScript f in fryers)
        {
            if (f != null && f.CanCook(recipe)) return f;
        }
        return null;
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

        // punish shelved for now: only log the mistake and repeat the tip
        if (!punishEnabled)
        {
            Debug.Log("[KeyKey] (punish off) MISTAKE: " + reason, this);
            Complained?.Invoke(reason);
            GiveTip();
            return;
        }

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
