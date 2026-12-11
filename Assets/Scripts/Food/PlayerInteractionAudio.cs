using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Modular audio driver for player food/tool interactions:
/// pickup (with optional per-FoodData overrides), drop, knife cut, paper bag store/take-out, and floor ruin.
/// Auto-attached by PlayerCameraPointerScript at runtime.
/// </summary>
public class PlayerInteractionAudio : MonoBehaviour
{
    [Header("References (empty = auto-found)")]
    [SerializeField] private PlayerCameraPointerScript pointer;
    [Tooltip("Leave empty to use Resources/KitchenAudioLibrary automatically.")]
    [SerializeField] private KitchenAudioLibrary libraryOverride;

    private AudioSource oneShotSource;
    private readonly Dictionary<PaperBag, int> lastBagCounts = new Dictionary<PaperBag, int>();

    private KitchenAudioLibrary Library => libraryOverride != null ? libraryOverride : KitchenAudioLibrary.Default;

    private void Awake()
    {
        if (pointer == null) pointer = GetComponent<PlayerCameraPointerScript>();

        GameObject child = new GameObject("PlayerInteractionAudio_OneShot");
        child.transform.SetParent(transform, false);
        oneShotSource = child.AddComponent<AudioSource>();
        oneShotSource.playOnAwake = false;
        oneShotSource.loop = false;
    }

    private void OnEnable()
    {
        lastBagCounts.Clear();

        if (pointer != null)
        {
            pointer.ItemPickedUp += HandleItemPickedUp;
            pointer.ItemDropped += HandleItemDropped;
        }
        KnifeScript.AnyCut += HandleKnifeCut;
        PaperBag.AnyContentsChanged += HandleBagChanged;
        FoodScript.DroppedOnFloor += HandleDroppedOnFloor;
    }

    private void OnDisable()
    {
        if (pointer != null)
        {
            pointer.ItemPickedUp -= HandleItemPickedUp;
            pointer.ItemDropped -= HandleItemDropped;
        }
        KnifeScript.AnyCut -= HandleKnifeCut;
        PaperBag.AnyContentsChanged -= HandleBagChanged;
        FoodScript.DroppedOnFloor -= HandleDroppedOnFloor;
        lastBagCounts.Clear();
    }

    private void HandleItemPickedUp(GameObject item)
    {
        KitchenAudioLibrary lib = Library;
        if (lib == null) return;
        PlayCue(lib.GetPickupCue(item));
    }

    private void HandleItemDropped(GameObject _) => PlayCue(Library != null ? Library.dropItem : null);
    private void HandleKnifeCut(RecipeData _) => PlayCue(Library != null ? Library.knifeCut : null);
    private void HandleDroppedOnFloor(FoodData _) => PlayCue(Library != null ? Library.foodDroppedOnFloor : null);

    private void HandleBagChanged(PaperBag bag, int count, int _)
    {
        if (bag == null) return;

        bool hadPrev = lastBagCounts.TryGetValue(bag, out int prevCount);
        lastBagCounts[bag] = count;

        // Suppress initial scene-load HeldFoodCarrier.SpawnBag -> SetContents synchronization sound
        if (Time.timeSinceLevelLoad < 0.25f || !hadPrev)
        {
            if (Time.timeSinceLevelLoad >= 0.25f && !hadPrev && count > 0)
            {
                PlayCue(Library != null ? Library.bagStore : null);
            }
            return;
        }

        if (count > prevCount) PlayCue(Library != null ? Library.bagStore : null);
        else if (count < prevCount) PlayCue(Library != null ? Library.bagTakeOut : null);
    }

    private void PlayCue(SoundCue cue)
    {
        KitchenAudioLibrary lib = Library;
        if (lib == null || cue == null) return;
        cue.PlayOneShot(oneShotSource, 1f, lib.ResolveMixerGroup());
    }
}
