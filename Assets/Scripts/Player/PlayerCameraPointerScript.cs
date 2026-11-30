using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerCameraPointerScript : MonoBehaviour
{
    public Camera playerCam;
    public Transform holdPoint;
    public Image holdRing;
    public float holdDuration = 0.35f;

    RaycastHit hit;
    LayerMask layerMask;
    private int rayDistance = 4;
    private GameObject currentTarget;
    private GameObject heldItem;
    private bool handFull;
    private int interactablesLayer;
    private int ignoreRayLayer;

    private float holdTimer;
    private float tapMaxTime = 0.2f;
    private bool isHolding;
    private bool holdTriggered;
    private GameObject holdTarget;

    private InputAction leftClickAction;
    private InputAction rightClickAction;

    // fires when the player picks up a food item (argument = its FoodData). The objective listens to it.
    public event Action<FoodData> FoodPickedUp;

    // the food in the player's hand, or null
    public FoodData HeldFood
    {
        get { return heldItem != null && heldItem.TryGetComponent(out FoodScript food) ? food.foodData : null; }
    }

    // the paper bag in the player's hand, or null
    public PaperBag HeldBag
    {
        get { return heldItem != null && heldItem.TryGetComponent(out PaperBag bag) ? bag : null; }
    }

    // Put a food object straight into the hand (used when food is carried into a new scene).
    // Does NOT fire FoodPickedUp, because it was already picked up in the other scene.
    public void GiveFood(GameObject food)
    {
        if (handFull || food == null) return;
        handFull = true;
        PickUpFood(food, false);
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
        if (Physics.Raycast(ray, out hit, rayDistance, layerMask))
        {
            HighlightTarget(hit.collider.gameObject);
        }
        else
        {
            HighlightTarget(null);
        }

        HandleLeftClick();

        // WasPerformedThisFrame works for both a normal right-click and your Hold interaction
        if (rightClickAction.WasPerformedThisFrame())
        {
            // empty hand, right-click a paper bag = take one food out of it
            if (!handFull && hit.collider != null && hit.collider.TryGetComponent(out PaperBag bag))
            {
                GameObject taken = bag.TakeOut();
                if (taken != null)
                {
                    handFull = true;
                    PickUpFood(taken, false);
                }
            }
            else if (hit.collider != null && (hit.collider.CompareTag("Appliances") || hit.collider.CompareTag("Machineries")))
            {
                if (hit.collider.TryGetComponent(out FoodInteractablesScript station))
                {
                    station.ClearBowl();
                }
            }
        }
    }

    void HandleLeftClick()
    {
        if (leftClickAction.WasPressedThisFrame())
        {
            holdTriggered = false;
            holdTimer = 0f;

            bool lookingAtPickup = !handFull && hit.collider != null &&
                                   (hit.collider.CompareTag("Food") ||
                                    hit.collider.CompareTag("Tool") ||
                                    (hit.collider.CompareTag("Appliances") && hit.collider.TryGetComponent<Rigidbody>(out _)));

            bool lookingAtStation = handFull && hit.collider != null && heldItem.CompareTag("Food") &&
                                    (hit.collider.CompareTag("Appliances") || hit.collider.CompareTag("Machineries")) &&
                                    hit.collider.TryGetComponent<FoodInteractablesScript>(out _);

            bool lookingAtCuttable = handFull && hit.collider != null && heldItem.CompareTag("Tool") &&
                                     hit.collider.CompareTag("Food") &&
                                     heldItem.TryGetComponent(out KnifeScript knife) &&
                                     knife.CanCut(hit.collider.gameObject);

            FryerScript fryer = hit.collider != null ? FryerScript.FindFrom(hit.collider) : null;

            // empty hand on the fryer = turn the fire on / off
            bool lookingAtFryerSwitch = !handFull && !lookingAtPickup && fryer != null;

            // oil bottle on the fryer = pour the oil in
            bool lookingAtFryerWithOil = handFull && fryer != null &&
                                         heldItem.TryGetComponent(out OilBottleScript bottle) && bottle.CanPour(fryer);

            // food in hand on a paper bag = put it in the bag
            bool lookingAtBagWithFood = handFull && hit.collider != null && heldItem.CompareTag("Food") &&
                                        hit.collider.TryGetComponent(out PaperBag targetBag) && targetBag.CanStore(heldItem);

            // paper bag in hand on food (e.g. chicken on the rack) = put that food in the bag
            bool lookingAtFoodWithBag = handFull && hit.collider != null && hit.collider.CompareTag("Food") &&
                                        heldItem.TryGetComponent(out PaperBag heldBag) && heldBag.CanStore(hit.collider.gameObject);

            if (lookingAtPickup || lookingAtStation || lookingAtCuttable || lookingAtFryerSwitch || lookingAtFryerWithOil ||
                lookingAtBagWithFood || lookingAtFoodWithBag)
            {
                isHolding = true;
                holdTarget = hit.collider.gameObject;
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

                if (!handFull && fryer != null && !holdTarget.CompareTag("Food") && !holdTarget.CompareTag("Tool") && !holdTarget.CompareTag("Appliances"))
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
        heldItem.GetComponent<Collider>().enabled = false;
        heldItem.GetComponent<Rigidbody>().isKinematic = true;
        heldItem.layer = ignoreRayLayer;
        heldItem.transform.SetParent(holdPoint);
        heldItem.transform.localPosition = Vector3.zero;
        heldItem.transform.localRotation = Quaternion.identity;

        if (heldItem.TryGetComponent(out FoodInteractablesScript bowl))
        {
            bowl.SetCarried(true, ignoreRayLayer);
        }

        if (notify && heldItem.TryGetComponent(out FoodScript food)) FoodPickedUp?.Invoke(food.foodData);
    }

    void DropFood()
    {
        heldItem.transform.SetParent(null);
        heldItem.GetComponent<Collider>().enabled = true;
        heldItem.GetComponent<Rigidbody>().isKinematic = false;
        heldItem.layer = interactablesLayer;

        if (heldItem.TryGetComponent(out FoodInteractablesScript bowl))
        {
            bowl.SetCarried(false, interactablesLayer);
        }

        if (hit.collider != null)
        {
            heldItem.transform.position = hit.point + (hit.normal * 0.2f);
        }
        else
        {
            heldItem.transform.position = playerCam.transform.position + (playerCam.transform.forward * (rayDistance - 1.0f));
        }
        heldItem = null;
    }
}