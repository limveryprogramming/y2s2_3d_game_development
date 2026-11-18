using TMPro;
using UnityEngine;

public class PromptUI : MonoBehaviour
{
    public static PromptUI Instance { get; private set; }

    [SerializeField] private TMP_Text label;
    private object owner;

    private void Awake()
    {
        Instance = this;
        label.gameObject.SetActive(false);
    }

    public void Show(object who, string message)
    {
        owner = who;
        label.text = message;
        label.gameObject.SetActive(true);
    }

    public void Hide(object who)
    {
        if (owner != who) return;
        owner = null;
        label.gameObject.SetActive(false);
    }
}