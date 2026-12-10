using UnityEngine;

/// <summary>
/// Modular audio driver for FoodInteractablesScript (Bowl / Prep stations):
/// plays flour/seasoning pour sounds, food-in-bowl thuds, battering loop (for timed recipes),
/// battering completion, and bowl clear/dump sounds.
/// </summary>
public class BowlAudio : MonoBehaviour
{
    [Header("References (empty = auto-found)")]
    [SerializeField] private FoodInteractablesScript station;
    [Tooltip("Leave empty to use Resources/KitchenAudioLibrary automatically.")]
    [SerializeField] private KitchenAudioLibrary libraryOverride;
    [SerializeField] private float loopFadeSpeed = 6f;

    private AudioSource oneShotSource;
    private AudioSource batteringLoopSource;

    private KitchenAudioLibrary Library => libraryOverride != null ? libraryOverride : KitchenAudioLibrary.Default;

    private void Awake()
    {
        if (station == null) station = GetComponentInParent<FoodInteractablesScript>();

        oneShotSource = CreateSource("BowlAudio_OneShot", loop: false);
        batteringLoopSource = CreateSource("BowlAudio_BatteringLoop", loop: true);
    }

    private void OnEnable()
    {
        if (station == null) return;
        station.SeasoningAdded += HandleSeasoningAdded;
        station.FoodPlaced += HandleFoodPlaced;
        station.Cooked += HandleCooked;
        station.Burnt += HandleBurnt;
        station.BowlCleared += HandleBowlCleared;
    }

    private void OnDisable()
    {
        if (station != null)
        {
            station.SeasoningAdded -= HandleSeasoningAdded;
            station.FoodPlaced -= HandleFoodPlaced;
            station.Cooked -= HandleCooked;
            station.Burnt -= HandleBurnt;
            station.BowlCleared -= HandleBowlCleared;
        }

        if (batteringLoopSource != null && batteringLoopSource.isPlaying)
        {
            batteringLoopSource.Stop();
            batteringLoopSource.volume = 0f;
        }
    }

    private void Update()
    {
        KitchenAudioLibrary lib = Library;
        if (station == null || lib == null)
        {
            FryerAudio.UpdateLoop(batteringLoopSource, null, false, 0f, loopFadeSpeed, null);
            return;
        }

        bool loopActive = station.IsCooking && station.CurrentRecipeCookTime > 0f;
        FryerAudio.UpdateLoop(
            batteringLoopSource,
            lib.batteringLoop,
            loopActive,
            1f,
            loopFadeSpeed,
            lib.ResolveMixerGroup());
    }

    private void HandleSeasoningAdded(FoodInteractablesScript _, FoodData seasoning)
    {
        KitchenAudioLibrary lib = Library;
        if (lib == null) return;
        PlayCue(lib.GetSeasoningCue(seasoning));
    }

    private void HandleFoodPlaced(FoodData _) => PlayCue(Library != null ? Library.placeInBowl : null);
    private void HandleCooked(RecipeData _) => PlayCue(Library != null ? Library.batterComplete : null);
    private void HandleBurnt(RecipeData _) => PlayCue(Library != null ? Library.foodBurnt : null);
    private void HandleBowlCleared() => PlayCue(Library != null ? Library.clearBowl : null);

    private void PlayCue(SoundCue cue)
    {
        KitchenAudioLibrary lib = Library;
        if (lib == null || cue == null) return;
        cue.PlayOneShot(oneShotSource, 1f, lib.ResolveMixerGroup());
    }

    private AudioSource CreateSource(string childName, bool loop)
    {
        GameObject child = new GameObject(childName);
        child.transform.SetParent(transform, false);
        AudioSource src = child.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        return src;
    }
}
