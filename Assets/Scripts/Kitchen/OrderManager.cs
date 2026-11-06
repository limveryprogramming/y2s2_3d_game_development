using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Main controller for KeyKey (KitchenGameManager calls StartNight to begin each night)
public class OrderManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] KitchenZone kitchen;
    [SerializeField] KeyKeyController animatronicKeyKeyController;

    [Header("Nights (ScriptableObject)")]
    [SerializeField] List<NightConfigSO> nights = new List<NightConfigSO>();

    [Header("Voice")]
    [SerializeField] AudioClip wrongVoice;          // Said when the player makes a mistake
    [SerializeField] float hintRepeatDelay = 8f;    // Repeat the hint if the player is idle this long
    [SerializeField] float nextOrderDelay = 2f;     // Delay before the next pizza order

    [Header("Events")]
    public UnityEvent onJumpScare;                  // KitchenGameManager listens to show the GameOverCanvas
    public UnityEvent onOrderCompleted;             // Fired when one pizza order is finished

    public int CompletedOrders { get; private set; }
    public int RequiredOrders { get; private set; }
    public bool HasFinishedChefTasks => CompletedOrders >= RequiredOrders;

    readonly List<RecipeSO> unlockedRecipes = new List<RecipeSO>();
    RecipeSO currentRecipe;
    int stepIndex;
    int maxAnger;
    int currentAnger;
    float hintTimer;
    bool inKitchen, isRunning, waitingNextOrder;

    void Awake()
    {
        if (kitchen == null || animatronicKeyKeyController == null)
        {
            Debug.LogError($"{name}: Kitchen or animatronicKeyKeyController is not assigned!", this);
            enabled = false;
            return;
        }
        kitchen.OnPlayerInKitchenChanged += HandleKitchenChanged;
    }

    void OnDestroy()
    {
        if (kitchen != null) kitchen.OnPlayerInKitchenChanged -= HandleKitchenChanged;
    }

    // ---------- Called by KitchenGameManager ----------
    public void StartNight(int night)
    {
        if (kitchen == null || animatronicKeyKeyController == null) return;

        StopAllCoroutines();
        waitingNextOrder = false;
        currentRecipe = null;
        SetupNight(night);
        isRunning = true;
        HandleKitchenChanged(kitchen.IsPlayerInside);
    }

    public void StopNight()
    {
        isRunning = false;
        currentRecipe = null;
        StopAllCoroutines();
        if (animatronicKeyKeyController != null) animatronicKeyKeyController.SetActive(false);
    }

    public void ForceJumpScare()
    {
        JumpScare();
    }

    // ---------- Night setup ----------
    void SetupNight(int night)
    {
        unlockedRecipes.Clear();
        currentAnger = 0;
        CompletedOrders = 0;

        foreach (var n in nights)
        {
            if (n == null || n.night > night) continue;
            if (n.night == night)
            {
                maxAnger = n.maxAnger;
                RequiredOrders = n.requiredOrders;
            }
            if (n.newRecipe != null) unlockedRecipes.Add(n.newRecipe);
        }
    }

    // ---------- Player enters / leaves the kitchen ----------
    void HandleKitchenChanged(bool inside)
    {
        inKitchen = inside;
        if (!isRunning) return;

        animatronicKeyKeyController.SetActive(inside);
        if (!inside) return;

        if (currentRecipe == null)
        {
            if (!waitingNextOrder) StartNewOrder();
        }
        else
        {
            GiveStepOrder();   // Player came back, continue the last step
        }
    }

    // ---------- Orders ----------
    void StartNewOrder()
    {
        if (unlockedRecipes.Count == 0) return;

        var recipe = unlockedRecipes[Random.Range(0, unlockedRecipes.Count)];
        if (recipe == null || recipe.steps == null || recipe.steps.Count == 0)
        {
            Debug.LogWarning($"Recipe '{(recipe != null ? recipe.name : "null")}' has no steps.", this);
            return;
        }

        currentRecipe = recipe;
        stepIndex = 0;
        GiveStepOrder(true);
    }

    void GiveStepOrder(bool includeOrderVoice = false)
    {
        var step = currentRecipe.steps[stepIndex];
        animatronicKeyKeyController.Play(AnimatronicAnim.GiveOrder);

        if (includeOrderVoice) animatronicKeyKeyController.Speak(currentRecipe.orderVoice, step.hintVoice);
        else animatronicKeyKeyController.Speak(step.hintVoice);

        hintTimer = 0f;
    }

    // Repeat the voice hint if the player is idle
    void Update()
    {
        if (!isRunning || !inKitchen || currentRecipe == null || animatronicKeyKeyController.IsSpeaking) return;

        hintTimer += Time.deltaTime;
        if (hintTimer >= hintRepeatDelay) GiveStepOrder();
    }

    // ---------- Player input -> verify the step ----------
    // Ingredients / tools call this when the player interacts with them
    public void SubmitAction(PizzaAction action)
    {
        if (!isRunning || !inKitchen || currentRecipe == null) return;

        var step = currentRecipe.steps[stepIndex];

        if (action == step.action) OnStepCorrect();
        else OnStepWrong(step);
    }

    void OnStepCorrect()
    {
        stepIndex++;
        animatronicKeyKeyController.Play(AnimatronicAnim.Correct);

        if (stepIndex >= currentRecipe.steps.Count)
        {
            CompletedOrders++;
            onOrderCompleted?.Invoke();
            currentRecipe = null;
            StartCoroutine(NextOrderRoutine());
            return;
        }

        GiveStepOrder();
    }

    void OnStepWrong(RecipeStep step)
    {
        currentAnger++;

        if (currentAnger > maxAnger)
        {
            JumpScare();
            return;
        }

        animatronicKeyKeyController.Play(AnimatronicAnim.Angry);   // Wrong and Angry are the same animation
        animatronicKeyKeyController.Speak(wrongVoice, step.hintVoice);
        hintTimer = 0f;
    }

    IEnumerator NextOrderRoutine()
    {
        waitingNextOrder = true;
        yield return new WaitForSeconds(nextOrderDelay);
        waitingNextOrder = false;

        if (inKitchen && isRunning && currentRecipe == null) StartNewOrder();
    }

    // ---------- Jump scare ----------
    void JumpScare()
    {
        if (!isRunning) return;
        isRunning = false;

        StopAllCoroutines();
        animatronicKeyKeyController.StopSpeaking();
        animatronicKeyKeyController.SetActive(true);   // Show it even if the player is outside the kitchen
        animatronicKeyKeyController.Play(AnimatronicAnim.JumpScare);
        onJumpScare?.Invoke();
    }
}