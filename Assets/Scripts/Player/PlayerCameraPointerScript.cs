using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class PlayerCameraPointerScript : MonoBehaviour
{
    public Camera playerCam;
    public Transform holdPoint;
    public Image holdRing;
    public float holdDuration = 0.35f;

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
    private int rayDistance = 4;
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

    // the paper bag on the Hold Point. Once taken it is never dropped; it hides while food is in the hand.
    private PaperBag carriedBag;

    private InputAction leftClickAction;
    private InputAction rightClickAction;

    // fires when the player picks up a food item (argument = its FoodData). The objective listens to it.
    public event Action<FoodData> FoodPickedUp;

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

    // While GetFood is not finished, holding left-click on food with the bag puts it into the bag
    // (FreezerRoom). After that (Kitchen, Cook) food is picked up into the hand as usual.
    bool CollectingFood
    {
        get { return carriedBag != null && !NightObjective.HasCompleted(ObjectiveStage.GetFood); }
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
        PickUpFood(food, false);
    }

    // Takes the bag for good: no collider, no physics, not hit by rays, never dropped.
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
        bagFaceRotation = FaceCameraRotation(go);
        go.transform.localScale = Vector3.one * BagScale(go);

        carriedBag = bag;
        go.SetActive(!handFull);
        PlaceBag();
        Debug.Log("[Bag] " + go.name + " is now held (" + bag.Count + "/" + bag.Capacity + ")", go);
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

    void LateUpdate()
    {
        PlaceBag();
    }

    // Cinemachine may move the camera after our LateUpdate: place the bag again just before rendering
    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
    }

    void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
    {
        if (cam == playerCam) PlaceBag();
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
    }

    void Update()
    {
        Ray ray = playerCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        Debug.DrawRay(ray.origin, ray.direction * rayDistance, Color.red);

        // Ignore triggers so the bowl's root trigger doesn't block grabbing food inside it
        if (Physics.Raycast(ray, out hit, rayDistance, layerMask, QueryTriggerInteraction.Ignore))
        {
            GameObject targetObj = hit.collider.gameObject;
            // If we hit a child wall collider of a bowl/station, resolve up to the station root
            if (!targetObj.CompareTag("Food"))
            {
                FoodInteractablesScript parentStation = hit.collider.GetComponentInParent<FoodInteractablesScript>();
                if (parentStation != null) targetObj = parentStation.gameObject;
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

            // food in hand on a paper bag = put it in the bag
            bool lookingAtBagWithFood = handFull && currentTarget != null && heldItem.CompareTag("Food") &&
                                        currentTarget.TryGetComponent(out PaperBag targetBag) && targetBag.CanStore(heldItem);

            // paper bag in hand on food (e.g. chicken on the rack) = put that food in the bag
            bool lookingAtFoodWithBag = handFull && currentTarget != null && currentTarget.CompareTag("Food") &&
                                        heldItem.TryGetComponent(out PaperBag heldBag) && heldBag.CanStore(currentTarget);

            if (lookingAtPickup || lookingAtStation || lookingAtCuttable || lookingAtFryerSwitch || lookingAtFryerWithOil ||
                lookingAtBagWithFood || lookingAtFoodWithBag)
            {
                isHolding = true;
                holdTarget = currentTarget;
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

            if (holdRing != null)
            {
                holdRing.fillAmount = Mathf.Clamp01(holdTimer / holdDuration);
            }

            if (holdTimer >= holdDuration)
            {
                FryerScript fryer = FryerScript.FindFrom(holdTarget.GetComponent<Collider>());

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
                    bottle.PourInto(fryer);
                    // the bottle stays in your hand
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
                    handFull = !station.HandFood(heldItem);
                    if (!handFull) heldItem = null;
                }
                else if (heldItem.CompareTag("Tool") && heldItem.TryGetComponent(out KnifeScript knife))
                {
                    knife.CutFood(holdTarget);
                    // Keep handFull = true so the knife stays in your hand
                }

                holdTriggered = true;
                ResetHold();
            }
        }

        if (leftClickAction.WasReleasedThisFrame())
        {
            // Quick-click release while looking at a station or cuttable food still drops the held item
            if (!holdTriggered && handFull && holdTimer < tapMaxTime)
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

    void ResetHold()
    {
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

    void PickUpFood(GameObject target, bool notify)
    {
        heldItem = target;

        // Parent any food inside the bowl BEFORE moving the bowl to holdPoint
        if (heldItem.TryGetComponent(out FoodInteractablesScript bowl))
        {
            bowl.SetCarried(true, ignoreRayLayer);
        }

        foreach (Collider col in heldItem.GetComponentsInChildren<Collider>()) col.enabled = false;
        heldItem.GetComponent<Rigidbody>().isKinematic = true;
        heldItem.layer = ignoreRayLayer;
        heldItem.transform.SetParent(holdPoint);
        heldItem.transform.localPosition = Vector3.zero;
        heldItem.transform.localRotation = Quaternion.identity;

        if (notify && heldItem.TryGetComponent(out FoodScript food)) FoodPickedUp?.Invoke(food.foodData);
    }

    void DropFood()
    {
        heldItem.transform.SetParent(null);

        if (hit.collider != null)
        {
            heldItem.transform.position = hit.point + (hit.normal * 0.2f);
        }
        else
        {
            heldItem.transform.position = playerCam.transform.position + (playerCam.transform.forward * (rayDistance - 1.0f));
        }

        foreach (Collider col in heldItem.GetComponentsInChildren<Collider>()) col.enabled = true;
        heldItem.GetComponent<Rigidbody>().isKinematic = false;
        heldItem.layer = interactablesLayer;

        // Release any food inside AFTER the bowl has moved to its drop position
        if (heldItem.TryGetComponent(out FoodInteractablesScript bowl))
        {
            bowl.SetCarried(false, interactablesLayer);
        }

        heldItem = null;
    }
}