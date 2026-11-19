using UnityEngine;

public class FoodInteractablesScript : MonoBehaviour
{
    private GameObject food;
    private Transform interactableTransform;
    private GameObject interactable;
    private float dropDistance = 1.5f;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        interactable = GetComponent<GameObject>();
        interactableTransform = GetComponent<Transform>();
    }

    // Update is called once per frame
    void Update()
    {
        if (interactableTransform.childCount == 0)
        {
            food = null;
        }
    }

    public bool HandFood(GameObject passedFood)
    {
        if (food == null)
        {
            passedFood.GetComponent<BoxCollider>().enabled = true;
            passedFood.GetComponent<Rigidbody>().isKinematic = false;
            passedFood.layer = LayerMask.NameToLayer("Interactables");
            passedFood.transform.SetParent(interactableTransform);
            passedFood.transform.SetLocalPositionAndRotation(new Vector3(0.0f, dropDistance, 0.0f), Quaternion.identity);
            food = passedFood;
            return true;
        }
        return false;
    }
}
