using UnityEngine;

// Something in the 3D menu room that shows "[E]  <Prompt>" under the crosshair when looked at.
// MenuInteractor reads it from the object hit by the look ray.
public interface IMenuPrompt
{
    string Prompt { get; }
}

// summary
// The tablet pick-up next to the car in the 3D menu (GTA style marker):
// a glowing cylinder with a white tablet floating and spinning inside it. Always visible.
// Look at it and press E / left click (MenuInteractor) -> MainMenu opens the tablet panel.
// Built by Tools > Main Menu > Build Tablet. Needs a Collider (trigger is fine) on this object or a child.
public class MenuTabletPickup : MonoBehaviour, IMenuClickable, IMenuPrompt
{
    [SerializeField] private MainMenu menu;
    [SerializeField] private Transform spinner;          // the floating tablet
    [SerializeField] private string promptText = "Tablet";

    [Header("Motion")]
    [SerializeField] private float spinSpeed = 60f;      // degrees per second
    [SerializeField, Min(0f)] private float bobHeight = 0.06f;
    [SerializeField, Min(0f)] private float bobSpeed = 2f;

    private Vector3 spinnerBase;

    public string Prompt => promptText;

    private void Awake()
    {
        if (menu == null) menu = FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
        if (spinner != null) spinnerBase = spinner.localPosition;
    }

    private void Update()
    {
        if (spinner == null) return;
        spinner.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        spinner.localPosition = spinnerBase + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);
    }

    public void OnMenuClick()
    {
        if (menu != null) menu.OnTablet();
        else Debug.LogWarning(name + ": no MainMenu to open the tablet.", this);
    }
}
