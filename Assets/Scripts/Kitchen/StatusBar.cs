using UnityEngine;

public class StatusBar : MonoBehaviour
{
    public static StatusBar Instance { get; private set; }

    [SerializeField] private GameObject dirtyStatus;
    [SerializeField] private GameObject cleanStatus;

    public bool IsClean { get; private set; }

    private void Awake()
    {
        Instance = this;
        SetClean(false); // player starts as Dirty
    }

    public void SetClean(bool clean)
    {
        IsClean = clean;
        dirtyStatus.SetActive(!clean);
        cleanStatus.SetActive(clean);
    }
}