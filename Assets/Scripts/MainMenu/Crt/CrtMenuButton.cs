using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// summary
// Text-only menu button in the old-monitor style: pale green glowing text, and a small square appears
// to the left of the text on the button that is selected. Hovering with the mouse selects the button,
// so the mouse and the keyboard / gamepad always show the same single square.
// Set up by Tools > Main Menu > Apply CRT Menu Style (the Button's own transition is turned off).
[RequireComponent(typeof(Button))]
public class CrtMenuButton : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
{
    [SerializeField] private TMP_Text label;
    [Tooltip("The square shown next to the text when this button is selected (a child of the label).")]
    [SerializeField] private Graphic selector;

    [Header("Colours")]
    [SerializeField] private Color normalColor = new Color(0.72f, 0.82f, 0.48f, 1f);
    [SerializeField] private Color selectedColor = new Color(0.94f, 1f, 0.72f, 1f);
    [SerializeField] private Color disabledColor = new Color(0.3f, 0.36f, 0.18f, 1f);

    [Header("Selected look")]
    [Tooltip("Canvas pixels between the square and the first letter.")]
    [SerializeField] private float selectorGap = 22f;
    [Tooltip("How much the selected text flickers (0 = steady).")]
    [SerializeField, Range(0f, 0.5f)] private float flicker = 0.12f;
    [Tooltip("Select this button when its panel opens (use on the first button of a panel).")]
    [SerializeField] private bool selectOnEnable;

    private Button button;
    private bool selected;
    private bool wasInteractable;

    private void Awake()
    {
        button = GetComponent<Button>();
        if (label == null) label = GetComponentInChildren<TMP_Text>(true);
        if (selector == null && label != null)
        {
            Transform t = label.transform.Find("Selector");
            if (t != null) selector = t.GetComponent<Graphic>();
        }
        wasInteractable = button.interactable;
    }

    private void OnEnable()
    {
        selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
        Refresh();
        if (selectOnEnable) StartCoroutine(SelectNextFrame());
    }

    private void OnDisable()
    {
        selected = false;
        Refresh();
    }

    // wait a frame: the panel that turned this on may still be switching the others off
    private IEnumerator SelectNextFrame()
    {
        yield return null;
        EventSystem es = EventSystem.current;
        if (es == null || !button.interactable) yield break;
        GameObject current = es.currentSelectedGameObject;
        if (current == null || !current.activeInHierarchy) es.SetSelectedGameObject(gameObject);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button.interactable && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public void OnSelect(BaseEventData eventData)
    {
        selected = true;
        Refresh();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        selected = false;
        Refresh();
    }

    private void Update()
    {
        if (button.interactable != wasInteractable)
        {
            wasInteractable = button.interactable;
            Refresh();
        }
        if (!selected || label == null || flicker <= 0f) return;

        float n = Mathf.PerlinNoise(Time.unscaledTime * 9f, transform.GetSiblingIndex() * 3.1f);
        Color c = selectedColor;
        c.a *= 1f - flicker * n;
        label.color = c;
        if (selector != null) selector.color = c;
    }

    private void Refresh()
    {
        bool on = selected && button != null && button.interactable;
        if (label != null) label.color = button != null && !button.interactable ? disabledColor : (on ? selectedColor : normalColor);
        if (selector == null) return;

        selector.enabled = on;
        if (!on || label == null) return;

        // stand the square just left of the first letter, whatever the text alignment is
        label.ForceMeshUpdate();
        Bounds b = label.textBounds;
        RectTransform sq = selector.rectTransform;
        float size = Mathf.Clamp(label.fontSize * 0.45f, 10f, 40f);
        sq.anchorMin = sq.anchorMax = sq.pivot = new Vector2(0.5f, 0.5f);
        sq.sizeDelta = new Vector2(size, size);
        Vector2 labelPivotOffset = (label.rectTransform.pivot - new Vector2(0.5f, 0.5f)) * label.rectTransform.rect.size;
        sq.anchoredPosition = new Vector2(b.min.x - selectorGap - size * 0.5f, b.center.y) + labelPivotOffset;
        selector.color = selectedColor;
    }
}
