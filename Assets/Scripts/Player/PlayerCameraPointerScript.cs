using UnityEngine;

public class PlayerCameraPointerScript : MonoBehaviour
{
    public Camera playerCam;
    RaycastHit hit;
    private int rayDistance = 4;
    private GameObject currentTarget;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        Ray ray = playerCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        Debug.DrawRay(ray.origin, ray.direction * rayDistance, Color.red);
        if (Physics.Raycast(ray, out hit, rayDistance) && hit.collider.gameObject.tag == "Food")
        {
            Debug.Log("Hit! : " + hit.transform.name);
            if (hit.collider.gameObject != currentTarget)
                HighlightTarget(currentTarget, hit.collider.gameObject);
            else if (hit.collider.gameObject == currentTarget)
                HighlightTarget(currentTarget, currentTarget);
        }
        HighlightTarget(currentTarget, null);
        Debug.Log("Clear");
    }
    void HighlightTarget(GameObject currentTarget, GameObject hitTarget)
    {
        if (currentTarget != null) currentTarget.GetComponent<Outline>().enabled = false;
        currentTarget = hitTarget;
        currentTarget.GetComponent<Outline>().enabled = true;
    }
}
