using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// summary
// One row in the save slot list: "Slot 1 / Night 3 / 20 Nov 2026 14:30" + a Delete button.
// SaveSlotMenu fills it with Show() and listens to Selected / DeleteClicked. The row itself does no saving.
public class SaveSlotUI : MonoBehaviour
{
    [SerializeField] private Button selectButton;
    [SerializeField] private Button deleteButton;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text detailText;

    [SerializeField] private string emptyText = "- Empty -";
    // Always formatted in English (InvariantCulture): on a Chinese Windows "MMM" would give "12月",
    // and the menu font has no Chinese characters (they show as squares).
    [SerializeField] private string dateFormat = "dd MMM yyyy  HH:mm";

    public int Slot { get; private set; }

    public event Action<int> Selected;
    public event Action<int> DeleteClicked;

    private void Awake()
    {
        if (selectButton != null) selectButton.onClick.AddListener(() => Selected?.Invoke(Slot));
        if (deleteButton != null) deleteButton.onClick.AddListener(() => DeleteClicked?.Invoke(Slot));
    }

    // data = null -> empty slot. canSelect = false -> greyed out (for example an empty slot in Load mode).
    public void Show(int slot, SaveData data, bool canSelect, bool canDelete)
    {
        Slot = slot;

        if (titleText != null) titleText.text = "Slot " + (slot + 1);
        if (detailText != null)
        {
            detailText.text = data == null
                ? emptyText
                : "Night " + data.night + "\n" + data.SavedAt.ToString(dateFormat, CultureInfo.InvariantCulture);
        }

        if (selectButton != null) selectButton.interactable = canSelect;
        if (deleteButton != null) deleteButton.gameObject.SetActive(canDelete && data != null);
    }
}
