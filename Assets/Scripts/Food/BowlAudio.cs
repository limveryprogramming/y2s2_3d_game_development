using UnityEngine;

/// <summary>
/// Modular OOP audio driver for FoodInteractablesScript (Bowl / Prep stations):
/// plays flour/seasoning pour sounds, food-in-bowl thuds, battering loop (for timed recipes),
/// battering completion, and bowl clear/dump sounds.
/// </summary>
public class BowlAudio : KitchenAudioDriver<FoodInteractablesScript>
{
    [Header("References (empty = auto-found)")]
    [SerializeField] private FoodInteractablesScript station;

    private AudioSource batteringLoopSource;

    protected override FoodInteractablesScript Target
    {
        get => station;
        set => station = value;
    }

    private BowlAudioModule Module => Library != null ? Library.bowl : null;

    protected override void InitializeExtraSources()
    {
        batteringLoopSource = CreateChildSource("BowlAudio_BatteringLoop", loop: true);
    }

    protected override void Subscribe(FoodInteractablesScript target)
    {
        target.SeasoningAdded += HandleSeasoningAdded;
        target.FoodPlaced += HandleFoodPlaced;
        target.Cooked += HandleCooked;
        target.Burnt += HandleBurnt;
        target.BowlCleared += HandleBowlCleared;
    }

    protected override void Unsubscribe(FoodInteractablesScript target)
    {
        target.SeasoningAdded -= HandleSeasoningAdded;
        target.FoodPlaced -= HandleFoodPlaced;
        target.Cooked -= HandleCooked;
        target.Burnt -= HandleBurnt;
        target.BowlCleared -= HandleBowlCleared;
    }

    protected override void StopAllLoops()
    {
        StopLoop(batteringLoopSource);
    }

    private void Update()
    {
        BowlAudioModule module = Module;
        if (station == null || module == null)
        {
            StopAllLoops();
            return;
        }

        bool loopActive = station.IsCooking && station.CurrentRecipeCookTime > 0f;
        DriveLoop(batteringLoopSource, module.batteringLoop, loopActive, 1f, module.loopFadeSpeed);
    }

    private void HandleSeasoningAdded(FoodInteractablesScript _, FoodData seasoning)
    {
        BowlAudioModule module = Module;
        if (module != null) PlayCue(module.GetSeasoningCue(seasoning));
    }

    private void HandleFoodPlaced(FoodData _)
    {
        BowlAudioModule module = Module;
        if (module != null) PlayCue(module.placeInBowl);
    }

    private void HandleCooked(RecipeData _)
    {
        BowlAudioModule module = Module;
        if (module != null) PlayCue(module.batterComplete);
    }

    private void HandleBurnt(RecipeData _)
    {
        BowlAudioModule module = Module;
        if (module != null) PlayCue(module.foodBurnt);
    }

    private void HandleBowlCleared()
    {
        BowlAudioModule module = Module;
        if (module != null) PlayCue(module.clearBowl);
    }
}
