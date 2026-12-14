using System;
using System.Text;
using UnityEngine;

// summary
// KeyKey (Kitchen animatronic) - the chef who teaches the player the recipe.
//
// KeyKey does NOT move or turn while it is calm. It stands in the kitchen where it was placed
// and gives TIPS on how to follow the recipe, step by step
// ("Put the Flour in the Bowl, then add the Raw Chicken").
//
// 1. When the Cook objective starts (or when KeyKey is activated during it), KeyKey gives an ORDER:
//    the dishes of tonight's Night Menu (KeyKeySettings > Night Menu, different every night).
//    Each dish is a list of recipe steps the player must cook IN THIS ORDER (e.g. Batter Chicken -> Cook Chicken).
//    With several dishes (Night 5) KeyKey asks for the next dish once the last one is picked up.
// 2. KeyKey gets ANGRY (+1) when the player does not follow the recipe:
//    - a cooking station rejects the food (wrong ingredient, missing / wrong seasoning),
//    - a station cooks a recipe that is not the next step,
//    - a seasoning goes in the bowl that the recipe does not need (or too much of it),
//    - the knife cuts a later step too early (cuts not in the order are ignored),
//    - the fryer or a station BURNS the food (a recipe with Is Burnt, e.g. Overcook Chicken).
//    Every time, KeyKey repeats the tip for the current step.
//    Turning the fryer on WITHOUT OIL -> anger goes straight to max.
//    Throwing unbattered / invalid food into the fryer also makes KeyKey angry (+1).
// 3. Anger reaches Max Anger (3) -> KeyKey WALKS at the player (fast walk animation + Chase Speed, no teleport)
//    and jumpscares the moment it reaches them, no delay (NightManager fails the night).
// 4. Every step cooked in order -> KeyKey is happy and the Cook objective is done.
// 5. Waiting too long: no step finished for Idle Seconds -> anger +1 (then the wait starts again).
//    Every finished step resets the wait. The wait depends on the night (KeyKeySettings > Idle Seconds Per Night):
//    later nights = less waiting. KeyKey does NOT use the dice: what it orders and how strict it is
//    both come from the current night only.
// 0. Before the Cook objective (the chicken is not fetched yet) KeyKey gives NO order:
//    it keeps reminding the player to go to the FreezerRoom first (Fetch Food Reminder).
// 6. The whole order must be done BEFORE 6 AM:
//    still not done Deadline Seconds before 6 AM -> KeyKey walks at the player (like full anger)
//    and jumpscares when it reaches them (the night fails). NightManager does not end the night meanwhile.
//
// KeyKey only gets angry while the NightManager in the scene is running (not after 6 AM or after a jumpscare).
//
// Without a NavMesh KeyKey slides straight at the player instead of following a path.
//
// Animator (Assets/Animation/KeyKey/KeyKeyAnimController, set up by Tools > Animatronic > Setup KeyKey Animations):
// - Idle state = "idle monke" (default), Walk state = "monke walk" (speed = WalkSpeed parameter),
//   Jumpscare state = "monke js2"; the jumpscare camera is "camera1", moved by "camera monke".
// - The monke model faces -X, so its "Model" child is turned 90 degrees: KeyKey's blue Z axis = where the monkey looks.
//
// Other scripts (KeyKeyDialogue = voice + subtitles, sounds, particles) listen to the events below; KeyKey does not know about them.
public class KeyKeyAnimatronic : AnimatronicBase
{
    [Header("KeyKey")]
    [Tooltip("KeyKey's order, anger, deadline, chase numbers and voice clips (Create > Game > Animatronic > KeyKey Settings).")]
    [SerializeField] private KeyKeySettings settings;

    [Tooltip("Scene object that plays KeyKey's voice clips (optional).")]
    [SerializeField] private AudioSource voice;

    [Tooltip("The eye mesh(es) that turn black as KeyKey gets angry (Settings > Calm / Angry Color). " +
             "Only these change colour, the rest of the body keeps its own. Empty = the child named Eye Object Name.")]
    [SerializeField] private Renderer[] eyeRenderers;

    [Tooltip("Used when Eye Renderers is empty: the child mesh with this name is KeyKey's eyes.")]
    [SerializeField] private string eyeObjectName = "pSphere7";

    [Tooltip("Editor only: when pressing Play in this scene, jump the night objective to Cook so KeyKey orders right away.")]
    [SerializeField] private bool editorTestStartAtCook = false;

    [Tooltip("Print KeyKey's order, anger and tips to the Console.")]
    [SerializeField] private bool showDebugLog = true;

    // ---------- events ----------
    public event Action<RecipeData[]> OrderStarted;
    public event Action<int> StepCompleted;            // index of the step just cooked (in the current dish)
    public event Action<FoodData, FoodData> DishServed; // (dish just finished, next dish) when the order has more dishes
    public event Action OrderCompleted;
    public event Action<int, int> AngerChanged;        // (anger, max anger)
    public event Action<string> Complained;            // why KeyKey got angry
    public event Action<string> TipGiven;              // how to do the current step
    public event Action ChaseStarted;                  // anger is full, KeyKey starts walking at the player

    // ---------- state ----------
    public bool HasOrder { get; private set; }
    public bool WaitingForPickup { get; private set; }
    public bool IsChasing { get; private set; }       // walking at the player, jumpscares when it reaches them
    public int CurrentStep { get; private set; }      // step in the current dish
    public int CurrentDish { get; private set; }      // dish in tonight's order
    public int Anger { get; private set; }
    public string CurrentTip { get; private set; }

    // seconds left before KeyKey gets angry for waiting too long on the current step
    public float IdleLeft { get; private set; }

    // how long KeyKey waits for the next step tonight (later nights = less time)
    public float IdleSeconds
    {
        get { return settings.IdleSecondsForNight(GameProgress.CurrentNight); }
    }

    // real seconds left to finish the order (until the deadline just before 6 AM); before the shift = full night
    public float TimeLeft
    {
        get
        {
            float total = NightClock.NightLengthSeconds - settings.DeadlineSecondsBefore6AM;
            return Mathf.Max(0f, total - (NightClock.IsStarted ? NightClock.ElapsedSeconds : 0f));
        }
    }

    public int MaxAnger
    {
        get { return settings.MaxAnger; }
    }

    // the steps of the dish KeyKey wants right now
    public RecipeData[] OrderSteps
    {
        get { return Steps; }
    }

    // every dish of tonight's order, e.g. "2 Fried Chicken Drumstick, Fried Fries and Fried Onion"
    public string OrderDishNames
    {
        get
        {
            var finals = new System.Collections.Generic.List<FoodData>();
            foreach (NightMenu.Dish d in Dishes) finals.Add(NightMenu.FinalFood(d));
            return NightMenu.JoinCounted(finals, "food");
        }
    }

    // the one dish tonight's order is made of (e.g. 1 or 2 Fried Banana), null when it mixes different dishes.
    // KeyKeyDialogue uses it to pick a recorded line that names the dish.
    public FoodData SingleDishFood
    {
        get
        {
            FoodData only = null;
            foreach (NightMenu.Dish d in Dishes)
            {
                FoodData food = NightMenu.FinalFood(d);
                if (food == null) return null;
                if (only == null) only = food;
                else if (only != food) return null;
            }
            return only;
        }
    }

    // tonight's dishes (read again for every order, so a night set later, e.g. a test night, is used)
    private NightMenu.Dish[] dishes = Array.Empty<NightMenu.Dish>();
    private NightMenu.Dish[] Dishes
    {
        get { return dishes; }
    }

    private RecipeData[] Steps
    {
        get
        {
            if (dishes == null || CurrentDish < 0 || CurrentDish >= dishes.Length) return Array.Empty<RecipeData>();
            return dishes[CurrentDish].steps ?? Array.Empty<RecipeData>();
        }
    }

    private void LoadTonightsDishes()
    {
        dishes = settings.DishesForNight(GameProgress.CurrentNight);
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int WalkStateHash = Animator.StringToHash("Walk");
    private static readonly int WalkSpeedHash = Animator.StringToHash("WalkSpeed");
    private const float AnimFadeSeconds = 0.15f;
    private const float MinChaseSeconds = 0.3f;    // let the first path be worked out before "cannot get closer" counts
    private const float TouchMargin = 0.6f;         // roughly the player's own radius

    private FoodInteractablesScript[] stations;
    private FryerScript[] fryers;
    private KnifeScript[] knives;
    private Renderer[] renderers;
    private MaterialPropertyBlock colorBlock;
    private float angerCooldownTimer;
    private float nextOrderTimer = -1f;   // < 0 = no new order waiting
    private float tipTimer;
    private float reminderTimer;
    private float chaseTime;              // seconds since the chase started
    private float touchDistance;          // KeyKey's body radius + a bit: this close = it touches the player
    private NightManager nightManager;
    private PlayerCameraPointerScript playerPointer;

    // KeyKey may react (anger, tips, idle wait) only while this room's night is running.
    // No NightManager in the scene (test scene) = always allowed.
    private bool CanAct
    {
        get { return nightManager == null || nightManager.IsRunning; }
    }

    private void Log(string message)
    {
        if (showDebugLog) Debug.Log("[" + name + "] " + message);
    }

    // ---------- Unity ----------

    protected override void Awake()
    {
        base.Awake();
        if (!RequireSettings(settings, "KeyKey Settings")) return;
        if (Agent != null) Agent.updateRotation = false;   // KeyKey turns itself (along its path, FacePlayer at the jumpscare)

        // KeyKey's collider is solid and the player uses a CharacterController, so Unity never reports
        // a collision between them: "touching" is measured as a distance instead
        Collider body = GetComponent<Collider>();
        touchDistance = (body != null ? Mathf.Max(body.bounds.extents.x, body.bounds.extents.z) : 0f) + TouchMargin;
        renderers = FindEyeRenderers();
        colorBlock = new MaterialPropertyBlock();
        stations = FindObjectsByType<FoodInteractablesScript>();
        fryers = FindObjectsByType<FryerScript>();
        knives = FindObjectsByType<KnifeScript>();
        nightManager = FindAnyObjectByType<NightManager>();
        playerPointer = Player != null ? Player.GetComponentInChildren<PlayerCameraPointerScript>(true) : null;
        if (playerPointer == null) playerPointer = FindAnyObjectByType<PlayerCameraPointerScript>();

        // KeyKey talks through KeyKeyDialogue (voice + subtitles). If the scene lost it, add one here
        // so the order, tips and complaints still show up as subtitles.
        if (FindAnyObjectByType<KeyKeyDialogue>(FindObjectsInactive.Include) == null)
            gameObject.AddComponent<KeyKeyDialogue>();

        LoadTonightsDishes();
        if (dishes.Length == 0)
            Debug.LogError(name + ": " + settings.name + " has no Night Menu dishes and no Order Steps, KeyKey has nothing to order.", this);
        if (stations.Length == 0 && fryers.Length == 0)
            Debug.LogWarning(name + ": no cooking stations (FoodInteractablesScript / FryerScript) in this scene.", this);
    }

    private void OnEnable()
    {
        foreach (FoodInteractablesScript station in stations)
        {
            station.Cooked += HandleCooked;
            station.Rejected += HandleRejected;
            station.Burnt += HandleBurnt;
            station.SeasoningAdded += HandleSeasoningAdded;
        }
        KnifeScript.AnyCut += HandleCut;
        FoodScript.DroppedOnFloor += HandleDroppedOnFloor;
        foreach (FryerScript fryer in fryers)
        {
            fryer.Cooked += HandleFryerCooked;
            fryer.Burnt += HandleBurnt;
            fryer.DryFired += HandleDryFired;
            fryer.Rejected += HandleRejected;
        }
        if (playerPointer != null) playerPointer.FoodPickedUp += HandleFoodPickedUp;
        NightObjective.StageChanged += HandleStageChanged;
    }

    private void OnDisable()
    {
        foreach (FoodInteractablesScript station in stations)
        {
            if (station == null) continue;
            station.Cooked -= HandleCooked;
            station.Rejected -= HandleRejected;
            station.Burnt -= HandleBurnt;
            station.SeasoningAdded -= HandleSeasoningAdded;
        }
        KnifeScript.AnyCut -= HandleCut;
        FoodScript.DroppedOnFloor -= HandleDroppedOnFloor;
        foreach (FryerScript fryer in fryers)
        {
            if (fryer == null) continue;
            fryer.Cooked -= HandleFryerCooked;
            fryer.Burnt -= HandleBurnt;
            fryer.DryFired -= HandleDryFired;
            fryer.Rejected -= HandleRejected;
        }
        if (playerPointer != null) playerPointer.FoodPickedUp -= HandleFoodPickedUp;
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
        Log("activated, waiting to give the order");
        reminderTimer = 0f;   // no order yet: remind the player to fetch the food right away
        TryStartOrder();
    }

    protected override void OnReset()
    {
        HasOrder = false;
        WaitingForPickup = false;
        IsChasing = false;
        CurrentStep = 0;
        CurrentDish = 0;
        Anger = 0;
        CurrentTip = null;
        IdleLeft = 0f;
        angerCooldownTimer = 0f;
        nextOrderTimer = -1f;
        reminderTimer = 0f;
        if (nightManager != null) nightManager.HoldNightEnd = false;
        ApplyAngerColor();
        AngerChanged?.Invoke(Anger, settings.MaxAnger);
    }

    // touching KeyKey only jumpscares while it is coming for the player
    protected override bool CanJumpscare()
    {
        return IsChasing;
    }

    // touched the player while chasing: same as reaching them
    protected override void OnPlayerContact()
    {
        CatchPlayer();
    }

    protected override void Tick()
    {
        if (IsChasing)
        {
            UpdateChase();
            return;
        }

        // calm: KeyKey stays as it was placed, it only turns to the player while walking at them
        if (angerCooldownTimer > 0f) angerCooldownTimer -= Time.deltaTime;

        // waiting to give the next order
        if (nextOrderTimer >= 0f)
        {
            nextOrderTimer -= Time.deltaTime;
            if (nextOrderTimer < 0f) TryStartOrder();
            return;
        }

        if (!HasOrder)
        {
            if (WaitingForFood) RemindToFetchFood();
            return;
        }

        // the order must be done before 6 AM (checked even when attacks are paused by the schedule)
        if (NightClock.IsStarted && TimeLeft <= 0f)
        {
            MissDeadline();
            return;
        }

        if (!CanAct) return;

        // remind the player what to do
        if (settings.TipRepeatSeconds > 0f)
        {
            tipTimer -= Time.deltaTime;
            if (tipTimer <= 0f) GiveTip();
        }

        // waited too long without finishing the next step (0 seconds tonight = no idle anger)
        if (IdleSeconds <= 0f) return;
        IdleLeft -= Time.deltaTime;
        if (IdleLeft <= 0f)
        {
            IdleLeft = IdleSeconds;        // the waiting starts again
            angerCooldownTimer = 0f;       // waiting too long always counts
            AddAnger("What are you waiting for? Do the next step!");
        }
    }

    // 6 AM is almost here and the dish is still not done -> KeyKey walks at the player and jumpscares
    private void MissDeadline()
    {
        HasOrder = false;
        WaitingForPickup = false;
        CurrentTip = null;

        if (!settings.PunishEnabled)
        {
            Debug.Log("[KeyKey] (punish off) DEADLINE missed: the order was not done before 6 AM.", this);
            return;
        }

        Log("DEADLINE! The order was not done before 6 AM, KeyKey comes for the player.");

        // the night must not end at 6 AM before KeyKey's jumpscare
        if (nightManager != null) nightManager.HoldNightEnd = true;

        Anger = settings.MaxAnger;
        ApplyAngerColor();
        AngerChanged?.Invoke(Anger, settings.MaxAnger);

        StartChase();
        Complained?.Invoke("It is 6 AM and there is still no " + DishName + "! YOU RUINED MY KITCHEN!");
    }

    // ---------- before the order: fetch the food ----------

    // the order only comes with the Cook objective; before that the chicken is still in the FreezerRoom
    private bool WaitingForFood
    {
        get { return settings.OnlyDuringCookObjective && NightObjective.IsBefore(NightObjective.Stage, ObjectiveStage.Cook); }
    }

    private void RemindToFetchFood()
    {
        if (string.IsNullOrEmpty(settings.FetchFoodReminder)) return;
        if (!FreezerNightGate.IsNeededTonight) return;   // nothing to fetch from the freezer tonight

        reminderTimer -= Time.deltaTime;
        if (reminderTimer > 0f) return;

        // 0 = say it once per visit
        reminderTimer = settings.TipRepeatSeconds > 0f ? settings.TipRepeatSeconds : float.MaxValue;

        LoadTonightsDishes();
        var raws = new System.Collections.Generic.List<FoodData>();
        foreach (NightMenu.Dish d in dishes) raws.Add(NightMenu.RawFood(d));
        string reminder = settings.FetchFoodReminder.Replace("{food}", NightMenu.JoinCounted(raws, "food"));
        Log("REMINDER: " + reminder);
        TipGiven?.Invoke(reminder);
    }

    // ---------- order ----------

    private void TryStartOrder()
    {
        if (!IsActive || HasJumpscared || HasOrder || IsChasing) return;
        if (settings.OnlyDuringCookObjective && NightObjective.Stage != ObjectiveStage.Cook) return;
        LoadTonightsDishes();
        if (dishes.Length == 0) return;

        HasOrder = true;
        WaitingForPickup = false;
        CurrentDish = 0;
        CurrentStep = 0;
        IdleLeft = IdleSeconds;
        nextOrderTimer = -1f;

        Log("ORDER (night " + GameProgress.CurrentNight + "): " + OrderDishNames + ", must be done before 6 AM");
        OrderStarted?.Invoke(Steps);
        GiveTip();
    }

    private void HandleStageChanged(ObjectiveStage stage)
    {
        if (!settings.OnlyDuringCookObjective) return;

        if (stage == ObjectiveStage.Cook) TryStartOrder();
        else if (HasOrder) CancelOrder();   // objective moved on (or night reset): no more complaining
    }

    private void CancelOrder()
    {
        HasOrder = false;
        WaitingForPickup = false;
        nextOrderTimer = -1f;
        Log("order cancelled");
    }

    private void HandleCooked(RecipeData recipe)
    {
        if (!CanReact() || WaitingForPickup || CurrentStep >= Steps.Length) return;

        if (recipe == Steps[CurrentStep])
        {
            Log("step " + (CurrentStep + 1) + "/" + Steps.Length + " done: " + recipe.name);
            StepCompleted?.Invoke(CurrentStep);
            CurrentStep++;
            IdleLeft = IdleSeconds;     // progress made: the waiting starts again

            if (CurrentStep >= Steps.Length)
            {
                if (playerPointer != null && TargetDish != null)
                {
                    WaitingForPickup = true;
                    Log("dish cooked, waiting for player to pick up " + DishName);
                    GiveTip();
                }
                else
                {
                    FinishDish();
                }
            }
            else
            {
                GiveTip();     // tell the player the next step
            }
            return;
        }

        AddAnger("That is not the recipe! I wanted " + Steps[CurrentStep].name + ", not " + recipe.name + ".");
    }

    private void HandleFoodPickedUp(FoodData pickedFood)
    {
        if (!CanReact() || !WaitingForPickup) return;
        if (pickedFood != null && pickedFood == TargetDish)
        {
            Log("player picked up " + DishName);
            FinishDish();
        }
    }

    // the fryer only checks oil and burning: frying the next step moves the order on, anything else is ignored
    private void HandleFryerCooked(RecipeData recipe)
    {
        if (!CanReact() || WaitingForPickup || CurrentStep >= Steps.Length) return;
        if (recipe == Steps[CurrentStep]) HandleCooked(recipe);
    }

    // knife cut: the next step moves the order on, a later step done too early makes KeyKey angry,
    // cuts that are not in the order at all are ignored (they may belong to another task)
    private void HandleCut(RecipeData recipe)
    {
        if (!CanReact() || WaitingForPickup || CurrentStep >= Steps.Length || recipe == null) return;

        if (recipe == Steps[CurrentStep])
        {
            HandleCooked(recipe);
            return;
        }

        if (Array.IndexOf(Steps, recipe) > CurrentStep)
            AddAnger("Not yet! First do " + Steps[CurrentStep].name + ".");
    }

    // a seasoning went into a station: it must be needed by the current step (or a later step on that station),
    // and not more of it than the recipe asks for
    private void HandleSeasoningAdded(FoodInteractablesScript station, FoodData seasoning)
    {
        if (!CanReact() || WaitingForPickup || station == null || seasoning == null) return;

        int inBowl = CountOf(station.Seasonings, seasoning);
        for (int i = CurrentStep; i < Steps.Length; i++)
        {
            RecipeData step = Steps[i];
            if (step == null || !station.CanCook(step)) continue;
            if (inBowl <= CountOf(step.requiredSeasonings, seasoning)) return;   // this seasoning is in the recipe
        }

        string seasoningName = FoodName(seasoning);
        if (inBowl > 1 && Array.Exists(Steps, s => s != null && CountOf(s.requiredSeasonings, seasoning) > 0))
            AddAnger("Too much " + seasoningName + "! Dump the " + station.DisplayName + " and start again.");
        else
            AddAnger(seasoningName + " is not in the recipe! Dump the " + station.DisplayName + ".");
    }

    private static int CountOf(System.Collections.Generic.IReadOnlyList<FoodData> list, FoodData food)
    {
        if (list == null) return 0;
        int count = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == food) count++;
        }
        return count;
    }

    private void HandleBurnt(RecipeData recipe)
    {
        // Still punish burning food in the fryer/station even after the order is done (until 6 AM / chase)
        if (!IsActive || HasJumpscared || IsChasing || !CanAct || WaitingForFood) return;

        if (WaitingForPickup && !HasUnburntTargetDishInScene())
        {
            WaitingForPickup = false;
            CurrentStep = 0;
            IdleLeft = IdleSeconds;
        }

        string foodName = recipe != null && recipe.inputFood != null ? recipe.inputFood.foodName : "food";
        AddAnger("You burnt the " + foodName + "!");
    }

    // fryer turned on with no oil -> anger straight to max (KeyKey comes for the player)
    private void HandleDryFired()
    {
        if (!IsActive || HasJumpscared || IsChasing || !CanAct) return;

        angerCooldownTimer = 0f;
        if (settings.PunishEnabled) Anger = settings.MaxAnger - 1;   // AddAnger adds the last point and starts the chase
        AddAnger("No oil in the fryer?! You will burn my kitchen down!");
    }

    private void HandleRejected(FoodData food)
    {
        if (!CanReact()) return;

        string foodName = food != null ? food.foodName : "That";
        AddAnger(foodName + " does not go there!");
    }

    private void HandleDroppedOnFloor(FoodData food)
    {
        if (!CanReact()) return;

        if (WaitingForPickup && !HasUnburntTargetDishInScene())
        {
            WaitingForPickup = false;
            CurrentStep = 0;
            IdleLeft = IdleSeconds;
        }

        AddAnger("You dropped the " + FoodName(food) + " on the floor! That is ruined!");
    }

    private bool HasUnburntTargetDishInScene()
    {
        FoodData target = TargetDish;
        if (target == null) return false;
        foreach (FoodScript fs in FindObjectsByType<FoodScript>(FindObjectsSortMode.None))
        {
            if (fs != null && fs.foodData == target && !fs.IsRuined) return true;
        }
        return false;
    }

    // the current dish is done: ask for the next dish of tonight's order, or finish the order
    private void FinishDish()
    {
        if (CurrentDish >= dishes.Length - 1)
        {
            CompleteOrder();
            return;
        }

        FoodData served = TargetDish;
        CurrentDish++;
        CurrentStep = 0;
        WaitingForPickup = false;
        IdleLeft = IdleSeconds;
        Log("dish " + CurrentDish + "/" + dishes.Length + " done, next: " + DishName);
        PlayVoice(settings.HappyClip);
        DishServed?.Invoke(served, TargetDish);
        GiveTip();
    }

    private void CompleteOrder()
    {
        HasOrder = false;
        WaitingForPickup = false;
        CurrentTip = null;
        Log("order complete, KeyKey is happy");
        PlayVoice(settings.HappyClip);
        OrderCompleted?.Invoke();

        // KeyKey's order is the night's Cook mission
        if (settings.OnlyDuringCookObjective) NightObjective.Complete(ObjectiveStage.Cook);

        if (settings.RepeatOrders) nextOrderTimer = settings.NextOrderDelay;
    }

    // only react while there is an order and the night lets KeyKey attack
    private bool CanReact()
    {
        return IsActive && !HasJumpscared && !IsChasing && HasOrder && CanAct;
    }

    // ---------- tips ----------

    private void GiveTip()
    {
        tipTimer = settings.TipRepeatSeconds;
        if (!HasOrder) return;

        if (WaitingForPickup)
        {
            RecipeData lastStep = Steps[Steps.Length - 1];
            bool fromFryer = lastStep != null && FryerFor(lastStep) != null;
            CurrentTip = fromFryer
                ? "Pick up the " + DishName + " from the fryer before it burns!"
                : "Pick up the " + DishName + "!";
        }
        else
        {
            if (CurrentStep >= Steps.Length) return;
            CurrentTip = BuildTip(Steps[CurrentStep]);
        }

        Log("TIP: " + CurrentTip);
        PlayVoice(settings.TipClip);
        TipGiven?.Invoke(CurrentTip);
    }

    // "Put the Flour in the Bowl first, then add the Raw Chicken."
    // "Put the Battered Chicken on the Grill."
    private string BuildTip(RecipeData recipe)
    {
        if (recipe == null) return "";

        string input = "the " + FoodName(recipe.inputFood);

        if (IsKnifeRecipe(recipe)) return "Cut " + input + " with the Knife.";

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
        FryerScript best = null;
        foreach (FryerScript f in fryers)
        {
            if (f == null || !f.CanCook(recipe)) continue;
            if (f.HasOil && f.IsOn) return f;
            if (best == null || (f.HasOil && !best.HasOil)) best = f;
        }
        return best;
    }

    private bool IsKnifeRecipe(RecipeData recipe)
    {
        if (knives == null) return false;
        foreach (KnifeScript k in knives)
        {
            if (k != null && k.cutRecipes != null && Array.IndexOf(k.cutRecipes, recipe) >= 0)
                return true;
        }
        return false;
    }


    private static string FoodName(FoodData food)
    {
        return food != null && !string.IsNullOrEmpty(food.foodName) ? food.foodName : "food";
    }

    // ---------- anger ----------

    private void AddAnger(string reason)
    {
        if (angerCooldownTimer > 0f) return;
        angerCooldownTimer = settings.AngerCooldown;

        // punish shelved for now: only log the mistake and repeat the tip
        if (!settings.PunishEnabled)
        {
            Debug.Log("[KeyKey] (punish off) MISTAKE: " + reason, this);
            Complained?.Invoke(reason);
            GiveTip();
            return;
        }

        Anger = Mathf.Min(Anger + 1, settings.MaxAnger);
        Log("ANGER " + Anger + "/" + settings.MaxAnger + ": " + reason);

        ApplyAngerColor();
        Complained?.Invoke(reason);
        AngerChanged?.Invoke(Anger, settings.MaxAnger);

        if (Anger >= settings.MaxAnger)
        {
            StartChase();
            return;
        }

        PlayVoice(settings.AngryClip);
        GiveTip();      // tell the player again how to do it properly
    }

    // ---------- attack: walk fast at the player, jumpscare the moment it gets there ----------

    private void StartChase()
    {
        HasOrder = false;
        WaitingForPickup = false;
        IsChasing = true;
        CurrentTip = null;
        chaseTime = 0f;

        FaceFirstPathCorner(Player.position);   // already facing the way it is about to walk
        Mover.Go(settings.ChaseSpeed);
        PlayWalkAnimation(settings.ChaseAnimSpeed);
        Log("ANGER FULL! KeyKey walks at the player (jumpscare at " + Mathf.Max(JumpscareStandDistance() > 0f
            ? JumpscareStandDistance() : settings.JumpscareDistance, touchDistance).ToString("0.0") + "m).");

        PlayVoice(settings.ChaseClip);
        ChaseStarted?.Invoke();
    }

    // walk at the player; jumpscare as soon as it is close enough (no waiting)
    private void UpdateChase()
    {
        chaseTime += Time.deltaTime;
        if (IsCloseToPlayer())
        {
            CatchPlayer();
            return;
        }

        // the NavMesh does not reach any closer to the player (e.g. they stand by a counter): jumpscare from here
        if (chaseTime >= MinChaseSeconds && Mover.ReachedPathEnd)
        {
            Log("cannot get any closer, jumpscare from here");
            CatchPlayer();
            return;
        }

        // face along the NavMesh path (around counters / corners), not straight at the player
        FaceAlongPath(Player.position, settings.ChaseTurnSpeed);
        Mover.MoveTowards(Player.position, settings.ChaseRepathInterval);
    }

    // flat distance to the player. With an animated jumpscare camera, KeyKey stops where that camera's
    // first frame meets the player's eyes, so the jumpscare does not slide (teleport) it onto the player.
    // Touching the player (its body radius) always counts, even if that distance is smaller.
    private bool IsCloseToPlayer()
    {
        float stand = JumpscareStandDistance();
        float range = stand > 0f ? stand : settings.JumpscareDistance;
        return Mover.IsNear(Player.position, Mathf.Max(range, touchDistance));
    }

    private void PlayWalkAnimation(float speed)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        animator.SetFloat(WalkSpeedHash, speed);
        if (animator.HasState(0, WalkStateHash)) animator.CrossFadeInFixedTime(WalkStateHash, AnimFadeSeconds);
        else Debug.LogWarning(name + ": the Animator has no \"Walk\" state. Run Tools > Animatronic > Setup KeyKey Animations.", this);
    }

    private void CatchPlayer()
    {
        if (!IsChasing) return;
        IsChasing = false;
        Mover.Halt();

        FacePlayer();
        Log("JUMPSCARE! KeyKey got the player.");
        // the scream comes from GameAudioLibrary > KeyKey Jumpscare (AnimatronicBase), like Sheepy / Bearly
        TriggerJumpscare();
    }

    // ---------- helpers ----------

    private FoodData TargetDish
    {
        get
        {
            if (settings == null || dishes == null || CurrentDish >= dishes.Length) return null;
            return NightMenu.FinalFood(dishes[CurrentDish]);
        }
    }

    private string DishName
    {
        get
        {
            FoodData target = TargetDish;
            return target != null ? target.foodName : "food";
        }
    }

    // turn (only around Y) to look at the player, right away (at the jumpscare)
    private void FacePlayer()
    {
        Vector3 look = Player.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude < 0.001f) return;

        Quaternion target = Quaternion.LookRotation(look);
        transform.rotation = target;
    }

    // the eye meshes from the Inspector, or the child named eyeObjectName
    private Renderer[] FindEyeRenderers()
    {
        if (eyeRenderers != null && Array.Exists(eyeRenderers, r => r != null)) return eyeRenderers;

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r.name == eyeObjectName) return new[] { r };
        }
        Debug.LogWarning(name + ": no eye renderer found (set Eye Renderers), KeyKey's eyes will not change colour.", this);
        return null;
    }

    // only the eyes: calm colour at 0 anger, fully the angry colour (black) at max anger
    private void ApplyAngerColor()
    {
        if (renderers == null) return;

        Color color = Color.Lerp(settings.CalmColor, settings.AngryColor, settings.MaxAnger > 0 ? Anger / (float)settings.MaxAnger : 0f);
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
        voice.pitch = UnityEngine.Random.Range(settings.PitchRange.x, settings.PitchRange.y);
        voice.PlayOneShot(clip, AudioManager.EffectiveSfxVolume);   // Sound Effects slider
    }
}
