using UnityEngine;

/// <summary>
/// Modular OOP audio driver for FryerScript: handles oil pour, speed-scaled oil splash,
/// fire toggle, dry-fire / reject alerts, cook / burn stingers, and continuous hot-oil / active-frying loops.
/// Auto-attached by FryerScript at runtime or pre-attached on Fryer Prefab.
/// </summary>
public class FryerAudio : KitchenAudioDriver<FryerScript>
{
    [Header("References (empty = auto-found)")]
    [SerializeField] private FryerScript fryer;

    [Header("Oil Splash Impact Scaling")]
    [SerializeField] private float speedForMaxSplash = 4f;
    [SerializeField] private float minSplashVolumeScale = 0.65f;
    [SerializeField] private float maxSplashVolumeScale = 1.15f;

    private AudioSource ambientOilSource;
    private AudioSource activeFrySource;

    protected override FryerScript Target
    {
        get => fryer;
        set => fryer = value;
    }

    private FryerAudioModule Module => Library != null ? Library.fryer : null;

    protected override FryerScript FindTarget()
    {
        FryerScript found = GetComponent<FryerScript>();
        if (found == null && transform.parent != null)
        {
            found = transform.parent.GetComponentInChildren<FryerScript>(true);
        }
        if (found == null)
        {
            found = GetComponentInChildren<FryerScript>(true);
        }
        return found;
    }

    protected override void InitializeExtraSources()
    {
        ambientOilSource = CreateChildSource("FryerAudio_AmbientOilLoop", loop: true);
        activeFrySource = CreateChildSource("FryerAudio_ActiveFryLoop", loop: true);
    }

    protected override void Subscribe(FryerScript target)
    {
        target.OilPoured += HandleOilPoured;
        target.OilSplashed += HandleOilSplashed;
        target.FriedFoodRemoved += HandleFriedFoodRemoved;
        target.PowerChanged += HandlePowerChanged;
        target.Cooked += HandleCooked;
        target.Burnt += HandleBurnt;
        target.DryFired += HandleDryFired;
        target.Rejected += HandleRejected;
    }

    protected override void Unsubscribe(FryerScript target)
    {
        target.OilPoured -= HandleOilPoured;
        target.OilSplashed -= HandleOilSplashed;
        target.FriedFoodRemoved -= HandleFriedFoodRemoved;
        target.PowerChanged -= HandlePowerChanged;
        target.Cooked -= HandleCooked;
        target.Burnt -= HandleBurnt;
        target.DryFired -= HandleDryFired;
        target.Rejected -= HandleRejected;
    }

    protected override void StopAllLoops()
    {
        StopLoop(ambientOilSource);
        StopLoop(activeFrySource);
    }

    private void Update()
    {
        FryerAudioModule module = Module;
        if (fryer == null || module == null)
        {
            StopAllLoops();
            return;
        }

        bool oilHot = fryer.HasOil && fryer.IsOn;
        float ambientScale = fryer.HasCookingFood ? module.activeFryingVolumeScale : module.idleOilVolumeScale;

        DriveLoop(ambientOilSource, module.ambientHotOilLoop, oilHot, ambientScale, module.ambientFadeSpeed);
        DriveLoop(activeFrySource, module.activeFryingLoop, oilHot && fryer.HasCookingFood, 1f, module.ambientFadeSpeed);
    }

    private void HandleOilPoured()
    {
        FryerAudioModule module = Module;
        if (module != null) PlayCue(module.pourOil);
    }

    private void HandleFriedFoodRemoved(GameObject _)
    {
        FryerAudioModule module = Module;
        if (module != null) PlayCue(module.takeFoodOutOfOil);
    }

    private void HandlePowerChanged(bool _)
    {
        FryerAudioModule module = Module;
        if (module != null) PlayCue(module.powerToggle);
    }

    private void HandleCooked(RecipeData _)
    {
        FryerAudioModule module = Module;
        if (module != null) PlayCue(module.fryFinished);
    }

    private void HandleBurnt(RecipeData _)
    {
        FryerAudioModule module = Module;
        if (module != null) PlayCue(module.foodBurnt);
    }

    private void HandleDryFired()
    {
        FryerAudioModule module = Module;
        if (module != null) PlayCue(module.dryFire);
    }

    private void HandleRejected(FoodData _)
    {
        FryerAudioModule module = Module;
        if (module != null) PlayCue(module.reject);
    }

    private void HandleOilSplashed(Vector3 worldPos, float impactSpeed)
    {
        FryerAudioModule module = Module;
        if (module == null || module.oilSplash == null) return;

        float t = speedForMaxSplash > 0.01f ? Mathf.Clamp01(impactSpeed / speedForMaxSplash) : 0.5f;
        float volumeScale = Mathf.Lerp(minSplashVolumeScale, maxSplashVolumeScale, t);
        PlayCueAt(module.oilSplash, worldPos, volumeScale);
    }
}
