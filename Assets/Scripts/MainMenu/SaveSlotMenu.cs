using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// summary
// The save slot panel. The same panel is used three ways:
// - NewGame: pick a slot for a new game (a used slot asks "Overwrite?" first)        -> Night 1
// - Load:    pick a saved slot (empty slots are greyed out)                          -> the saved night
// - Save:    shown after winning a night. Pick a slot to save, or Skip to go on without saving -> the next night
// Every slot also has a Delete button (asks first, cannot be undone).
//
// This panel only talks to GameProgress / SaveSystem. When the game should start it fires PlayRequested,
// and when the player presses Back it fires Closed. MainMenu listens to both.
public class SaveSlotMenu : MonoBehaviour
{
    public enum Mode { NewGame, Load, Save }

    [Header("Panel")]
    [SerializeField] private TMP_Text headerText;
    [SerializeField] private SaveSlotUI[] slots;
    [SerializeField] private Button backButton;      // NewGame / Load only
    [SerializeField] private Button skipButton;      // Save only: go on without saving

    [Header("Confirm Dialog")]
    [SerializeField] private GameObject confirmPanel;
    [SerializeField] private TMP_Text confirmText;
    [SerializeField] private Button confirmYesButton;
    [SerializeField] private Button confirmNoButton;

    [Header("Texts")]
    [SerializeField] private string newGameHeader = "NEW GAME\nChoose a slot";
    [SerializeField] private string loadHeader = "LOAD GAME\nChoose a slot";
    [SerializeField] private string saveHeader = "NIGHT {0} COMPLETE\nChoose a slot to save";

    public Mode CurrentMode { get; private set; }

    public event Action PlayRequested;    // start / continue playing GameProgress.CurrentNight
    public event Action Closed;           // Back pressed

    private Action pendingConfirm;

    private void Awake()
    {
        foreach (SaveSlotUI slot in slots)
        {
            slot.Selected += HandleSlotSelected;
            slot.DeleteClicked += HandleDeleteClicked;
        }

        if (backButton != null) backButton.onClick.AddListener(() => Closed?.Invoke());
        if (skipButton != null) skipButton.onClick.AddListener(HandleSkip);
        if (confirmYesButton != null) confirmYesButton.onClick.AddListener(ConfirmYes);
        if (confirmNoButton != null) confirmNoButton.onClick.AddListener(HideConfirm);

        if (slots.Length != SaveSystem.SlotCount)
            Debug.LogWarning(name + ": " + slots.Length + " slot rows but SaveSystem has " + SaveSystem.SlotCount + " slots.", this);
    }

    private void OnEnable()
    {
        SaveSystem.SlotsChanged += Refresh;
    }

    private void OnDisable()
    {
        SaveSystem.SlotsChanged -= Refresh;
        HideConfirm();
    }

    public void Open(Mode mode)
    {
        CurrentMode = mode;
        gameObject.SetActive(true);

        if (headerText != null)
        {
            headerText.text = mode == Mode.NewGame ? newGameHeader
                : mode == Mode.Load ? loadHeader
                : string.Format(saveHeader, GameProgress.LastCompletedNight);
        }

        if (backButton != null) backButton.gameObject.SetActive(mode != Mode.Save);
        if (skipButton != null) skipButton.gameObject.SetActive(mode == Mode.Save);

        HideConfirm();
        Refresh();
    }

    // true while the "Are you sure?" dialog is open (MainMenu uses it for Esc)
    public bool IsConfirmOpen => confirmPanel != null && confirmPanel.activeSelf;

    public void HideConfirm()
    {
        pendingConfirm = null;
        if (confirmPanel != null) confirmPanel.SetActive(false);
    }

    private void Refresh()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            SaveSystem.TryLoad(i, out SaveData data);
            bool canSelect = CurrentMode != Mode.Load || data != null;
            slots[i].Show(i, data, canSelect, true);
        }
    }

    // ---------- slot clicked ----------

    private void HandleSlotSelected(int slot)
    {
        bool used = SaveSystem.TryLoad(slot, out SaveData data);

        switch (CurrentMode)
        {
            case Mode.NewGame:
                if (used) Ask("Overwrite Slot " + (slot + 1) + " (Night " + data.night + ")?\nThis cannot be undone.", () => StartNewGame(slot));
                else StartNewGame(slot);
                break;

            case Mode.Load:
                if (GameProgress.LoadSlot(slot)) PlayRequested?.Invoke();
                break;

            case Mode.Save:
                // saving over the slot being played is normal, saving over another game asks first
                if (used && slot != GameProgress.CurrentSlot)
                    Ask("Overwrite Slot " + (slot + 1) + " (Night " + data.night + ")?\nThis cannot be undone.", () => SaveAndContinue(slot));
                else SaveAndContinue(slot);
                break;
        }
    }

    private void StartNewGame(int slot)
    {
        GameProgress.StartNewGame(slot);
        PlayRequested?.Invoke();
    }

    private void SaveAndContinue(int slot)
    {
        if (GameProgress.SaveToSlot(slot)) PlayRequested?.Invoke();
    }

    private void HandleSkip()
    {
        GameProgress.SkipSave();
        PlayRequested?.Invoke();
    }

    private void HandleDeleteClicked(int slot)
    {
        if (!SaveSystem.TryLoad(slot, out SaveData data)) return;
        Ask("Delete Slot " + (slot + 1) + " (Night " + data.night + ")?\nThis cannot be undone.", () => SaveSystem.Delete(slot));
    }

    // ---------- confirm dialog ----------

    private void Ask(string message, Action onYes)
    {
        if (confirmPanel == null)
        {
            onYes();    // no dialog set up: just do it
            return;
        }

        pendingConfirm = onYes;
        if (confirmText != null) confirmText.text = message;
        confirmPanel.SetActive(true);
    }

    private void ConfirmYes()
    {
        Action action = pendingConfirm;
        HideConfirm();
        action?.Invoke();
    }
}
