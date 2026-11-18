using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCameraPointerScript : MonoBehaviour
{
    public Camera playerCam;
    public Transform holdPoint;
    RaycastHit hit;
    LayerMask layerMask;
    private int rayDistance = 4;
    private GameObject currentTarget;
    private GameObject heldItem;
    private bool handFull;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        layerMask = LayerMask.GetMask("Interactables","Walls");
    }

    // Update is called once per frame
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
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (!handFull && hit.collider != null)
            {
                handFull = true;
                PickUpFood(hit.collider.gameObject);
            }
            else if (handFull)
            {
                handFull = false;
                DropFood();
            }
        }
    }
    void HighlightTarget(GameObject seenTarget)
    {
        if (seenTarget == currentTarget) return;

        if (currentTarget != null)
        {
            Outline oldOutline = currentTarget.GetComponent<Outline>();
            if (oldOutline != null) oldOutline.enabled = false;
        }
        currentTarget = seenTarget;
        if (currentTarget != null && currentTarget.CompareTag("Food") || currentTarget.CompareTag("Appliances"))
        {
            currentTarget.GetComponent<Outline>().enabled = true;
        }
    }
    void PickUpFood(GameObject target)
    {
        Debug.Log("Picked up!");
        heldItem = target;
        heldItem.GetComponent<BoxCollider>().enabled = false;
        heldItem.GetComponent<Rigidbody>().isKinematic = true;
        heldItem.layer = 2; //ignore raycast layer
        heldItem.transform.SetParent(holdPoint);
        heldItem.transform.localPosition = Vector3.zero;
        heldItem.transform.localRotation = Quaternion.identity;
    }
    void DropFood()
    {
        heldItem.transform.SetParent(null);
        heldItem.GetComponent<BoxCollider>().enabled = true;
        heldItem.GetComponent<Rigidbody>().isKinematic = false;
        heldItem.layer = 3;
        if (hit.collider != null)
        {
            heldItem.transform.position = hit.point + (hit.normal * 0.2f); //if hit things like wall
        }
        else
        {
            heldItem.transform.position = playerCam.transform.position + (playerCam.transform.forward * (rayDistance-1.0f));
        }
        heldItem = null;
    }
}
