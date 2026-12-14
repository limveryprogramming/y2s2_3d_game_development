using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerCameraPointerScript : MonoBehaviour
{
    public Camera playerCam;
    public Transform holdPoint;
    public Image holdRing;
    public float holdDuration = 0.35f;

    [Header("Food prep hold")]
    [Tooltip("Seconds of holding left-click to prepare food: cutting with the knife, or putting food / flour / seasoning on a bowl or station. "
             + "Longer than Hold Duration (pick up, fryer switch...).")]
    [Min(0.05f)] public float prepHoldDuration = 1.5f;
    [Tooltip("Ticked: letting go or looking away during a prep hold keeps its progress; holding the same item on the same target again continues from there.")]
    public bool keepPrepProgress = true;

    [Header("Tweening")]
    [Tooltip("Seconds to glide a picked-up item into the hand.")]
    public float pickupTweenDuration = 0.18f;
    [Tooltip("Seconds to glide a dropped item to its landing spot.")]
    public float dropTweenDuration = 0.16f;
    public float dropArcHeight = 0.08f;
    [Tooltip("Seconds to glide food into the fryer vat.")]
    public float fryerDropTweenDuration = 0.22f;
    public float fryerDropArcHeight = 0.16f;

    [Header("Paper bag")]
    [Tooltip("Where the bag is held, in metres from the camera: x = right, y = up, z = forward. " +
             "Not under the Player, so the Player's scale (2, 3, 2) does not stretch or move it.")]
    public Vector3 bagOffset = new Vector3(0.28f, -0.25f, 0.6f);
    [Tooltip("Extra turn of the bag in the hand (degrees). The bag is already turned so its big side faces the camera.")]
    public Vector3 bagRotation = Vector3.zero;
    [Tooltip("Size of the bag in the hand: its longest side in metres.")]
    public float bagSize = 0.35f;

    RaycastHit hit;
    LayerMask layerMask;
    [Tooltip("How far (metres) the player can reach to pick up / interact with items.")]
    [SerializeField] private float rayDistance = 6f;
    [Tooltip("When dropping while looking at nothing, the item lands this far in front of the camera.")]
    [SerializeField] private float airDropDistance = 3f;
    private float doorCheckDistance = 4.5f;   // SceneDoor's Interact Distance
    private GameObject currentTarget;
    private GameObject heldItem;
    private bool handFull;
    private int interactablesLayer;
    private int ignoreRayLayer;

    private float holdTimer;
    private float tapMaxTime = 0.2f;
    private bool isHolding;
    private bool isRightHoldingBowl;
    private bool holdTriggered;
    private GameObject holdTarget;
    private float pressTimer;               // seconds since the button went down (tap detection, not the resumed progress)
    private float currentHoldDuration;      // holdDuration, or prepHoldDuration for a prep hold
    private bool isPrepHold;
    private GameObject prepHeldItem;        // the item in the hand when the prep hold started

    // saved prep progress per (target food / station, item in the hand), so an interrupted hold can be continued
    private readonly System.Collections.Generic.Dictionary<(GameObject target, GameObject held), float> prepProgress =
        new System.Collections.Generic.Dictionary<(GameObject target, GameObject held), float>();

    // the paper bag on the Hold Point. It hides while food is in the hand; empty hand + left-click on nothing puts it down.
    private PaperBag carriedBag;
    // the bag's scale / rotation before it was taken, given back when it is put down
    private Vector3 bagRestScale = Vector3.one;
    private Quaternion bagRestRotation = Quaternion.identity;
    // Unscaled world-root proxy that follows holdPoint so held items never inherit Player's non-uniform scale (e.g. 2, 3, 2 in Kitchen)
    private Transform holdAnchor;

    private InputAction leftClickAction;
    private InputAction rightClickAction;

    // fires when the player picks up a food item (argument = its FoodData). The objective listens to it.
    public event Action<FoodData> FoodPickedUp;

    // fires for ANY item picked up / dropped (food, tools, bowls, bag). Audio listens to these.
    public event Action<GameObject> ItemPickedUp;
    public event Action<GameObject> ItemDropped;

    // the food in the player's hand, or null
    public FoodData HeldFood
    {
        get { return heldItem != null && heldItem.TryGetComponent(out FoodScript food) ? food.foodData : null; }
    }

    // the paper bag the player carries, or null
    public PaperBag HeldBag
    {
        get
        {
            if (carriedBag != null) return carriedBag;
            return heldItem != null && heldItem.TryGetComponent(out PaperBag bag) ? bag : null;
        }
    }

    // Only in the FreezerRoom, while GetFood is not finished, holding left-click on food with the bag puts it
    // into the bag. Everywhere else (Kitchen, Hallway, Cook) food is picked up into the hand as usual.
    bool CollectingFood
    {
        get
        {
            return carriedBag != null && FreezerNightGate.InFreezerScene &&
                   !NightObjective.HasCompleted(ObjectiveStage.GetFood);
        }
    }

    // Put a food object straight into the hand (used when food is carried into a new scene).
    // A paper bag goes to the bag slot (Hold Point) instead.
    // Does NOT fire FoodPickedUp, because it was already picked up in the other scene.
    public void GiveFood(GameObject food)
    {
        if (food == null) return;
        if (food.TryGetComponent(out PaperBag bag)) { AttachBag(bag); return; }

        if (handFull) return;
        handFull = true;
        PickUpFood(food, false, true);
    }

    // Takes the bag: no collider, no physics, not hit by rays, until DropBag puts it down again.
    // It is NOT parented to the Player (its scale is 2, 3, 2 and would stretch the bag); PlaceBag moves it
    // in front of the camera every frame instead.
    bool AttachBag(PaperBag bag)
    {
        if (carriedBag != null || bag == null) return false;

        GameObject go = bag.gameObject;
        foreach (Collider c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
        // no physics on a held bag (a Rigidbody with Interpolate would keep moving it back). It is never dropped.
        if (go.TryGetComponent(out Rigidbody rb)) { rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None; Destroy(rb); }
        foreach (Transform t in go.GetComponentsInChildren<Transform>()) t.gameObject.layer = ignoreRayLayer;
        Outline outline = go.GetComponentInChildren<Outline>();
        if (outline != null) outline.enabled = false;
        if (currentTarget == go) currentTarget = null;

        go.transform.SetParent(null);
        bagRestScale = go.transform.localScale;
        bagRestRotation = go.transform.rotation;
        bagFaceRotation = FaceCameraRotation(go);
        go.transform.localScale = Vector3.one * BagScale(go);

        carriedBag = bag;
        go.SetActive(!handFull);
        PlaceBag();
        Debug.Log("[Bag] " + go.name + " is now held (" + bag.Count + "/" + bag.Capacity + ")", go);
        if (Time.timeSinceLevelLoad > 0.25f) ItemPickedUp?.Invoke(go);
        return true;
    }

    private Quaternion bagFaceRotation = Quaternion.identity;

    // puts the bag at bagOffset in front of the camera (called every frame, right before the camera draws)
    void PlaceBag()
    {
        if (carriedBag == null || playerCam == null) return;
        Transform cam = playerCam.transform;
        Transform bag = carriedBag.transform;
        bag.SetPositionAndRotation(cam.position + cam.rotation * bagOffset,
                                   cam.rotation * Quaternion.Euler(bagRotation) * bagFaceRotation);
    }

    Transform EnsureHoldAnchor()
    {
        if (holdAnchor == null)
        {
            GameObject go = new GameObject("HoldAnchor");
            if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            holdAnchor = go.transform;
            holdAnchor.localScale = Vector3.one;
            SyncHoldAnchor();
        }
        return holdAnchor;
    }

    void SyncHoldAnchor()
    {
        if (holdAnchor == null || holdPoint == null) return;

        if (playerCam != null && holdPoint.parent == playerCam.transform)
        {
            // Use horizontal player scale uniformly so non-uniform Y scale (e.g. 2, 3, 2) never skews hand offset or rotation
            float handScale = Mathf.Abs(transform.lossyScale.x);
            if (handScale < 0.001f) handScale = 1f;
            Transform cam = playerCam.transform;
            holdAnchor.SetPositionAndRotation(
                cam.position + cam.rotation * (holdPoint.localPosition * handScale),
                cam.rotation * holdPoint.localRotation);
        }
        else
        {
            holdAnchor.SetPositionAndRotation(holdPoint.position, holdPoint.rotation);
        }
    }

    void LateUpdate()
    {
        SyncHoldAnchor();
        PlaceBag();
    }

    // Cinemachine may move the camera after our LateUpdate: place the bag and held anchor again just before rendering
    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
    }

    void OnDestroy()
    {
        if (holdAnchor != null) Destroy(holdAnchor.gameObject);
    }

    void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
    {
        if (cam == playerCam)
        {
            SyncHoldAnchor();
            PlaceBag();
        }
    }

    // The bag mesh is flat. Turn it so its thinnest side points at the camera (the big side is seen)
    // and its longest side points up.
    Quaternion FaceCameraRotation(GameObject go)
    {
        MeshFilter mf = go.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return Quaternion.identity;

        Vector3 size = mf.sharedMesh.bounds.size;
        Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
        float[] len = { Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z) };

        int thin = 0, longest = 0;
        for (int i = 1; i < 3; i++)
        {
            if (len[i] < len[thin]) thin = i;
            if (len[i] > len[longest]) longest = i;
        }
        if (thin == longest) return Quaternion.identity;

        // rotation that turns the bag's thin axis to forward and its long axis to up
        return Quaternion.Inverse(Quaternion.LookRotation(axes[thin], axes[longest]));
    }

    // uniform scale that makes the mesh's longest side bagSize metres
    float BagScale(GameObject go)
    {
        MeshFilter mf = go.GetComponentInChildren<MeshFilter>();
        if (bagSize <= 0f || mf == null || mf.sharedMesh == null) return 1f;
        Vector3 size = mf.sharedMesh.bounds.size;
        float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        return longest > 0.0001f ? bagSize / longest : 1f;
    }

    // the bag and the food in the hand: while food is in the hand the bag is hidden
    void UpdateBagVisible()
    {
        if (carriedBag == null) return;
        bool show = !handFull;
        if (carriedBag.gameObject.activeSelf != show) carriedBag.gameObject.SetActive(show);
    }

    void Awake()   // Awake (not Start) so GiveFood works even if another script calls it in its Start
    {
        layerMask = LayerMask.GetMask("Interactables", "Walls");
        interactablesLayer = LayerMask.NameToLayer("Interactables");
        ignoreRayLayer = LayerMask.NameToLayer("Ignore Raycast");

        leftClickAction = InputSystem.actions.FindAction("Player/Attack");
        rightClickAction = InputSystem.actions.FindAction("Player/Attack 2");

        // Player and PlayerUI are separate prefabs, so the ring is often not linked in a scene.
        // Not assigned -> find the Image called "HoldRing" (PlayerUI > HoldRing) so every scene shows the ring.
        if (holdRing == null)
        {
            foreach (Image img in FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (img.name == "HoldRing") { holdRing = img; break; }
            }
            if (holdRing == null) Debug.LogWarning(name + ": no HoldRing found in the scene, hold actions show no ring.", this);
        }

        if (holdRing != null) holdRing.fillAmount = 0f;

        if (GetComponent<PlayerInteractionAudio>() == null) gameObject.AddComponent<PlayerInteractionAudio>();
    }

    void Update()
    {
        Ray ray = playerCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        Debug.DrawRay(ray.origin, ray.direction * rayDistance, Color.red);

        // Ignore triggers so the bowl's root trigger doesn't block grabbing food inside it
        if (Physics.Raycast(ray, out hit, rayDistance, layerMask, QueryTriggerInteraction.Ignore))
        {
            GameObject targetObj = hit.collider.gameObject;
            // If we hit a child collider of a food item (compound collider), resolve up to the food root
            FoodScript parentFood = hit.collider.GetComponentInParent<FoodScript>();
            if (parentFood != null)
            {
                targetObj = parentFood.gameObject;
            }
            else if (!targetObj.CompareTag("Food"))
            {
                // If we hit a child wall collider of a bowl/station, resolve up to the station root
                FoodInteractablesScript parentStation = hit.collider.GetComponentInParent<FoodInteractablesScript>();
                if (parentStation != null) targetObj = parentStation.gameObject;
                else
                {
                    FryerScript parentFryer = FryerScript.FindFrom(hit.collider);
                    if (parentFryer != null) targetObj = parentFryer.gameObject;
                }
            }
            HighlightTarget(targetObj);
        }
        else
        {
            HighlightTarget(null);
        }

        HandleLeftClick();
        HandleRightClick();
        UpdateBagVisible();

    }

    void HandleLeftClick()
    {
        if (leftClickAction.WasPressedThisFrame())
        {
            holdTriggered = false;
            holdTimer = 0f;
            pressTimer = 0f;
            currentHoldDuration = holdDuration;
            isPrepHold = false;
            prepHeldItem = null;

            // carrying the bag in the FreezerRoom: hold left-click on food (ring fills) to put it in the bag.
            // The food is never picked up into the hand.
            if (CollectingFood && currentTarget != null && currentTarget.CompareTag("Food"))
            {
                if (carriedBag.CanStore(currentTarget))
                {
                    isHolding = true;
                    holdTarget = currentTarget;
                }
                holdTriggered = true;   // the release never drops anything here
                return;
            }

            bool lookingAtPickup = !handFull && currentTarget != null &&
                                   (currentTarget.CompareTag("Food") ||
                                    currentTarget.CompareTag("Tool") ||
                                    (currentTarget.CompareTag("Appliances") && currentTarget.TryGetComponent<Rigidbody>(out _)));

            bool lookingAtStation = handFull && currentTarget != null && heldItem.CompareTag("Food") &&
                                    (currentTarget.CompareTag("Appliances") || currentTarget.CompareTag("Machineries")) &&
                                    currentTarget.TryGetComponent<FoodInteractablesScript>(out _);

            bool lookingAtCuttable = handFull && currentTarget != null && heldItem.CompareTag("Tool") &&
                                     currentTarget.CompareTag("Food") &&
                                     heldItem.TryGetComponent(out KnifeScript knife) &&
                                     knife.CanCut(currentTarget);

            FryerScript fryer = hit.collider != null ? FryerScript.FindFrom(hit.collider) : null;

            // empty hand on the fryer = turn the fire on / off
            bool lookingAtFryerSwitch = !handFull && !lookingAtPickup && fryer != null;

            // oil bottle on the fryer = pour the oil in
            bool lookingAtFryerWithOil = handFull && fryer != null &&
                                         heldItem.TryGetComponent(out OilBottleScript bottle) && bottle.CanPour(fryer);

            // food in hand on the fryer = drop food into the fryer vat
            bool lookingAtFryerWithFood = handFull && fryer != null && heldItem.CompareTag("Food") &&
                                          heldItem.TryGetComponent(out FoodScript heldFoodScript) &&
                                          heldFoodScript.foodData != null &&
                                          heldFoodScript.foodData.category == FoodCategory.Food;

            // food in hand on a paper bag = put it in the bag
            bool lookingAtBagWithFood = handFull && currentTarget != null && heldItem.CompareTag("Food") &&
                                        currentTarget.TryGetComponent(out PaperBag targetBag) && targetBag.CanStore(heldItem);

            // paper bag in hand on food (e.g. chicken on the rack) = put that food in the bag
            bool lookingAtFoodWithBag = handFull && currentTarget != null && currentTarget.CompareTag("Food") &&
                                        heldItem.TryGetComponent(out PaperBag heldBag) && heldBag.CanStore(currentTarget);

            if (lookingAtPickup || lookingAtStation || lookingAtCuttable || lookingAtFryerSwitch || lookingAtFryerWithOil ||
                lookingAtFryerWithFood || lookingAtBagWithFood || lookingAtFoodWithBag)
            {
                isHolding = true;
                holdTarget = currentTarget;

                // cutting / putting food or seasoning on a station takes longer, and continues where it was left
                if (lookingAtCuttable || lookingAtStation) BeginPrepHold();
            }
            else if (handFull && IsLookingAtDoor())
            {
                // Doors also use left-click (Interact): keep the held item (e.g. the paper bag) and let the door open
                holdTriggered = true;   // so the release below does not drop it either
            }
            else if (handFull)
            {
                // Not looking at a valid station or cuttable food — drop immediately on click
                handFull = false;
                DropFood();
                holdTriggered = true;
            }
            else if (carriedBag != null && !IsLookingAtDoor())
            {
                // empty hand, carrying the bag, nothing to pick up = put the bag down where the player looks
                DropBag();
                holdTriggered = true;
            }
        }

        if (isHolding && leftClickAction.IsPressed())
        {
            // Cancel if the player looks away before the hold finishes
            if (holdTarget == null || currentTarget != holdTarget)
            {
                ResetHold();
                holdTriggered = true;
                return;
            }

            holdTimer += Time.deltaTime;
            pressTimer += Time.deltaTime;

            if (holdRing != null)
            {
                holdRing.fillAmount = Mathf.Clamp01(holdTimer / currentHoldDuration);
            }

            if (holdTimer >= currentHoldDuration)
            {
                if (isPrepHold) prepProgress.Remove((holdTarget, prepHeldItem));   // finished: nothing to continue
                isPrepHold = false;

                FryerScript fryer = holdTarget.TryGetComponent(out FryerScript directFryer)
                    ? directFryer
                    : FryerScript.FindFrom(holdTarget.GetComponent<Collider>());

                if (CollectingFood && holdTarget.CompareTag("Food"))
                {
                    FoodData collected = holdTarget.TryGetComponent(out FoodScript collectedFood) ? collectedFood.foodData : null;
                    if (carriedBag.Store(holdTarget) && collected != null) FoodPickedUp?.Invoke(collected);   // counts as picking it up
                }
                else if (!handFull && fryer != null && !holdTarget.CompareTag("Food") && !holdTarget.CompareTag("Tool") && !holdTarget.CompareTag("Appliances"))
                {
                    fryer.ToggleFire();
                }
                else if (handFull && fryer != null && heldItem.TryGetComponent(out OilBottleScript bottle))
                {
                    if (bottle.PourInto(fryer))
                    {
                        PunchHeldItem(heldItem, new Vector3(0f, -0.05f, 0.16f), Quaternion.Euler(55f, 0f, 0f), 0.14f, 0.18f);
                    }
                    // the bottle stays in your hand
                }
                else if (handFull && fryer != null && heldItem.CompareTag("Food") &&
                         heldItem.TryGetComponent(out FoodScript foodToFry) &&
                         foodToFry.foodData != null &&
                         foodToFry.foodData.category == FoodCategory.Food)
                {
                    Vector3 vatPos = fryer.GetVatDropPosition(hit.collider != null ? hit.point : fryer.transform.position);
                    handFull = false;
                    DropFoodTo(vatPos, fryerDropTweenDuration, fryerDropArcHeight);
                }
                else if (handFull && heldItem.CompareTag("Food") && holdTarget.TryGetComponent(out PaperBag targetBag))
                {
                    if (targetBag.Store(heldItem))
                    {
                        heldItem = null;
                        handFull = false;
                    }
                }
                else if (handFull && holdTarget.CompareTag("Food") && heldItem.TryGetComponent(out PaperBag heldBag))
                {
                    FoodData stored = holdTarget.TryGetComponent(out FoodScript storedFood) ? storedFood.foodData : null;
                    if (heldBag.Store(holdTarget) && stored != null)
                    {
                        FoodPickedUp?.Invoke(stored);   // counts as picking it up (objective)
                    }
                    // the bag stays in your hand
                }
                else if (!handFull && holdTarget.TryGetComponent(out PaperBag pickedBag))
                {
                    AttachBag(pickedBag);   // kept for the rest of the night
                }
                else if (!handFull)
                {
                    handFull = true;
                    PickUpFood(holdTarget, true);
                }
                else if (heldItem.CompareTag("Food") && holdTarget.TryGetComponent(out FoodInteractablesScript station))
                {
                    int beforeSeasonings = station.Seasonings.Count;
                    GameObject usedItem = heldItem;
                    handFull = !station.HandFood(heldItem);
                    if (!handFull) heldItem = null;
                    else if (station.Seasonings.Count > beforeSeasonings)
                    {
                        PunchHeldItem(usedItem, new Vector3(0f, -0.05f, 0.15f), Quaternion.Euler(50f, 0f, 0f), 0.12f, 0.16f);
                    }
                }
                else if (heldItem.CompareTag("Tool") && heldItem.TryGetComponent(out KnifeScript knife))
                {
                    if (knife.CutFood(holdTarget))
                    {
                        PunchHeldItem(heldItem, new Vector3(0f, -0.10f, 0.12f), Quaternion.Euler(35f, 0f, 0f), 0.08f, 0.12f);
                    }
                    // Keep handFull = true so the knife stays in your hand
                }

                holdTriggered = true;
                ResetHold();
            }
        }

        if (leftClickAction.WasReleasedThisFrame())
        {
            // Quick-click release while looking at a station or cuttable food still drops the held item
            if (!holdTriggered && handFull && pressTimer < tapMaxTime)
            {
                handFull = false;
                DropFood();
            }

            ResetHold();
            holdTriggered = false;
        }
    }

    void HandleRightClick()
    {
        FoodInteractablesScript targetBowl = null;
        if (currentTarget != null &&
            (currentTarget.CompareTag("Appliances") || currentTarget.CompareTag("Machineries")) &&
            currentTarget.TryGetComponent(out FoodInteractablesScript station) &&
            station.Seasonings.Count > 0)
        {
            targetBowl = station;
        }

        // Fill the hold ring while holding right-click on a bowl that has seasonings to dump
        if (!isHolding && targetBowl != null && rightClickAction.phase == InputActionPhase.Started)
        {
            isRightHoldingBowl = true;
            if (holdRing != null)
            {
                holdRing.fillAmount = rightClickAction.GetTimeoutCompletionPercentage();
            }
        }
        else if (isRightHoldingBowl)
        {
            isRightHoldingBowl = false;
            if (!isHolding && holdRing != null) holdRing.fillAmount = 0f;
        }

        // WasPerformedThisFrame works for both a normal right-click and your Hold interaction
        if (rightClickAction.WasPerformedThisFrame())
        {
            if (isRightHoldingBowl)
            {
                isRightHoldingBowl = false;
                if (!isHolding && holdRing != null) holdRing.fillAmount = 0f;
            }

            // empty hand, right-click a paper bag = take one food out of it
            if (!handFull && currentTarget != null && currentTarget.TryGetComponent(out PaperBag bag))
            {
                GameObject taken = bag.TakeOut();
                if (taken != null)
                {
                    handFull = true;
                    PickUpFood(taken, false);
                }
            }
            else if (targetBowl != null)
            {
                targetBowl.ClearBowl();
            }
            // empty hand, carrying the bag (after the freezer) = take one food out of it into the hand
            else if (!handFull && carriedBag != null && !CollectingFood)
            {
                GameObject taken = carriedBag.TakeOut();
                if (taken != null)
                {
                    handFull = true;
                    PickUpFood(taken, false);
                }
            }
        }
    }

    // same check as SceneDoor / AnimatronicDoor: what the camera looks at (any layer) belongs to a door
    bool IsLookingAtDoor()
    {
        Ray ray = playerCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        if (!Physics.Raycast(ray, out RaycastHit doorHit, doorCheckDistance, ~0, QueryTriggerInteraction.Ignore)) return false;
        return doorHit.collider.GetComponentInParent<SceneDoor>() != null ||
               doorHit.collider.GetComponentInParent<AnimatronicDoor>() != null;
    }

    // A prep hold (knife cut, food / seasoning on a station) uses Prep Hold Duration and resumes saved progress
    void BeginPrepHold()
    {
        isPrepHold = true;
        prepHeldItem = heldItem;
        currentHoldDuration = Mathf.Max(holdDuration, prepHoldDuration);
        if (keepPrepProgress && prepProgress.TryGetValue((holdTarget, prepHeldItem), out float saved))
        {
            holdTimer = saved;
            if (holdRing != null) holdRing.fillAmount = Mathf.Clamp01(holdTimer / currentHoldDuration);
        }
    }

    // keep an interrupted prep hold's progress for next time; forget entries whose objects are gone
    void SavePrepProgress()
    {
        if (!isPrepHold || !keepPrepProgress || holdTarget == null || prepHeldItem == null) return;
        if (holdTimer <= 0f || holdTimer >= currentHoldDuration) return;

        prepProgress[(holdTarget, prepHeldItem)] = holdTimer;

        var stale = new System.Collections.Generic.List<(GameObject target, GameObject held)>();
        foreach (var key in prepProgress.Keys)
        {
            if (key.target == null || key.held == null) stale.Add(key);
        }
        foreach (var key in stale) prepProgress.Remove(key);
    }

    void ResetHold()
    {
        SavePrepProgress();
        isPrepHold = false;
        prepHeldItem = null;
        currentHoldDuration = holdDuration;
        isHolding = false;
        holdTarget = null;
        holdTimer = 0f;
        if (holdRing != null) holdRing.fillAmount = 0f;
    }

    void HighlightTarget(GameObject seenTarget)
    {
        if (seenTarget == currentTarget) return;

        if (currentTarget != null)
        {
            Outline oldOutline = currentTarget.GetComponentInChildren<Outline>();
            if (oldOutline != null) oldOutline.enabled = false;
        }

        currentTarget = seenTarget;

        if (currentTarget != null && currentTarget.layer == interactablesLayer)
        {
            Outline newOutline = currentTarget.GetComponentInChildren<Outline>();
            if (newOutline != null) newOutline.enabled = true;
        }
    }

    static void SetItemLayer(GameObject item, int layer)
    {
        if (item == null) return;
        item.layer = layer;
        foreach (Collider col in item.GetComponentsInChildren<Collider>())
        {
            col.gameObject.layer = layer;
        }
    }

    void PickUpFood(GameObject target, bool notify, bool instant = false)
    {
        SimpleTween.Cancel(target);
        heldItem = target;

        // Parent any food inside the bowl BEFORE moving the bowl to holdPoint
        if (heldItem.TryGetComponent(out FoodInteractablesScript bowl))
        {
            bowl.SetCarried(true, ignoreRayLayer);
        }

        foreach (Collider col in heldItem.GetComponentsInChildren<Collider>()) col.enabled = false;
        if (heldItem.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
        SetItemLayer(heldItem, ignoreRayLayer);
        Transform anchor = EnsureHoldAnchor();
        SyncHoldAnchor();
        heldItem.transform.SetParent(anchor, !instant);

        HoldPose.GetTargetPose(heldItem, out Vector3 targetLocalPos, out Quaternion targetLocalRot);

        if (instant || pickupTweenDuration <= 0f)
        {
            heldItem.transform.SetLocalPositionAndRotation(targetLocalPos, targetLocalRot);
        }
        else
        {
            SimpleTween.TweenLocal(heldItem, targetLocalPos, targetLocalRot, pickupTweenDuration);
        }

        if (notify && heldItem.TryGetComponent(out FoodScript food)) FoodPickedUp?.Invoke(food.foodData);
        if (!instant) ItemPickedUp?.Invoke(heldItem);
    }

    static void PunchHeldItem(GameObject item, Vector3 deltaPos, Quaternion deltaRot, float inDuration, float outDuration)
    {
        HoldPose.GetTargetPose(item, out Vector3 restPos, out Quaternion restRot);
        SimpleTween.TweenLocalPunch(item, deltaPos, deltaRot, inDuration, outDuration, restPos, restRot);
    }

    // Puts the carried bag back into the world (floor / table the camera looks at) so it can be picked up again
    void DropBag()
    {
        PaperBag bag = carriedBag;
        if (bag == null) return;
        carriedBag = null;

        GameObject go = bag.gameObject;
        go.SetActive(true);

        // where the camera looks (any solid surface, not the player itself), else a point in front of the camera
        Transform cam = playerCam.transform;
        Vector3 point = cam.position + cam.forward * airDropDistance;
        float nearest = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(cam.position, cam.forward, rayDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(transform) || h.distance >= nearest) continue;
            nearest = h.distance;
            point = h.point;
        }
        // let it land on whatever is under that point (so it never floats in the air)
        if (Physics.Raycast(point + Vector3.up * 0.3f, Vector3.down, out RaycastHit ground, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            point = ground.point;

        float yaw = cam.eulerAngles.y;
        go.transform.localScale = bagRestScale;
        go.transform.SetPositionAndRotation(point, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, -bagRestRotation.eulerAngles.y, 0f) * bagRestRotation);

        // the pivot may be in the middle of the bag: lift it so its bottom sits on the surface
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            float bottom = renderers[0].bounds.min.y;
            foreach (Renderer r in renderers) bottom = Mathf.Min(bottom, r.bounds.min.y);
            go.transform.position += Vector3.up * (point.y - bottom);
        }

        // pickupable again (same setup as PaperBag.MakePickupable: only the root collider, kinematic body)
        go.layer = interactablesLayer;
        foreach (Transform t in go.GetComponentsInChildren<Transform>()) if (t != go.transform) t.gameObject.layer = interactablesLayer;
        if (go.TryGetComponent(out Collider rootCollider)) rootCollider.enabled = true;
        if (!go.TryGetComponent(out Rigidbody body)) body = go.AddComponent<Rigidbody>();
        body.isKinematic = true;

        Debug.Log("[Bag] " + go.name + " was put down (" + bag.Count + "/" + bag.Capacity + ")", go);
        ItemDropped?.Invoke(go);
    }

    void DropFood()
    {
        Vector3 targetPos = hit.collider != null
            ? hit.point + (hit.normal * 0.2f)
            : playerCam.transform.position + (playerCam.transform.forward * airDropDistance);

        DropFoodTo(targetPos, dropTweenDuration, dropArcHeight);
    }

    void DropFoodTo(Vector3 targetPos, float duration, float arcHeight)
    {
        GameObject dropped = heldItem;
        heldItem = null;
        if (dropped == null) return;
        ItemDropped?.Invoke(dropped);

        SimpleTween.Cancel(dropped);
        SyncHoldAnchor();
        dropped.transform.SetParent(null, true);
        foreach (Collider col in dropped.GetComponentsInChildren<Collider>()) col.enabled = false;
        if (dropped.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
        SetItemLayer(dropped, ignoreRayLayer);

        SimpleTween.TweenWorld(dropped, targetPos, dropped.transform.rotation, duration, arcHeight, () =>
        {
            if (dropped == null) return;

            foreach (Collider col in dropped.GetComponentsInChildren<Collider>()) col.enabled = true;
            if (dropped.TryGetComponent(out Rigidbody body))
            {
                body.isKinematic = false;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            SetItemLayer(dropped, interactablesLayer);

            // Release any food inside AFTER the bowl has arrived at its drop position
            if (dropped.TryGetComponent(out FoodInteractablesScript bowl))
            {
                bowl.SetCarried(false, interactablesLayer);
            }
        });
    }
}