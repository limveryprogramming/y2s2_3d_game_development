using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Modular OOP audio driver for player food/tool interactions:
/// pickup (with optional per-FoodData overrides), drop, knife cut, paper bag store/take-out, and floor ruin.
/// Auto-attached by PlayerCameraPointerScript at runtime or pre-attached on Player prefab.
/// </summary>
public class PlayerInteractionAudio : KitchenAudioDriver<PlayerCameraPointerScript>
{
    [Header("References (empty = auto-found)")]
    [SerializeField] private PlayerCameraPointerScript pointer;

    private readonly Dictionary<PaperBag, int> lastBagCounts = new Dictionary<PaperBag, int>();

    protected override PlayerCameraPointerScript Target
    {
        get => pointer;
        set => pointer = value;
    }

    private PlayerKitchenAudioModule Module => Library != null ? Library.kitchenPlayer : null;

    protected override PlayerCameraPointerScript FindTarget()
    {
        return GetComponent<PlayerCameraPointerScript>();
    }

    protected override void OnBeforeSubscribe()
    {
        lastBagCounts.Clear();
    }

    protected override void Subscribe(PlayerCameraPointerScript target)
    {
        target.ItemPickedUp += HandleItemPickedUp;
        target.ItemDropped += HandleItemDropped;
    }

    protected override void Unsubscribe(PlayerCameraPointerScript target)
    {
        target.ItemPickedUp -= HandleItemPickedUp;
        target.ItemDropped -= HandleItemDropped;
    }

    protected override void SubscribeGlobalEvents()
    {
        KnifeScript.AnyCut += HandleKnifeCut;
        PaperBag.AnyContentsChanged += HandleBagChanged;
        FoodScript.DroppedOnFloor += HandleDroppedOnFloor;
    }

    protected override void UnsubscribeGlobalEvents()
    {
        KnifeScript.AnyCut -= HandleKnifeCut;
        PaperBag.AnyContentsChanged -= HandleBagChanged;
        FoodScript.DroppedOnFloor -= HandleDroppedOnFloor;
    }

    protected override void StopAllLoops()
    {
        lastBagCounts.Clear();
    }

    private void HandleItemPickedUp(GameObject item)
    {
        PlayerKitchenAudioModule module = Module;
        if (module != null) PlayCue(module.GetPickupCue(item));
    }

    private void HandleItemDropped(GameObject _)
    {
        PlayerKitchenAudioModule module = Module;
        if (module != null) PlayCue(module.dropItem);
    }

    private void HandleKnifeCut(RecipeData _)
    {
        PlayerKitchenAudioModule module = Module;
        if (module != null) PlayCue(module.knifeCut);
    }

    private void HandleDroppedOnFloor(FoodData _)
    {
        PlayerKitchenAudioModule module = Module;
        if (module != null) PlayCue(module.foodDroppedOnFloor);
    }

    private void HandleBagChanged(PaperBag bag, int count, int _)
    {
        if (bag == null) return;

        bool hadPrev = lastBagCounts.TryGetValue(bag, out int prevCount);
        lastBagCounts[bag] = count;

        // Suppress initial scene-load HeldFoodCarrier.SpawnBag -> SetContents synchronization sound.
        if (Time.timeSinceLevelLoad < 0.25f || !hadPrev)
        {
            if (Time.timeSinceLevelLoad >= 0.25f && !hadPrev && count > 0)
            {
                PlayerKitchenAudioModule initialModule = Module;
                if (initialModule != null) PlayCue(initialModule.bagStore);
            }
            return;
        }

        PlayerKitchenAudioModule module = Module;
        if (module == null) return;

        if (count > prevCount) PlayCue(module.bagStore);
        else if (count < prevCount) PlayCue(module.bagTakeOut);
    }
}
